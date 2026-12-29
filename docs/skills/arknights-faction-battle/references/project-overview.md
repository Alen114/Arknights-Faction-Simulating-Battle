# 项目地图和现有基准

以本机 EP01 为例。以下数值帮助定位，切换对局后重新读取。

## 从现场追踪

- Unity 2020.3.48f1 LTS，Built-in 2D、Gamma、物理步长 0.02 秒，C# 8 / .NET Standard 2.0，spine-unity 3.8。确认 `SPINE_38_ENABLED` 与程序集条件。保留当前插件、层矩阵、中文 TMP 回退和 .meta GUID。
- `Assets/_Project/Scenes/ArenaMain.unity` 中的 `defaultMatchSetup` 指向对局。用 `.meta` 内 GUID 查到 `ScriptableObjects/Resources/Episodes/EP01`（旧生成模板在 `ScriptableObjects/Matches`），再沿 `leftFaction/rightFaction → roster[0..3] / factionSkill → spineAnimationMap / summon / sponsorDrone` 追踪。角色身份看 `unitId`，文件名或显示名可能是别名。`availableFactions` 和当前出战名单意义不同。
- `scripts/inspect_faction.py` 用 Python 3.10+ 与 PyYAML 安全读取当前单文档 Unity 文本资产，默认从场景查对局，可用 `--episode 1` 指定期号，或用 `--match Assets/_Project/ScriptableObjects/Matches/MatchSetup_Default.asset`。搜索范围为 `ScriptableObjects` 下的资产。缺依赖、格式变化或外置引用时，手查 GUID 和 Inspector。它不读取正在运行的临时状态。
- `Scripts/UI/MatchController.cs` 启动、换队、清理和重新开局。`Core/MatchEventBus.cs` 与 `MatchEvents.cs` 传递变化。`Plinko/FactionPlinkoRig.cs` 驱动球和出兵，`Battle/BattleSimulation.cs` 推进战斗。`Visual/BattleScenePresenter.cs` 与 UI 消费状态。`Visual.Spine38` 管模型，`Editor.Spine38` 负责编辑器装配。

## 当前对局

| 项目 | EP01 参考 |
|---|---|
| 上下分屏 | 33.25% 弹珠，66.75% 战场。高度缩放不改碰撞。保留中央对阵、战术地图、阵营色飘字、T3/T4 血条和存活单位追踪 |
| 上层 | 技能/分裂/出兵宽比 101/48/91。每 60 秒发射间隔从 5 降到 4、3、2、1 秒。分裂双球按原路径回运后连发 |
| 下层 | 0/60/120/180 秒解锁，成本 1/4/9/18 球。每侧 T2–T4 有效球每满 12 颗再增援一个 T1，不扣原槽。保持炮口自然随机，解锁不加速瞄准 |
| 战斗 | 40 格，每边上限 120，单路自动推进、近战与非锁头抛物线。塔 2500 血，普通攻击 0.25 秒一次、70 伤害，治疗间隔 1 秒、每次 16。核对塔技能和致死边界 |
| 两侧 | 整合运动本队 `reunion_main` 对卡西米尔骑士团 `kazimierz_knights`。士兵、弩手、重装防御者、碎骨，对无名独立骑士、无胄盟弩手、持盾独立骑士、血骑士 |
| 额外单位 | 凝血之刃 `enemy_1186_bldbld`、斗志昂扬无人机 `enemy_1106_byokai`。不要计入四档或 T1 数量 |

## 第三期可复用的实现

- `Visual.Spine38/ContactBaker.cs` 生成模型轮廓，`Data/ModelContact.cs` 读取动作帧。`Battle/BattleSimulation.cs` 处理飞行期间的扫掠和溅射。第三期的启用条件、其他期次的回退与实机核验见[接入说明](unity-integration.md#模型轮廓与弹道接入)。
- `UI/MatchTuning.cs` 管理本局配置副本与预设，`Battle/LiveTuning.cs` 更新运行状态。区分资产、已应用的本局值和待应用输入。见[局内数值调整](episode-management.md#局内数值调整)。

## 判断改动范围

玩家能看见的参数可能分三处。基础值看 `UnitDefinitionSO`，本期特殊数值查左右目录的 `SkullSettings`、`BloodKnightSettings` 和阵营技，运行时应用查 `UnitAbilities.cs`、`FactionMechanics.cs` 和 `FactionSkillController.cs`，重建值查 `SpineFactionAutoBuilder.cs`、`MvpSampleAssetsGenerator.cs` 实际写入点。例子是血骑士资产只写 230 攻击，二阶段 `Power` 为 280。实际显示还可能经 `MatchHudController.Layout.cs` 改名或覆盖配色。
