# AI Agent / 开发者项目交接文档（AGENT_HANDOFF）

> **文档目的**：帮助接手本仓库的 AI Agent 或开发者在零上下文情况下，迅速、准确地掌握项目技术栈、不可违背的红线约束、完整架构与数据流、当前所有生效的核心数值与机制、演进历史及已知注意事项，避免破坏既有设计或重复踩坑。
>
> **最后更新**：2026-12-20（对应 Unity 2020.3.48f1 LTS，离线 Roslyn 11 程序集严格 C# 8.0 `-warnaserror` 编译 0 错误 0 警告，EditMode 单元测试 43/43 全部通过）

---

## 1. 项目基础信息与铁律（Hard Constraints）

| 项目项 | 当前值 |
| :--- | :--- |
| 仓库地址 | `https://github.com/Alen114/Arknights-Faction-Simulating-Battle.git`（分支 `main`） |
| 引擎版本 | **Unity `2020.3.48f1 LTS`**（Built-in 2D Render Pipeline） |
| C# 语言版本 | **严格 C# 8.0 / `.NET Standard 2.0`** |
| 渲染色彩空间 & 物理步长 | **Gamma**，`Time.fixedDeltaTime = 0.02s`（50 Hz） |
| Spine 运行时 | 官方 `spine-unity 3.8`（通过全局宏 `SPINE_38_ENABLED` 控制激活） |
| 关键中文支持 | `Assets/_Project/Scripts/UI/ChineseFontFallbackBootstrap.cs`（动态加载系统微软雅黑/黑体做 TMP Fallback） |

### 严禁违背的 6 条红线
1. **严禁使用 C# 9.0+ 语法**：Unity 2020.3 编译器仅支持 C# 8.0。**禁止**使用 `record`、`init`、target-typed `new()`、顶级语句、`file` 作用域类型、模式匹配 `and`/`or`/`not` 组合器（用传统 `&&`/`||`/`!` 写法）。
2. **严禁修改或删除本机游戏客户端文件**：本机可能存在《明日方舟》客户端目录（`D:\Hypergryph Launcher\...`），**只能以只读方式读取/提取贴图，绝不允许修改、移动或删除其中任何文件**。
3. **严禁提交受版权保护的官方素材到 Git**：`.gitignore` 已屏蔽 `Assets/_Project/Art/SpineEnemies/*`（保留 `.gitkeep`）、`Assets/_Project/Art/ArknightsNative/*`（保留 `.gitkeep`）以及 `Assets/Spine Examples/`，**绝对不要解除忽略或强行 `git add -f`**。
4. **严禁覆盖或删除 `ChineseFontFallbackBootstrap.cs`**：负责运行时动态中文 TMP 字体回退，直接影响所有中文阵营名、技能名和 UI 文字显示。
5. **严禁破坏 11 程序集无环 `.asmdef` 依赖 DAG**：不要在 `Battle` 中引用 `Visual`/`UI`/`Plinko`，也不要在非 `Spine38` 程序集中直接 `using Spine;`。
6. **修改兵种资产数值时必须双端同步**：直接改 `Assets/_Project/ScriptableObjects/Units/Unit_*.asset` 时，**务必同步修改** `SpineFactionAutoBuilder.cs` 和 `MvpSampleAssetsGenerator.cs` 中对应的数值/配置，否则用户再次执行菜单重建场景时会被旧硬编码数值覆盖！

---

## 2. 11 程序集无环依赖图（`.asmdef` DAG）

```text
ArknightsPlinko.Data
  ▲
  ├── ArknightsPlinko.Core
  │     ▲
  │     ├── ArknightsPlinko.Battle          (纯逻辑战斗模拟，不依赖 Visual/Plinko/UI)
  │     │     ▲
  │     │     ├── ArknightsPlinko.Visual    (战场表现层、IUnitVisual、UnitVisualFactory)
  │     │     │     ▲
  │     │     │     └── ArknightsPlinko.Visual.Spine38   [defineConstraints: SPINE_38_ENABLED]
  │     │     │                                          (仅此处引用 spine-unity，通过 [RuntimeInitializeOnLoadMethod]
  │     │     │                                           向 UnitVisualFactory 与 UnitStandeeRegistry 注册)
  │     └── ArknightsPlinko.Plinko          (弹珠物理盘、钉阵、封锁墙、分裂回运)
  │           ▲
  │           └── ArknightsPlinko.UI        (MatchController、HUD、相机、小地图、飘字、字体回退)
  │                 ▲
  │                 ├── ArknightsPlinko.Editor           [includePlatforms: Editor]
  │                 │     ▲
  │                 │     └── ArknightsPlinko.Editor.Spine38  [Editor + SPINE_38_ENABLED]
  │                 ├── ArknightsPlinko.Tests.EditMode   [Editor + UNITY_INCLUDE_TESTS, 含 UnityEngine.UI & Unity.TextMeshPro]
  │                 └── ArknightsPlinko.Tests.PlayMode   [UNITY_INCLUDE_TESTS]
```

### Layer 8–14 与 Physics2D 隔离矩阵
由 `ProjectSettingsBootstrapper.cs`（菜单 `1. Apply Project Layers & Physics`）配置：

| Layer | 名称 | 相机归属 | Physics2D 碰撞规则 |
| :---: | :--- | :--- | :--- |
| 8 | `PlinkoBoardLeft` | `PlinkoCamera` | 仅与 Layer 9 碰撞 |
| 9 | `PlinkoBallLeft` | `PlinkoCamera` | 与 Layer 8、9 碰撞（左右完全隔离） |
| 10 | `PlinkoBoardRight` | `PlinkoCamera` | 仅与 Layer 11 碰撞 |
| 11 | `PlinkoBallRight` | `PlinkoCamera` | 与 Layer 10、11 碰撞 |
| 12 | `BattleBackground` | `BattleCamera` & `TacticalMapCamera` | 无物理碰撞 |
| 13 | `BattleUnit` | `BattleCamera` & `TacticalMapCamera` | 无物理碰撞（纯 C# 1D 仿真） |
| 14 | `BattleVfx` | `BattleCamera` & `TacticalMapCamera` | 无物理碰撞 |

---

## 3. 核心脚本地图

### `Data`（`Assets/_Project/Scripts/Data/`）
- `Enums.cs`：`FactionSide`, `UnitArchetype`, `MatchPhase`, `PlinkoSlotType`, `ProjectileVisualKind (Auto/CrossbowBolt/Arrow/ArtilleryShell/ArtsOrb)`, `HitEffectKind (MeleeSlash/HeavySlam/ArrowPierce/ArtilleryBlast/ArtsBurst/TowerArts)`
- `UnitDefinitionSO.cs`：兵种数值、弹珠消耗、解锁时间、`projectileKind`/`projectileArcHeight`/`projectileSplashRadius` 及自动推断方法 `ResolveProjectileKind`
- `FactionDefinitionSO.cs`、`FactionSkillSO.cs`、`StatBuffFactionSkillSO.cs`、`MatchSetupSO.cs`、`PlinkoBoardConfigSO.cs`、`SpineAnimationMapSO.cs`、`UnitTraitSO.cs`（Phase 2 预留特性插槽）

### `Core`（`Assets/_Project/Scripts/Core/`）
- `MatchEventBus.cs`、`MatchEvents.cs`：解耦事件总线（含 `SkillBallScoredEvent`, `UnitChargeChangedEvent`, `UnitSpawnRequestedEvent`, `UnitDamagedEvent`[带 `HitKind`/`HitDirection`], `BaseDamagedEvent`[带 `HitKind`], `ProjectileDetonatedEvent`, `BaseEmergencyPurgeEvent`, `PlinkoSupplyChangedEvent`[带 `UpperFireIntervalSeconds`] 等）
- `DeterministicRng.cs`、`TimeScaleController.cs`、`MatchValidator.cs`、`UnitStandeeRegistry.cs`（解耦下层槽位 Spine 站姿立绘生成）

### `Battle`（`Assets/_Project/Scripts/Battle/`）
- `BattleSimulation.cs`：纯 C# 1D 战斗引擎（无 Unity 物理依赖），驱动单位行动状态机、近战起手锁敌跟进、抛物线非锁头弹幕、L-44 留声机直线精准锁敌、500 HP 残血清屏冲击波
- `BattleUnitState.cs`：单位状态（`Move / Windup / Cooldown / Dead`、`LockedTargetUnitId`、`LockedTargetIsBase`、`ResetToMoveAfterWhiff`、护盾优先承伤）
- `ProjectileState.cs`：统一支持**直线精准追踪**（`IsHoming=true, ArcHeight=0`，用于留声机塔）与**二次抛物线非锁头弹道**（`IsHoming=false, ArcHeight>0`，每帧解析计算切线角 `FlightAngleDeg`）
- `BaseTowerState.cs`：L-44 留声机防御塔状态与 500 HP 唯一残血清屏触发器
- `FactionSkillController.cs`、`IDamageable.cs`

### `Plinko`（`Assets/_Project/Scripts/Plinko/`）
- `FactionPlinkoRig.cs`：单侧双层弹珠总控（时间制发射表、`SPLIT` 慢速底轨回运 + 抵达后立刻连发 2 颗、下层发射与槽位充能、炮管后坐力动画）
- `PlinkoBoardGenerator.cs`：程序化构建上下槽体、45° 警示斜坡、弧形传送带钉阵、上层 `5/15:3/15:7/15` 三槽与下层 4 槽 + 竖直封锁墙
- `PlinkoConveyorPegTrack.cs`：沿凸抛物线匀速循环移动并自转的运动学 `Rigidbody2D` 金属钉轨道
- `PlinkoSlidingLockWall.cs`：下层竖直弹性反弹封锁墙 + 半透明暗色磨砂幕帘 + 发光边界，匀速推进 180s
- `PlinkoBallAgent.cs`、`PlinkoBallPool.cs`、`PlinkoSlotGate.cs`、`PlinkoSlotTrigger.cs`

### `Visual` & `Visual.Spine38` & `Shaders`
- `BattleScenePresenter.cs`：战场全视觉同步（1.2x 单位、脚下接触阴影、仅 T4 显示血条/护盾/菱标、L-44 蓝红留声机与双层旋转光环/能量粒子、同步扩散清屏波、实体箭矢/炮弹/法球与拖尾、多层原生打击特效、`_dyingGhosts` 脱离仿真完成三段死亡溶解与三角碎片）
- `IUnitVisual.cs`、`UnitVisualFactory.cs`（含 `BattleUnitScaleMultiplier = 1.20f` 与死亡溶解材质共享资源）、`PlaceholderUnitVisual.cs`
- `Spine38UnitVisual.cs`：Spine 3.8 运行时表现、从 `.skel` 读取 `OnAttack` 事件时间作为精确前摇、原地受击闪光微震动、`CustomMaterialOverride` + `MaterialPropertyBlock` 驱动死亡变黑溶解
- `Assets/_Project/Shaders/SpineArknightsDeath.shader`：兼容 Spine Premultiplied Alpha 与 Straight Alpha 的物体空间噪声溶解 Shader（`Arknights/SpineDeathDissolve`）

### `UI` & `Editor` & `Editor.Spine38`
- `MatchController.cs`：对局主协调器（校验 → 初始化仿真/弹珠/表现/HUD/相机 → `FixedUpdate` 推进仿真 → `LateUpdate` 同步画面）
- `MatchHudController.cs`：顶部 `FIRE Xs` 档位角标、基地血条与 500 血刻度线、阵营技能分段充能条、下层槽位计数、镜像右侧旗舰头像、胜利横幅
- `PlinkoHudAnchorSync.cs`：每帧按 `PlinkoCamera.WorldToScreenPoint` 将上层标签、下层计数、角标与 `LOCKED XX%` 精确贴合世界坐标（兼容 Free Aspect）
- `FrontlineCameraController.cs`、`ResponsivePlinkoCamera.cs`、`TacticalMapUI.cs`、`FloatingDamageTextPool.cs`、`DebugControlBarUI.cs`、`ChineseFontFallbackBootstrap.cs`
- `ProjectSettingsBootstrapper.cs`、`MvpSampleAssetsGenerator.cs`、`SpineAssetNormalizer.cs`
- `SpineAnimationNameMatcher.cs`、`SpineFactionAutoBuilder.cs`

---

## 4. 当前生效的核心机制与精确数值表

### 4.1 视口与画面比例
- `PlinkoCamera`：`rect = (0, 0.62, 1, 0.38)`（上 38%），`orthoSize = 2.52f`，`ResponsivePlinkoCamera` 目标水平宽 `23.4u`
- `BattleCamera`：`rect = (0, 0.00, 1, 0.62)`（下 62%），`orthoSize = 3.65f`，`TowerViewportMargin = 3.6f`
- `BattleUnitScaleMultiplier = 1.20f`（仅放大下方战场单位，不影响上方选兵展台立绘）
- 上下弹珠盘均从顶部裁切 1/6 空白顶棚：`BoardWidth = 7.6f`，`UpperHeight = LowerHeight = 2.38f`

### 4.2 上层弹珠盘（`DeliveryBoard`）
- **三栏宽度比例**（`PlinkoBoardGenerator`）：
  - `SKILL`：`5/15`（`2.533u`，不变）
  - `SPLIT`：`3/15`（`1.520u`，缩小原 1/3 宽度的 2/5）
  - `UNIT`：`7/15`（`3.547u`，承接缩小宽度）
- **时间制发射间隔**（`FactionPlinkoRig.GetUpperFireIntervalSeconds`，不受 SUPPLY 限制）：
  - `0~60s` → **`5.0s`**（首球开局 `0.8s` 发射）
  - `60~120s` → **`4.0s`**
  - `120~180s` → **`3.0s`**
  - `180~240s` → **`2.0s`**
  - `240s+` → **`1.0s`**
- **分裂逻辑**：落入 `SPLIT` 后生成 2 颗回运球（错开 `0.14s`），沿底轨与外墙慢速回运 `0.88s` 进入上层大炮，抵达后通过 `_splitImmediateBurstQueue` **立刻连续发射 2 颗**（间隔 `0.14s`），安全上限 `MaxConcurrentSplitTransit = 12`。
- **钉阵**：上层 10 颗、下层 9 颗凸抛物线循环旋转钉。

### 4.3 下层选兵槽（`CargoUnits`）与封锁墙
- **默认首发 2 支 Spine 阵营**（`baseMaxHp = 2500`）：
  - 整合运动本队：`T1 士兵(1球, 0s)` / `T2 弩手(2球, 60s)` / `T3 重装防御者(6球, 120s)` / `T4 塔露拉(14球, 180s)`
  - 卡西米尔骑士团：`T1 无名独立骑士(1球, 0s)` / `T2 无胄盟弩手(2球, 60s)` / `T3 持盾独立骑士(6球, 120s)` / `T4 血骑士(14球, 180s)`
- **封锁墙**：总时长 `180s` 匀速从 `+1.90` 滑向 `-3.80`：
  - `0s`：仅 T1 开放
  - `60s`：`x = 0.00`，T2 完全解锁
  - `120s`：`x = -1.90`，T3 完全解锁
  - `180s`：`x = -3.80`，T4 完全解锁且墙体退场

### 4.4 战斗模拟与防御塔
- **近战命中规则**：`MeleeBackDetectMargin = 0.55f`，`MeleeImpactReachGrace = 0.95f`，`MeleeImpactBackGrace = 0.95f`，锁定目标最大跟进容差 `MeleeLockedTargetMaxGrace = 1.65f`；前摇内目标全灭无命中时调用 `ResetToMoveAfterWhiff()` 立即跳过冷却。
- **击退规则**：已移除受击位移击退（`BattleSimulation.ApplyHitToUnit` 不再调用 `ApplyKnockback`），仅触发 `IUnitVisual.TriggerHitReact` 原地短促震动与微闪。
- **远程抛物线弹幕**：
  - 全部非锁头（`IsHoming = false`），起飞瞄准目标快照 X（单位目标叠加 `±0.14u` 自然散布）。
  - 箭/弩箭：单点窄判定 `±0.68u`（走位可躲，落空短暂扎地），自动弧高 `Arrow: clamp(dist*0.22, 0.65..2.20)`、`CrossbowBolt: clamp(dist*0.16, 0.48..1.50)`。
  - 迫击炮弹：高抛弧高 `clamp(dist*0.34, 1.35..3.60)`，默认溅射半径 `±1.45u`，落地必爆原生烟团与火花。
- **L-44 留声机防御塔（`BaseTowerState`）**：
  - **直线精准锁敌**（`IsHoming = true, ArcHeight = 0`）
  - `DefaultAttackRange = 9.0f`、`DefaultAttackInterval = 1.15f`、`DefaultAttackDamage = 88f`、`DefaultHealAmount = 16f`、`DefaultProjectileSpeed = 19.5f`
  - `500 HP` 首次触发唯一一次清屏冲击波（`PurgeWaveSpeed = 26f`，无 HUD 文字横幅）。
- **血条显示**：仅 `tier >= 4 || archetype == Boss` 创建并显示头顶血条/护盾条/Boss 菱标。

---

## 5. 完整修改演进历史

| 阶段 / Commit | 核心变更摘要 |
| :--- | :--- |
| `0d5e282` ~ `53ff1b8` | 初始化远程仓库与基础 README |
| `70d163a`（MVP v1） | 搭建 Unity 2020.3 11 程序集无环架构、双相机物理隔离、1D 战斗引擎、双层弹珠盘、占位视觉、前线镜头、小地图、HUD 与调试栏 |
| `d928a2c`（Spine 3.8 集成） | 接入官方 `spine-unity 3.8`；批量规范 `.skel.bytes`/`.atlas.txt`；实现 `SpineFactionAutoBuilder` 自动构建整合运动 vs 卡西米尔（24 个敌怪导入本地）；新增 `ChineseFontFallbackBootstrap` 动态中文字体回退 |
| `79d1184`（画面与留声机重构） | 重绘高清弹珠盘 UI；从本地客户端只读提取罗德岛场景地板与原生 L-44 蓝/红留声机 3D 渲染图、光环、弹道与冲击波；加入 500 HP 物理同步无字清屏波；解决弹珠卡底与数值平衡 |
| **本次提交（v2 完整迭代）** | 1. 上下层钉阵改为凸抛物线循环旋转传送带（`PlinkoConveyorPegTrack`）<br>2. 实装明日方舟原生三段式死亡消散（`SpineArknightsDeath.shader` + `_dyingGhosts` + 噪声溶解 + 三角碎片）与右侧旗舰立绘水平镜像、整体 UI/血条/阴影/飘字升级<br>3. 画面重构为 **38% 顶切弹珠盘 / 62% 扩大战场 + 1.2x 战场角色**；下层解锁由斜挡板改为**竖直弹性匀速封锁墙（`PlinkoSlidingLockWall`）**，解锁节奏调优为 **60s T2 / 120s T3 / 180s T4**，T4 成本设为 **14 球**<br>4. 排查并修复近战 `OnAttack` 前摇位移导致挥空 0 伤害 Bug（起手锁敌 + 劈砍跟进容差 + 挥空跳冷却）<br>5. 实装**远程抛物线非锁头弹幕**（可走位躲避、箭/弩/炮弹/法球自动实体匹配 + 原生拖尾 + 全角色原生刀光/星芒/爆炸烟火打击特效与受击抖动）<br>6. L-44 留声机改为高速直线精准锁敌（`1.15s/发`, `88` 伤）<br>7. 上层三栏比例改为 **`5/15 : 3/15 : 7/15`**；去掉除 T4 外所有兵种血条；删除受击位置击退<br>8. 上层大炮改为**纯时间分段射速（`5s→4s→3s→2s→1s`，解除 SUPPLY 限制）**，分裂栏改为慢速底轨运回大炮后**立刻连发 2 颗球** |

---

## 6. 本机外部资产源与离线验证说明（仅本机环境参考）

- **本地已提取但 `.gitignore` 忽略的素材目录**：
  - `Assets/_Project/Art/SpineEnemies/`：当前本机已导入 24 个明日方舟敌怪 Spine 3.8 目录（整合运动 + 卡西米尔骑士团 / 无胄盟）。
  - `Assets/_Project/Art/ArknightsNative/{Stage,Gramophone,BattleFX}/`：当前本机已从 `D:\Hypergryph Launcher\games\Arknights Game\Arknights_Data\StreamingAssets\AB\Windows` **只读提取**（使用 UnityPy + 明日方舟自定义 LZ4AK 解压器）的全部高清原生贴图。
  - 原始素材索引与 Python 导入脚本位于本机 `D:\Arknights_Raw_Library\tools\`（`build_enemy_index.py`、`import_enemies_to_unity.py`），不在本 Git 仓库内。
- **测试套件（43 项 EditMode + 2 项 PlayMode）**：
  - `Assets/_Project/Tests/EditMode/`：6 个文件（`AssemblyBoundaryTests`, `BattleSimulationTests`, `CameraAndTacticalMapTests`, `CoreInfrastructureTests`, `MatchValidatorTests`, `VisualAdapterTests`）。
  - `Assets/_Project/Tests/PlayMode/`：2 个文件（`PlinkoSystemPlayModeTests`, `FullMatchEndToEndPlayModeTests`）。
  - 在 Unity Editor 中可通过 `Window -> General -> Test Runner` 运行全部 EditMode 与 PlayMode 测试。
  - 若终端无法启动 Unity 批处理（如正在打开 Unity Editor 或无 CLI 许可），可用 `.NET SDK` 的 Roslyn `csc.dll` 按 11 个 `.asmdef` 顺序加 `-langversion:8.0 -warnaserror` 做严格语法/依赖检查，但涉及 Unity 场景序列化、渲染、Shader 与 Physics2D 物理手感的改动，**务必在回应中明确提醒用户在 Unity PlayMode 下实机验证**。

---

## 7. 接手常见坑（Gotchas）与后续扩展建议

### 常见坑
1. **新增 `[SerializeField]` 贴图引用后必须重新构建场景**：凡是在 `BattleScenePresenter`、`FactionPlinkoRig`、`MatchHudController` 上新增贴图字段时，必须同步在 `MvpSampleAssetsGenerator.BuildArenaScene` 中加载并赋值，并提醒用户在 Unity 中执行一次 `Tools -> Arknights Plinko -> 4. Auto-Build Imported Spine Factions` 更新 `ArenaMain.unity`。
2. **`Unit_*.asset` 与编辑器脚本双写**：脚本化资产已入库，但重新执行菜单 4 会重写首发 8 怪与扫描怪的属性，因此数值调整必须同时改 `.asset` 与 `SpineFactionAutoBuilder.cs` / `MvpSampleAssetsGenerator.cs`。
3. **Spine PMA 材质与颜色设置**：给存活 Spine 单位做闪光或高亮时，切勿破坏死亡流程中的 `CustomMaterialOverride` 与 `_Darken/_Dissolve` 属性；`Spine38UnitVisual` 中已用 `_isDead` 严格隔离。
4. **轻灰地板上的视觉对比度**：罗德岛地板是浅灰亮底（`~RGB 205`），纯 Additive 白色特效容易发白看不清，箭矢拖尾、近战刀光与炮弹烟雾均采用 Alpha-Blend（`Sprites/Default`）为主、Additive 仅作核心高光，新增特效请延续此原则。

### 推荐下一步扩展方向
- **扩展更多阵营与炮手/术师入队**：目前 24 个本地敌怪中已包含 `enemy_1024_mortar`（炮手）、`enemy_1011_wizard`（术师）、`enemy_1182/1183`（青金双箭手）、`enemy_1184`（烛骑士）等，可直接组建新 `FactionDefinitionSO` 测试多阵营大乱斗。
- **Phase 2 特殊词条（`UnitTraitSO`）**：已在 `UnitDefinitionSO.traits` 预留插槽，可用于实现双阶段 Boss、灼燃/法伤、召唤物、隐匿等明日方舟特色机制。
- **音效系统（AudioManager）**：当前为纯视觉模拟，可订阅 `MatchEventBus` 已有事件（`UnitDamagedEvent`、`ProjectileDetonatedEvent`、`BaseEmergencyPurgeEvent`、`TowerAttackedEvent` 等）零侵入接入打击/射箭/爆炸/撞钉音效。
