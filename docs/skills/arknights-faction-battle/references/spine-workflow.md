# 模型、图集、动作和事件

## 从原始库到可用角色

1. 先按 [素材检索](asset-library.md) 锁定精确 ID。已有 `Art/SpineEnemies/<enemy_id>` 时检查匹配、页数和引用，保留现有 .meta。角色由骨骼和原图集组装，避免切图拼贴或把头像当完整模型。
2. 只在用户授权接入后导入。已有入口 `python -X utf8 LocalAssets/Tools/import_enemies_to_unity.py --ids enemy_1506_patrt` 会写入目标，可先用 `--target` 指向新的临时目录。该工具根据索引复制，`.skel → .skel.bytes`、`.atlas → .atlas.txt`，PNG 保持原名，另带 icon 与 enemy_meta。避免重复覆盖旧角色。
3. 在装有 Spine 3.8 的 Unity 副本核对 `SkeletonData → Atlas → Material → PNG`。预乘 Alpha、色彩空间、透明边缘、纹理页、材质 Shader 和导入后缀需相符。黑框、白边、粉色、缺肢时先检查这条引用链和 Console。
4. 检查 `Editor/SpineAssetNormalizer.cs`、`Editor.Spine38/SpineAnimationNameMatcher.cs`、`SpineFactionAutoBuilder.cs`。自动匹配只给初值。保留旧映射，新增或修正 `SpineMap_*.asset` 并绑定 `UnitDefinitionSO.spineAnimationMap`。全量菜单风险见 [Unity 接入](unity-integration.md)。

## 动作逐条验

- 读取 SkeletonData 的真实动画、时长和 EventTimeline，记录 idle、move、attack、skill、die 及变体，找前摇/循环/结束、变身与二阶段。`scripts/export_poses.ps1` 的日志会列出动作名，仅用于辅助查看。不要从文件名猜事件帧。
- 同时看 `Visual.Spine38/Spine38UnitVisual.cs` 中 `SyncCombat`、`ExtractImpactOffset`、待机返回、`UnitAbilities.PrepareAttack`。普通四动作可复用 SpineMap。碎骨近战和远程、血骑士 A/B 阶段和血归需要分开映射。新 ID 当心自动匹配误取受击、幻象或死亡动作。
- 以真实 `OnAttack` 或同义事件定位出手，缺失时逐帧核对接触或离手时间。前摇约等于原事件时间除以动作播放倍率。查模拟是否还随攻速缩放，防止两次折算。记录多段每一击，以模拟事件驱动伤害。远程离手时生成弹体，首次接触就结算，未接触时检查落点。
- 方向取 `defaultFacesLeft` 和阵营镜像，法杖、武器、脚底、弹道起点和特效挂点逐个核对。检查战场、下层四槽、顶部中央 Boss 展示、战术地图、T3/T4 血条高度。战场模型等比缩放，近战距离随攻击部位同步变化。UI 展台另行适配长武器和高个角色，不改战斗射程。
- 对照实际命中帧、前后各一帧和左右镜像，标明最远攻击部位、脚点基准、测量距离与实际射程。透明边角、特效与拖尾不扩展判定。按[模型轮廓与弹道接入](unity-integration.md#模型轮廓与弹道接入)处理命中事件缺失、武器换装和跨形态差异。
- 测试加速攻击、反复受控、倒地、复活、死亡溶解、重新开局。状态高亮不可覆盖死亡材质。角色伤害和动作要在暂停、倍速、出手取消时保持一致。
