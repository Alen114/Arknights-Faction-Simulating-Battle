# 攻击与技能特效

按每个技能建立一行绑定记录。字段为阶段、触发事件、原版预制体名、依赖、挂点/世界坐标、方向/缩放、延时、持续与清理、实测结果。先查 `Assets/_Project/Art/ArknightsNative/BossFX/Resources/BossFX` 是否已经能复用。

## 还原流程

1. 查 `query_fx_blueprint.py` 的 `--detail`，区分起手、发射、拖尾、命中、状态循环、结束、死亡。检查根节点及子节点的偏移、缩放、发射空间、开始延时、生命周期、粒子数、网格、材质槽、拖尾、曲线、Animator。弹道蓝图可能只是挂点。
2. 用共享贴图表解析名称，检查 atlas/flipbook、Wrap Mode、遮罩、颜色、UV 与混合。蓝图没有 clips 时沿 controller 的来源包追溯到标准资源包。核对路径与材质属性，不能以相似名字直接判定。OBJ 可能翻转 X 或缺顶点色，优先沿用项目取原始网格的流程。
3. `Tools/prepare_boss_fx.py` 依赖 UnityPy，从工程根运行，会写原生特效目录。它目前只准备列明的特效，且 AnimationClip 有名称筛选。新增时同步检查蓝图清单、依赖包、动画筛选、路径映射和材质通道。保持旧配方顺序，避免编号材质和网格被重排。先在副本验证，不为单个新增项覆盖旧期整套资源。
4. 授权接入后在独立副本执行 `python -X utf8 Tools/prepare_boss_fx.py`，检查 `recipe.json`，再使用 Unity 菜单 `Tools → Arknights Plinko → Rebuild local boss effects` 或 `BossFxImporter.Build`。兼容 2020.3 的 `ArknightsPlinko/BossParticles` 按 Additive、AlphaBlend 等语义适配。检查溶解、扰动、滚动、拖尾、顶点色与透明度，原版编译 Shader 不保证逐像素一致。先比对差异再同步所需资产和 GUID。
5. `Visual/NativeBossEffects.cs` 处理原版起手、命中、拖尾等，`FactionEffects.cs` 处理状态与回退，`BossFxMotion.cs` 播放材质轨迹。循环跟随单位，投射物跟随模拟弹道，爆炸在实际落点播放。动作已等待的前摇不再叠加。避免一击触发两套特效；落空保留爆炸但不伪造受伤。
6. 检查 1x 和密集混战。灰白地面上用真实混合和轮廓保证读得清。检查左右翻转、遮挡、寿命、控制结束、提前死亡、阶段切换、重开清理。`BossEffectsTests` 如断言旧清单数量，先证明新增项和旧项都正确，再更新精确清单，不能单为通过测试降低标准。

## 地面站位

- 两边所有地面敌怪从生成首帧起共用同一脚点基线。出兵、增援、技能召唤、载具释放、复活、变身和对象池复用都要清零额外 Y 偏移。地面线取场景基准高度，不强制世界坐标 Y 为零。
- 保留原生 Spine 动画的局部位移、起伏、腾空和落地。只校准模型的站立脚点，不能每帧按鞋底或包围盒下沿吸附地面，也不能抹去骨骼动画的 Y 曲线。飞行单位、弹道和特效挂点按各自规则处理。
- 禁止为了疏开人群横移模型、逐帧推挤或上下分排。用稳定绘制顺序让 Boss 和关键召唤物露出轮廓。血条、损伤条和飘字单独避让，密集时合并普通小额反馈，保留关键爆发。

## 让范围和角色看得清

- 挥击朝向和覆盖长度取当段实际射程。地火、光环、爆炸按模拟边界定位，逐帧比对边缘受击。附身、眩晕、爆条按模型稳定身高或骨骼挂点适配，给极小和极大单位设合理上下限。不要跟随每帧武器包围盒缩放。
- 核对普通、强化和提前结束三种画面。重点看隐匿显形、召唤入场、循环叠加与打断。原生素材缺层先查子发射器、动画和材质通道。用双向对照帧检查挥击范围内漏伤、范围外受击、粒子盖脸和条形 UI 遮字。

## 可追查的例子

- 血骑士查 `EnemyFX/enemy_bldkgt.json`、`EnemyFX/enemy_bldbld.json` 和 `projectile_enemy_bldkgt_s1`；碎骨查 `Effects/skulsr.json` 与 `projectile_skulsr`。弹体、拖尾和命中分开核对。
- 隐匿 `common_invisible`，眩晕 `buff_stun` 配 `buff_dizziness_01`，复活保护 `common_invincible_01` 配共享 `frstar2_buff_06_start`。后者为原版通用无敌，保留两层环形网格与 UV 滚动。检查 `trail_15`、`frstar_08` Repeat，保护提前失效也要清理。
