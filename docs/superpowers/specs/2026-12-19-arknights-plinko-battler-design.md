# 明日方舟小球阵营模拟战（Unity MVP 通用骨架）设计文档

- **日期**：2026-12-19
- **目标引擎**：Unity 2020.3.48f1 LTS（2D Built-in Render Pipeline）+ 官方 `spine-unity 3.8`
- **产品定位**：全自动阵营模拟战 / 斗蛐蛐工具（选定双方阵营后全自动演化，重观赏演出、倍速控制与低成本扩展新阵营）
- **参考原型**：双层 Plinko 弹珠经济盘 + 横版 2D 推塔自走棋（参考 B 站《游击纵队 VS 战术佣兵，小球阵营模拟战#1》分屏结构）
- **版权声明**：本项目仅用于非商用同人学习、技术研究与娱乐创作，《明日方舟》相关角色形象、骨骼动画、音效等素材版权归鹰角网络及相关权利人所有。

---

## 1. 范围与边界

### 1.1 MVP 范围（本设计覆盖）
1. **工程与分屏框架**：Unity 2020.3 LTS（Built-in 2D, Gamma 色彩空间）双正交相机分屏 + 物理层完全隔离 + 模块化 `.asmdef` 架构。
2. **数据驱动配置层**：基于 `ScriptableObject` 的阵营、兵种、阵营技能、弹珠盘与对局配置体系，内置 2 套完整可运行的占位示例阵营。
3. **上半屏双层弹珠系统（`PlinkoSystem`）**：左右对称镜像生成的上层分流盘（`SKILL / SPLIT / UNIT`）与下层 4 阶兵种充能盘（含 `LOCKED` 渐进解锁挡板、对象池、球数上限与防卡死机制）。
4. **下半屏横版战斗模拟（`BattleSystem`）**：1D 逻辑轴 + 2D 视觉纵深的推塔战斗引擎，支持 4 类通用兵种原型（`Melee`、`Ranged`、`ShieldTank`、`Boss`）、护盾、击退、弹道、阵营 `0/10` 充能与叠层 Buff、双方基地胜负判定。
5. **可插拔视觉层与 Spine 3.8 适配**：统一 `IUnitVisual` 接口，默认内置 `PlaceholderUnitVisual`（无外部素材即可完整试跑），提供 `Spine38UnitVisual` 适配器与 `.atlas -> .atlas.txt` 导入校验工具。
6. **观赏 HUD 与录屏调试栏**：自动前线镜头、实时小地图（含视野框）、血条/伤害飘字、阵营技能条，以及可一键隐藏的控制栏（选阵营、暂停、`1x/2x/4x` 倍速、重开、手动刷兵）。
7. **自动化测试与验收**：核心战斗逻辑的 EditMode 单元测试 + 弹珠与刷兵联动的 PlayMode 集成测试。

### 1.2 明确不纳入 MVP（Phase 2 延后，但预留接口）
- 具体阵营的专属复杂机制（空中无人机 `<破片>/<铁砧>`、范围分伤光环、定时高优先级投矛等），在 MVP 中通过 `UnitTraitSO` 与 `FactionSkillSO` 预留抽象扩展点。
- 单位首次登场时的暂停解说弹窗卡。
- 多阵营淘汰赛赛程管理与自动批量跑胜率统计器。
- 玩家手动干预玩法（手动控炮、肉鸽选卡、PVP 输入）。
- 完整方舟音效包集成（MVP 仅预留事件回调钩子）。

---

## 2. 开发环境与工程基础配置（方案 A）

| 配置项 | 选型与参数 | 原因 |
| :--- | :--- | :--- |
| Unity 版本 | `2020.3.48f1` LTS（2D Built-in 模板） | 官方 `spine-unity 3.8` 最高认证版本，原样直读方舟 `.skel`，零 API 编译报错与转换损耗 |
| 渲染管线 | Built-in Render Pipeline (2D) | 与 `spine-unity 3.8` 默认 `Spine/Skeleton` 着色器 100% 兼容 |
| Color Space | `Gamma` | 匹配方舟原生 Premultiplied Alpha (PMA) 贴图，防止边缘发黑/泛灰 |
| Fixed Timestep | `0.02s`（50Hz），`Maximum Allowed Timestep = 0.06s` | 保证 `1x / 2x / 4x` 倍速下弹珠物理与战斗结算稳定 |
| 参考分辨率 | `1920 x 1080`（16:9），Canvas Scaler 设为 `Scale With Screen Size` | 适配标准横屏录屏与斗蛐蛐视频发布比例 |
| 必备插件 | 官方 `spine-unity 3.8`、内置 `TextMeshPro`、内置 `Test Framework` | 最小外部依赖，无商业付费插件门槛 |

### 2.1 分屏相机与渲染分层

| 相机 / Canvas | Viewport Rect | 渲染 Layer（Culling Mask） | 行为 |
| :--- | :--- | :--- | :--- |
| `PlinkoCamera`（正交） | `X: 0..1, Y: 0.50..1.00` | `PlinkoBoardLeft`, `PlinkoBallLeft`, `PlinkoBoardRight`, `PlinkoBallRight` | 固定不动，左右两个弹珠盘分别摆放在视野左右两侧，中间留空给 UI 面板 |
| `BattleCamera`（正交） | `X: 0..1, Y: 0.00..0.50` | `BattleBackground`, `BattleUnit`, `BattleVfx` | 沿 X 轴平滑追踪双方前线中点，不与上半屏互相遮挡 |
| `HudCanvas`（Screen Space - Overlay） | 全屏 | `UI` | 承载中上 `VS` 栏、实时小地图 `TacticalMap`、中段双方基地血量与 `0/10` 技能条、胜利横幅、可隐藏调试栏 |

### 2.2 Physics2D Layer 与碰撞矩阵

| Layer 编号 | 名称 | 用途与允许碰撞对象 |
| :--- | :--- | :--- |
| `8` | `PlinkoBoardLeft` | 左弹珠盘静态钉子/边界/槽位，仅与 `PlinkoBallLeft` 碰撞 |
| `9` | `PlinkoBallLeft` | 左阵营弹珠，仅与 `PlinkoBoardLeft`、`PlinkoBallLeft` 碰撞（球间碰撞可配置开关，默认开启） |
| `10` | `PlinkoBoardRight` | 右弹珠盘静态钉子/边界/槽位，仅与 `PlinkoBallRight` 碰撞 |
| `11` | `PlinkoBallRight` | 右阵营弹珠，仅与 `PlinkoBoardRight`、`PlinkoBallRight` 碰撞 |
| `12` | `BattleBackground` | 战场纯背景地砖与基地装饰，无物理碰撞 |
| `13` | `BattleUnit` | 战场单位与基地表现层，无 Physics2D 碰撞（横版战斗使用纯逻辑 1D 轴结算，零物理抖动） |
| `14` | `BattleVfx` | 弹道、受击闪光与粒子特效，无物理碰撞 |

---

## 3. 目录结构与程序集依赖边界

业务代码全部收口在 `Assets/_Project/` 下，与第三方插件目录 `Assets/Spine/` 物理隔离：

```text
Assets/
├── Spine/                              # 官方 spine-unity 3.8 插件（保持原样）
└── _Project/
    ├── Art/
    │   ├── Placeholders/               # MVP 占位图形与材质
    │   ├── Environment/                # 切尔诺伯格风格地砖与基地塔素材
    │   └── SpineEnemies/               # 按 <enemy_id>/ 存放方舟 .skel/.atlas.txt/.png
    ├── Prefabs/
    │   ├── Plinko/                     # 弹珠、钉子、发射器、槽位、整套弹珠盘预制体
    │   ├── Battle/                     # 单位根节点、弹道、基地塔、伤害飘字
    │   └── UI/                         # HUD 与调试栏预制体
    ├── Scenes/
    │   └── ArenaMain.unity             # 主模拟战场景
    ├── ScriptableObjects/
    │   ├── Factions/                   # 阵营资产（含 2 套内置占位阵营）
    │   ├── Units/                      # 兵种资产（每阵营 4 个）
    │   ├── Skills/                     # 阵营技能资产
    │   ├── Plinko/                     # 弹珠盘参数资产
    │   └── Matches/                    # 默认对局预设
    ├── Scripts/
    │   ├── Data/                       # ArknightsPlinko.Data.asmdef
    │   ├── Core/                       # ArknightsPlinko.Core.asmdef
    │   ├── Plinko/                     # ArknightsPlinko.Plinko.asmdef
    │   ├── Battle/                     # ArknightsPlinko.Battle.asmdef
    │   ├── Visual/                     # ArknightsPlinko.Visual.asmdef
    │   ├── Visual.Spine38/             # ArknightsPlinko.Visual.Spine38.asmdef (自动探测 Spine 存在)
    │   ├── UI/                         # ArknightsPlinko.UI.asmdef
    │   └── Editor/                     # ArknightsPlinko.Editor.asmdef
    └── Tests/
        ├── EditMode/                   # ArknightsPlinko.Tests.EditMode.asmdef
        └── PlayMode/                   # ArknightsPlinko.Tests.PlayMode.asmdef
```

### 程序集单向依赖规则（严禁循环引用）
- `Data` → 无内部依赖（仅 UnityEngine）。
- `Core` → `Data`。
- `Plinko` → `Data`, `Core`（**不引用 `Battle` 与 `UI`**）。
- `Battle` → `Data`, `Core`（**不引用 `Plinko`、`UI` 与 `Spine`**）。
- `Visual` → `Data`, `Core`, `Battle`。
- `Visual.Spine38` → `Data`, `Core`, `Battle`, `Visual`, `spine-unity`（通过 `defineConstraints: ["SPINE_38_ENABLED"]` 门控：未导入 `.unitypackage` 前整个占位工程零报错编译运行；导入官方 `spine-unity 3.8` 后，由 `Editor` 侧启动校验脚本自动检测 `Assets/Spine/Runtime` 并添加 `SPINE_38_ENABLED` 宏激活真实 Spine 适配）。
- `UI` → `Data`, `Core`, `Plinko`, `Battle`。

---

## 4. 数据驱动配置层（ScriptableObject）

### 4.1 枚举与基础类型
- `FactionSide`：`Left = 0`, `Right = 1`
- `UnitArchetype`：`Melee`, `Ranged`, `ShieldTank`, `Boss`
- `MatchPhase`：`Setup`, `Running`, `Ended`

### 4.2 核心资产字段定义

#### `UnitDefinitionSO`
| 字段 | 类型 | 说明与约束 |
| :--- | :--- | :--- |
| `unitId` | `string` | 唯一标识（如 `guerrilla_warrior`） |
| `displayName` | `string` | 界面显示名 |
| `tier` | `int` (`1..4`) | 对应下层弹珠仓 1~4 阶槽位 |
| `archetype` | `UnitArchetype` | 通用原型分类 |
| `plinkoBallCost` | `int` (`>= 1`) | 下层槽位刷出一个该单位所需的球数（典型值 `1 / 2 / 7 / 15`） |
| `unlockAtSeconds` | `float` (`>= 0`) | 开局多少秒后解锁下层槽位（典型值 `0 / 0 / 120 / 180`） |
| `maxHp` | `float` (`> 0`) | 最大生命值 |
| `initialShield` | `float` (`>= 0`) | 初始护盾值（`ShieldTank` 默认 > 0） |
| `attackDamage` | `float` (`>= 0`) | 单次攻击基础伤害 |
| `attackInterval` | `float` (`> 0.1`) | 攻击间隔（秒） |
| `attackWindupRatio` | `float` (`0.1..0.9`) | 前摇占比（无 Spine 事件帧时按此时刻结算伤害） |
| `attackRange` | `float` (`> 0`) | 攻击射程（逻辑轴单位） |
| `maxTargets` | `int` (`>= 1`) | 单次攻击最多命中目标数（近战顺劈/Boss AOE） |
| `moveSpeed` | `float` (`>= 0`) | 逻辑轴移动速度（单位/秒） |
| `knockbackForce` | `float` (`>= 0`) | 命中施加的击退距离 |
| `knockbackResist` | `float` (`0..1`) | 击退抗性（`1` 为完全霸体） |
| `projectileSpeed` | `float` (`>= 0`) | `Ranged` 弹道飞行速度（`> 0` 时发射弹道，`0` 为瞬发命中） |
| `visualScale` | `float` (`> 0`) | 单位视觉缩放倍率 |
| `placeholderColor` | `Color` | 占位视觉颜色 |
| `spineAnimationMap` | `SpineAnimationMapSO` | 可选：绑定真实 Spine 3.8 资产与动作名映射表 |
| `traits` | `List<UnitTraitSO>` | Phase 2 扩展插槽（MVP 为空列表） |

#### `FactionSkillSO`（抽象基类）与 `StatBuffFactionSkillSO`（MVP 实现）
- 基类通用字段：`skillName`、`ballsRequired`（默认 `10`）、`stackPercentPerBall`（每颗技能球永久叠加的百分比，如 `2f` 表示 `+2%`）、`baseDurationSeconds`（默认 `5f`）。
- `StatBuffFactionSkillSO` 附加字段：`baseAttackBonusPercent`（默认 `20%`）、`stackToAttackRatio`（如 `0.5f` 表示 `+100%` 叠层额外提供 `+50%` 攻击力）、`stackToDurationRatio`（如 `1.0f` 表示 `+100%` 叠层使持续时间翻倍）、`moveSpeedBonusPercent`（如 `15%`）。

#### `FactionDefinitionSO`
- `factionId`、`factionName`、`themeColor`、`flagshipSprite`、`baseMaxHp`（默认 `2500`）
- `UnitDefinitionSO[4] roster`（长度必须为 4，按 `tier` 1 → 4 升序排列）
- `FactionSkillSO factionSkill`

#### `PlinkoBoardConfigSO`
- 上层板：`upperSupplyInterval`（基础补给球间隔，默认 `1.8s`）、`upperInitialSupply`（开局球数，默认 `5`）、`splitMultiplier`（进入 `SPLIT` 槽回填球数，默认 `2`）、`upperPegRows / upperPegCols`、`launcherSwingAngle`、`launcherSwingSpeed`、`launchSpeed`。
- 下层板：`lowerLaunchInterval`（下层发球最小间隔，默认 `0.25s`）、`lowerPegRows / lowerPegCols`、`lowerLaunchSpeed`。
- 稳定性保护：`maxActiveBallsPerSide`（默认 `60`）、`maxQueuedBallsPerSide`（默认 `80`）、`ballBounciness`（默认 `0.55`）、`stuckVelocityThreshold`（`0.15`）、`stuckDurationSeconds`（`0.8s`）、`ballMaxLifetimeSeconds`（`12s`）。

#### `MatchSetupSO`
- `leftFaction`、`rightFaction`、`plinkoConfig`、`laneLength`（默认 `40f` 逻辑单位）、`maxUnitsPerSide`（默认 `120`）、`useFixedSeed`（`bool`）、`randomSeed`（`int`）。

---

## 5. 核心模块详细设计

### 5.1 Core 与事件总线（`MatchController` & `MatchEventBus`）
- **生命周期状态机**：`Setup`（校验 `MatchSetupSO`、重置对象池与左右盘、初始化双方基地与技能器）→ `Running`（驱动弹珠与战斗）→ `Ended`（冻结发球与战斗推进，保留现场画面并展示胜者横幅）。
- **倍速控制（`TimeScaleController`）**：支持 `0x`（暂停）、`1x`、`2x`、`4x`，统一修改 `Time.timeScale`，同时**保持 `Time.fixedDeltaTime = 0.02f` 恒定不随倍速放大**，并将 `Time.maximumDeltaTime` 动态设为 `0.06f * Mathf.Max(1f, timeScale)`，确保 `4x` 下仍能完整步进物理且不发生穿透。
- **强类型事件总线（`MatchEventBus`）**：由 `MatchController` 持有并通过依赖注入传入各子系统（避免难以测试的全局静态单例），核心事件包括：
  1. `SkillBallScoredEvent(FactionSide side)`
  2. `UnitChargeChangedEvent(FactionSide side, int slotIndex, int current, int cost, bool isLocked, float unlockProgress)`
  3. `UnitSpawnRequestedEvent(FactionSide side, UnitDefinitionSO unitDef)`
  4. `UnitSpawnedEvent(BattleUnitSnapshot unit)`
  5. `UnitDamagedEvent(int unitId, float damage, float shieldAbsorbed, float worldX, float worldY)`
  6. `UnitDiedEvent(int unitId, FactionSide side)`
  7. `BaseDamagedEvent(FactionSide side, float currentHp, float maxHp, float damage)`
  8. `FactionSkillStateChangedEvent(FactionSide side, int charge, int required, float stackPercent, bool isActive, float remainingSeconds)`
  9. `MatchEndedEvent(FactionSide winner)`

### 5.2 上半屏双层弹珠物理系统（`PlinkoSystem`）
左右两方各实例化一套 `FactionPlinkoRig`，通过 `mirrorX = (side == Left ? 1f : -1f)` 实现布局镜像。

1. **上层 `DeliveryBoard`**：
   - 定时向 `upperSupplyQueue` 补球；炮口在外侧墙持续小幅摆动，以 `launchSpeed` + 轻微随机角扰动（取自本局随机数生成器）发射小球。
   - 底部 3 个 `BoxCollider2D (isTrigger = true)` 槽位按 `mirrorX` 对称排布（左盘自左向右为 `SKILL | SPLIT | UNIT`，右盘自左向右为 `UNIT | SPLIT | SKILL`）：
     - 命中 `SKILL`：回收球，发布 `SkillBallScoredEvent(side)`。
     - 命中 `SPLIT`：回收球，向 `upperSupplyQueue` 追加 `splitMultiplier` 颗球（若队列已达 `maxQueuedBallsPerSide` 则截断为上限，防止无限堆积）。
     - 命中 `UNIT`：回收球，向本方下层 `lowerLaunchQueue` 追加 `1` 颗球。
2. **下层 `CargoUnitsBoard`**：
   - 炮口固定在**内侧**（紧邻 Tier 1 槽位），按 `lowerLaunchInterval` 从 `lowerLaunchQueue` 射球穿过下层钉阵。
   - 4 个槽位由内向外对应 `roster[0..3]`（Tier 1 → Tier 4）。
   - **渐进解锁挡板**：当 `elapsedMatchTime < unitDef.unlockAtSeconds` 时，该槽位处于 `LOCKED` 状态，启用槽口上方的倾斜 `EdgeCollider2D` 把落向该槽的球弹向已解锁的低阶槽位，并周期推送解锁进度给 UI；时间到达后关闭斜挡板并开放计数。
   - 槽位命中计满 `plinkoBallCost` 后清零并发布 `UnitSpawnRequestedEvent(side, unitDef)`。
3. **对象池与防卡死（`PlinkoBallPool` & `PlinkoBallAgent`）**：
   - `PlinkoBallAgent` 在 `FixedUpdate` 中监控自身速度与存活时长：
     - 连续 `stuckDurationSeconds`（`0.8s`）速度模长 `< stuckVelocityThreshold`（`0.15`）→ 施加微小随机横向冲量脱困；
     - 存活超过 `ballMaxLifetimeSeconds`（`12s`）→ 强制回收到对象池并退回对应层队列，确保不丢球、不堵死。
   - 单边活跃球数达到 `maxActiveBallsPerSide` 时暂停发球，待有球进槽回收后自动恢复。

### 5.3 下半屏横版战斗引擎（`BattleSystem`）

核心战斗拆为**纯 C# 逻辑层（`BattleSimulation`）**与**Unity 场景桥接层（`BattleScenePresenter`）**，保证战斗结算零 MonoBehaviour 耦合、可直接运行高速 EditMode 单元测试。

1. **空间与队列模型**：
   - 逻辑轴 `X ∈ [0, laneLength]`：左基地位于 `X = 0`，右基地位于 `X = laneLength`。左方单位前进方向 `+1`，右方 `-1`。
   - 每个刷出的单位分配一个持久化 ID 和随机视觉纵深 `visualYOffset ∈ [-0.6, +0.6]`，仅用于渲染排布与 `SortingOrder`，不影响逻辑距离判定。
   - 单位上限保护：若单边存活单位数已达 `maxUnitsPerSide`（`120`），新增刷兵请求进入等待队列并在有单位阵亡后补刷，避免极端对局掉帧。
2. **单位状态机（每 `FixedTick(dt)` 更新）**：
   - `Move`：扫描敌方存活单位与敌方基地；若最近敌方目标满足 `|target.x - self.x| <= attackRange`，切入 `Windup`；否则按 `moveSpeed * factionMoveMultiplier * dt` 向敌方推进并钳制在 `[0, laneLength]`。
   - `Windup`：累加前摇计时，到达 `windupSeconds`（默认 `attackInterval * attackWindupRatio`；接入 Spine 时可在初始化读取动画事件帧偏移并覆盖该值，逻辑层仍保持纯 C# 确定性）时执行攻击结算，随后切入 `Cooldown`。
   - `Cooldown`：等待剩余攻击间隔结束后重新评估目标（仍在射程内继续 `Windup`，目标阵亡或超出射程切回 `Move`）。
   - `Dead`：标记死亡并通知表现层播放死亡动画，延迟短暂清理时长后移除表现对象。
3. **伤害、护盾、弹道与击退结算**：
   - **索敌**：筛选前方射程内所有存活敌方单位，按距离升序取前 `maxTargets` 个；若射程内无敌方单位但敌方基地在射程内，则以敌方基地作为目标。
   - **远程弹道**：若 `archetype == Ranged && projectileSpeed > 0`，生成 `ProjectileState` 沿横轴飞向目标坐标，到达后结算伤害（若原目标已死则就近尝试命中落点 `±0.5` 内敌方单位或消散）。
   - **伤害计算**：`finalDamage = unit.attackDamage * factionAttackMultiplier`。命中 `IDamageable` 时优先扣除 `currentShield`，溢出部分扣除 `currentHp`。
   - **击退结算**：`push = attacker.knockbackForce * (1 - target.knockbackResist)`，沿攻击方向移动目标 `x` 并钳制在 `[0, laneLength]`（基地免疫击退）。
   - **胜负判定**：任意一方 `BaseTowerState.currentHp <= 0` 时立即触发 `MatchEndedEvent(winner)` 并切入 `Ended`。
4. **阵营技能控制器（`FactionSkillController`）**：
   - 收到 `SkillBallScoredEvent(side)`：`stackPercent += skill.stackPercentPerBall`，`currentCharge += 1`。
   - 当 `currentCharge >= skill.ballsRequired`（默认 `10`）：`currentCharge = 0`，激活阵营技能效果（MVP `StatBuffFactionSkillSO` 按当前 `stackPercent` 计算本次全队攻击倍率与持续时长；若技能已在生效期内则刷新并延长至新计算时长），广播 `FactionSkillStateChangedEvent`。

### 5.4 视觉适配层与 Spine 3.8 素材管线（`Visual`）

1. **`IUnitVisual` 接口**：
   - 方法：`Initialize(UnitDefinitionSO def, FactionSide side)`、`SetFacing(int direction)`、`PlayMove()`、`PlayIdle()`、`PlayAttack(float duration)`、`PlayDie()`、`SetBuffHighlight(bool active)`、`SetWorldPosition(float x, float yOffset)`、`TryGetImpactTimeOffset(out float seconds)`（查询动画命中时刻供逻辑层初始化对齐）。
2. **`PlaceholderUnitVisual`（默认内置）**：
   - 根据 `UnitArchetype` 渲染不同比例与几何形状（近战方块、远程三角/长条、盾卫带蓝盾边框、Boss 大体型带冠标），攻击时播放前倾脉冲动画，Buff 激活时高亮外发光轮廓，`TryGetImpactTimeOffset` 返回 `false`（走配置的 `attackWindupRatio`）。
3. **`Spine38UnitVisual`（接入方舟敌怪素材）**：
   - 位于独立程序集 `ArknightsPlinko.Visual.Spine38`，封装 `SkeletonAnimation` 组件。
   - 通过 `SpineAnimationMapSO` 把逻辑态映射到方舟实际动画名（例如 `moveAnim = "Move"`、`attackAnim = "Attack"`、`idleAnim = "Idle"`、`dieAnim = "Die"`、`impactEventName = "OnAttack"`）。
   - **命中时机双策略**：初始化时从目标攻击动画的 Spine `EventTimeline` 读取 `impactEventName` 对应的归一化时间偏移，通过 `TryGetImpactTimeOffset` 提供给战斗逻辑层实现帧级对齐；若该敌怪 Spine 未内嵌事件帧，自动回退到 `attackWindupRatio`，保持逻辑与表现单向解耦。
   - **缺动画安全降级**：查找动作前先调用 `skeletonData.FindAnimation(name)`；若缺失则记录单次 `Debug.LogWarning` 并降级为 `Idle` 或直接完成，绝不抛空引用异常中断对局。
4. **方舟素材导入规范与 Editor 工具**：
   - 解包流程：使用 `Ark-Unpacker` 从本地客户端提取目标敌怪的 `.skel` + `.atlas` + `.png`，放入 `Assets/_Project/Art/SpineEnemies/<enemy_id>/`。
   - `Editor` 菜单工具 `Tools/Arknights Plinko/Normalize Spine 3.8 Assets`：一键扫描 `SpineEnemies/` 目录，自动将 `.atlas` 重命名为 `.atlas.txt`、检查贴图关闭 MipMap 并匹配 Gamma/PMA 设定、校验生成的材质使用 `Spine/Skeleton` 着色器。

### 5.5 观赏镜头、小地图、HUD 与调试栏（`UI`）
- **自动前线镜头（`FrontlineCameraController`）**：
  - 自动模式：取左方最靠右单位 `maxLeftX`（无单位取 `0`）与右方最靠左单位 `minRightX`（无单位取 `laneLength`）的中点 `(maxLeftX + minRightX) * 0.5f`，使用 `Mathf.SmoothDamp` 平滑跟随并钳制在镜头可视半宽边界内。
  - 手动接管：鼠标中/右键拖动或 `A / D` 键自动切为自由视角；按 `Space` 或点「锁定前线」恢复自动追踪。
- **实时小地图（`TacticalMapUI`）**：
  - 将所有存活单位按 `x / laneLength` 映射为对应阵营颜色的小竖条/点，并在上方叠一层半透明矩形框实时表示 `BattleCamera` 当前视口覆盖范围。
- **HUD 布局**：
  - 顶中：双方阵营名称、主题色、`VS` 标志 + 下方小地图。
  - 中段状态条：左/右基地大号血量数字、`0/10` 分段技能充能槽与 `+XXX%` 叠层百分比。
  - 战场层：单位头顶轻量血条/护盾条 + 对象池复用的跳动伤害飘字。
- **录屏友好控制栏（按 `H` 键一键显隐）**：
  - 左右阵营选择下拉框、开始/重开、暂停、`1x / 2x / 4x` 倍速切换、**测试刷兵按钮**（一键分别刷出左/右方 Tier 1~4 单位，便于脱离弹珠盘单独测试新敌怪动画与数值）。

---

## 6. 错误处理与容错矩阵

| 异常场景 | 处理策略 |
| :--- | :--- |
| `MatchSetupSO` 缺阵营、兵种数组不足 4 个或关键数值 `<= 0` | `MatchValidator` 在启动前一次性校验并输出清晰中文错误日志，阻止对局进入 `Running` 状态，避免运行期 NRE |
| 弹珠卡在菱形钉顶角不动 | `PlinkoBallAgent` 连续 `0.8s` 低速自动注入随机横向脉冲 |
| 弹珠异常飞出或超时未进槽 | 超过 `12s` 或越过安全包围盒，自动回收并退回补给队列 |
| 后期 `SPLIT` 爆发导致球数暴涨 | 超过 `maxActiveBallsPerSide` 暂停发射，超过 `maxQueuedBallsPerSide` 截断队列上限，确保稳定帧率 |
| 后期大军同屏过多 | 超过 `maxUnitsPerSide` 暂存刷兵队列，阵亡空位后自动补刷 |
| 方舟 Spine 缺少某个动作名或未配事件帧 | 缺动作记 Warning 并安全降级；无事件帧自动回退到 `attackWindupRatio` 计时 |
| 尚未导入 `spine-unity 3.8` 插件 | `Visual.Spine38` 程序集自动禁用，全部单位无缝走 `PlaceholderUnitVisual` 正常运行 |

---

## 7. 测试与验收策略

### 7.1 EditMode 单元测试（纯 C#，毫秒级执行）
1. **配置校验测试**：非法 `MatchSetupSO`（缺槽位、负血量、零攻速）能被 `MatchValidator` 准确拦截并返回错误原因。
2. **护盾与血量结算测试**：`ShieldTank` 受击先扣护盾、溢出再扣血，护盾归零后全额扣血。
3. **射程、多目标与击退测试**：单位进入射程停步、`maxTargets = 3` 仅命中最近 3 名敌人、击退按 `1 - knockbackResist` 折算且严格钳制在 `[0, laneLength]`。
4. **远程弹道测试**：`Ranged` 单位生成弹道并在飞行到达后正确扣血，不瞬间穿透。
5. **阵营技能与叠层测试**：连续收到 10 次 `SkillBallScoredEvent` 后准确叠加 `10 * stackPercentPerBall`、充能归零并触发全队攻击/移速倍率提升，持续时间结束后正确恢复。
6. **基地胜负测试**：基地血量降为 `<= 0` 立即发布 `MatchEndedEvent` 且后续 Tick 不再扣血或刷兵。

### 7.2 PlayMode 集成测试（Unity 2D 物理 + 场景联动）
1. **弹珠分流测试**：小球落入 `SKILL / SPLIT / UNIT` 槽分别正确触发技能事件、回填上层球与送入下层发射队列。
2. **下层充能与渐进解锁测试**：锁定期间槽口挡板阻止充能计数；到达解锁时间后撤除挡板并正常累积至 `plinkoBallCost` 触发 `UnitSpawnRequestedEvent`。
3. **防卡死与对象池测试**：人为把小球静止放在钉尖，`1s` 内自动脱困；连续回收 50 颗球无新增对象分配。
4. **全自动端到端闭环测试**：在 `4x` 倍速下用内置 2 套占位阵营跑满对局，验证无异常日志且能正常分出胜负并支持一键重开清理干净。

### 7.3 人工验收清单
- 未导入 Spine 插件时打开 `ArenaMain.unity` 点击 Play，占位版双层弹珠盘 + 横版推塔自动运行流畅，按 `H` 可隐藏调试栏用于录屏。
- 导入 `spine-unity 3.8` 与任意 1~2 个解包方舟敌怪素材后，运行一键规范化菜单并绑定到 `UnitDefinitionSO`，战场即可直接渲染真实方舟骨骼动画并正常触发攻击与死亡。

---

## 8. Phase 2 扩展预留说明

MVP 骨架稳定后，添加视频同款特色阵营无需修改核心引擎，仅需新增配置资产与小型组件：
- **游击纵队**：新增 `ShieldAuraTraitSO`（游击队盾卫范围分伤与战术命令期回盾）、`SpearThrowTraitSO`（爱国者定时高优先级投矛 AOE）、`MoveSpeedAuraTraitSO`（爱国者前后移速光环）。
- **战术佣兵**：新增 `SummonDroneTraitSO`（弩手首次接敌召 `<破片>`、防御者半血召 `<铁砧>`）及派生 `DroneRefreshFactionSkillSO`（满 10 球触发时刷新己方单位无人机召唤次数并按叠层强化无人机属性）。
