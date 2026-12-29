# 多期对局管理与参数调整

## 当前工程入口

同一张 `Assets/_Project/Scenes/ArenaMain.unity` 启动 EP01 整合运动本队 VS 卡西米尔骑士团。期次保存在 `Assets/_Project/ScriptableObjects/Resources/Episodes/EP01/MatchSetup_EP01.asset`，后续期号按数字递增。`Matches/MatchSetup_Default.asset` 供旧生成器使用。场景启动引用和 H 面板选中的对局可能不同。

1. 只查配置时从工程根运行 `python -B -X utf8 "$skill/scripts/inspect_faction.py" --episode 1`。省略期号查场景默认，指定 `--match` 可读任意工程内对局资产。检查 `issues`，特别是跨目录引用。脚本不会读取运行中的临时换队。
2. Play 后操作面板默认隐藏。Game 视图按 H 打开，先选择期号，再点「加载对局」。通过校验后从头开局，重开沿用当前组合。暂停也可按 H 收起。下拉改变选项本身不加载。
3. 左右阵营可按期次和侧别混搭，换队立即重开。临时组合沿用当前战线、弹珠和种子设置。仅切换不写盘。想从别期取整盘规则，先加载该期再换队。
4. Unity 编辑器 Play 时点「另存为新一期」，复制正在运行的配置并转入新期，重新开局。仅选了其他期号但没加载，保存的仍是当前局。停止播放后新资产保留。非播放状态可选中 MatchSetup，在 Tools → Arknights Plinko → Episodes → 另存为新一期 (当前对局或选中配置) 创建。无选择则优先取当前场景的默认对局。打包版本只能加载构建内收录的期次。
5. 新期按现有 EP 目录最大编号加一。工具不会覆盖现存目录。自定义 `episodeTitle` 可改下拉标题，留空自动显示对阵。保留期号、文件名、目录和 .meta 的对应关系。另存不会更改场景启动对局。录制前确认当前局和倍速，再按 H 隐藏。

## 编辑与保护

- EP01 作为回归基准。后续制作先另存，再编辑新期，避免直接改 EP01。Unity Inspector 仍能手工修改资产。完成录制时另存代码版本、构建与成片，使用 [单期记录](../assets/episode-template.md) 留档。
- `Editor/EpisodeAssets.cs` 为左右分别复制阵营、四槽兵种、技能、召唤物、特性、Boss 参数、Spine 动作映射，另存一份弹珠配置。同侧同源引用复用，左右即便同队也独立。Spine 骨骼、贴图、特效、音效和实现代码共享。改公共资源前检查旧期，必要时给新期单独版本。
- 新敌怪导入后用 Tools → Arknights Plinko → Episodes → 只补齐新敌怪映射和兵种。只补缺失模板，不重建场景。新阵容可先在独立临时 MatchSetup 完成并选中另存。若直接在新期换兵，将单位及可写依赖复制进本期 Left 或 Right，重绑后检查 GUID。直接拖入别期资产会重新形成共享。不要复制 .meta。
- 入口为 `UI/DebugControlBarUI.Episodes.cs`、`UI/MatchController.cs` 与 `Core/MatchValidator.cs`。新增期次无需复制场景。旧版菜单 4 仍写模板并重建场景，日常换期无需运行。对局保存不含弹珠位置、场上状态、实时随机过程或录像。

## 局内数值调整

- Play 中按 **H → 数值调整** 暂停。检查当前期与左右阵营，修改后选择「应用到当前局」或「应用并同种子重开」。读预设只填草稿，点应用才生效。单独重开保留本局调参，重新载入期次恢复资产。编辑器另存使用 `PlayingSetup` 中已经应用的值。
- 新增可调项同时查 `UI/MatchTuning.cs`、`UI/DebugControlBarUI.Tuning.cs`、`Battle/LiveTuning.cs` 与校验逻辑。注明对在场单位、新出兵、已发射弹丸和计时进度的影响。已发射弹丸保留发射时参数。新旧预设出现字段增删或改名时，验证迁移不会错位。
- 测距近战的模型缩放与攻击距离联动，第三期两项一起改时以缩放为准。远程射程独立。动画展示尺寸和战斗尺寸分开。

## 调整新期数值

以下均相对目标期目录，按实际引用定位，混搭后 Boss 可能在另一侧。先读取实体，再改需要的字段。

新期或混搭先检查以下差异。`inspect_faction.py` 保留 `plinko` 路径，另列 `plinkoConfig`、双方 `skill` 的派生字段、召唤物与单位参数。`null` 表示未读到序列化值，另查类默认值、代码回退及实际生效条件。

- 新期显式设 `meleeHitsAllInReach = 1`，允许所有近战每击命中范围内所有可受击敌军，不选主目标。旧期缺省为关时仅记录差异，勿顺手回填。详见 [Unity 接入](unity-integration.md#逐击核对近战)。
- `secondBossUnlockAtSeconds = 0` 表示不额外限制 Boss 数量，正值才启用分时限额。`minimumUpperFireInterval` 仅限制上层常规发射的最短间隔，不限制分裂回运。`towerRangeOverride`、`towerDamageOverride` 为零时沿用原规则。
- 对照 `attackRange`、`meleeReachPerScale`、`visualScale` 和检查脚本算出的 `attackReach`。另查 `contactMask` 的引用、有效性与各动作帧数，以及弹速、弧高和溅射。未绑定的历史期次可为空。另存后检查 `.bytes` 是否仍引用源期，修改轮廓前在新期生成独立文件并重绑。见[模型轮廓与弹道接入](unity-integration.md#模型轮廓与弹道接入)。
- 另存和换队后搜索 `episodeNumber`、`SingleLine` 与 `HasEpisodeThreeFactions`。例如 `BattleSimulation.SingleLine`、`UI/MatchController.cs` 的音效绑定存在期号判断。逐项核对站位、镜头、飘字、音效与 HUD。复制资产不会自动把这些运行时分支带到新期。

| 调整项 | 入口 | EP01 对照 |
|---|---|---|
| 战线、人数、固定种子、弹珠 | MatchSetup、Plinko 资产 | 40 格、每方 120。上层发射节奏由 FactionPlinkoRig 控制 |
| 出兵与普通攻击 | Faction → roster → Unit | T1–T4 成本 1/4/9/18，召唤物在 summon 或 sponsorDrone |
| 碎骨 | Unit → skullSettings → values | 榴弹 115、射程 8、最多 5 个目标。碎甲 5 秒 ×1.2。近战切入 2.6、离开 3。半血狂暴攻击 ×1.3、攻速 ×1.25 |
| 血骑士 | Unit → bloodKnightSettings → values | 二阶段 280、3 格、间隔 2.15。倒地 5 秒，复活保护 4 秒。复活比例、刀的距离、回血和远程减伤分项调整 |
| 血归 | 同一资产 bind 系列 | T3/T4，5 秒每秒 150，初始冷却 0，冷却 12，目标重选间隔 10。重选限制不等于伤害免疫 |
| 阵营技 | Faction → factionSkill | 赞助 sponsorAttackSpeed = 2 表示攻速 +100%。隐匿 stealthRevealRange = 2、stealthRevealSeconds = 1。时长看 baseDurationSeconds |

保留旧模板缺省回退。新增能力优先沿用分期参数资产，保持阶段、状态、计时在运行实例里。共享的塔和判定逻辑改动仍影响历史期次。改完重新加载该期，检查血归跳数、死亡清场、实际命中帧和提示。

## 验证与交付

1. 运行 EpisodeTests 和 FactionArenaTests 的 EpisodePanel 测试，验证初始隐藏、临时换队、重开、恢复原组合与数值隔离。
2. 在隔离副本实际另存、改动新期单个参数、切回 EP01，再切回新期。对照双方四槽、召唤物、动画映射、弹珠和 Boss 参数。新增角色按 [Unity 接入](unity-integration.md) 和 [验收](balance-and-testing.md) 检查，记录未验证项。
3. 区分模拟数值一致、原生资源未变与逐帧画面一致。不得将固定种子描述为完整回放，也不要把普通回归测试当成批量胜率测试。
