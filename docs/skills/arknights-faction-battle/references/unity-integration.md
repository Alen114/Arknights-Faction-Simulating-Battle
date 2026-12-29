# 在既有工程接入

## 选择最小改动

| 变更 | 先查 | 连带核对 |
|---|---|---|
| 满足已有能力的数值/换兵 | `ScriptableObjects/Resources/Episodes/EPxx` 的 MatchSetup 和左右目录 | 所有引用方、编辑器生成值、运行时覆盖、召唤物 |
| 新 Boss 或多阶段 | `Data/Enums.cs`、`UnitDefinitionSO`、`Battle/UnitAbilities.cs`、`BattleUnitState.cs` | `FactionMechanics.cs` 选敌、计时和状态，`BattleSimulation.cs` 实际命中、弹道、清场与终局 |
| 新阵营技能 | `FactionSkillSO`、`FactionSkillController`、`FactionMechanics` | 计球、作用域、持续、阵营技能 HUD、双方同时激活和重开 |
| 新表现 | `Core/MatchEvents.cs`、`Battle/CombatActionEvent` 的定义在 `FactionMechanics.cs` | `Visual`、`Visual.Spine38`、`UI/BattleAudio.cs` 和展示面板 |
| 换阵营名称颜色 | `FactionDefinitionSO` 和 `MatchHudController.Layout.cs` | `Accent`、名称特殊分支、飘字、数字、头像、战术地图和左右互换 |

## 地面生成与原生动作

新期强制遵循[地面站位](vfx-workflow.md#地面站位)。普通出兵查 `BattleSimulation.cs`，额外生成查 `TerraCombat.cs` 中的 `BattleSimulation.AddAt` 及其余 `new BattleUnitState` 调用点。核对地面单位 `VisualYOffset` 为零、生成事件与 `BattleScenePresenter` 的地面基准一致。保持随机数消耗顺序，避免改变后续弹道。保留原生动作。固定横向显示偏移只用于绘制。血条和飘字允许重叠。

当前 `BattleSimulation.SingleLine` 按期号判断，另存新期不能直接假定生效。验收时区分新期强制规则与历史期实际行为。只维护 Skill 时不改工程。

## 模型轮廓与弹道接入

以下以 EP03 的实现说明怎样接入新期。先核对目标期的代码路径，不能仅复制资产或开启近战群攻就假定所有判定已经启用。

1. **采样范围。** 遍历本期双方可受击单位、召唤物、释放子代与特殊形态。按[Spine 工作流](spine-workflow.md#动作逐条验)核实映射、朝向、原点和事件。用战场模型的可见网格与贴图 Alpha 生成移动、待机、攻击轮廓，保留透明间隙。导出在编辑器中完成，战斗逻辑不读取实时渲染、相机或 Spine 对象。
2. **采样与保存。** `Visual.Spine38/ContactBaker.cs` 当前的菜单「Tools → Arknights → EP03 → 重新采样模型碰撞和近战距离」固定读取第三期阵容，写回其单位和同名 `.bytes`。新期应先适配目标 MatchSetup 和召唤关系，确认写入路径属于新期再运行。EP03 按 30 帧/秒采样，使用 `Data/ModelContact.cs` 的网格和帧头。绑定 `UnitDefinitionSO.contactMask`，检查有效帧、极端姿势越界、左右镜像及 GUID。换模型、动作、事件或原点后重采，单纯调整等比缩放可复用原轮廓。
3. **近战距离。** EP03 在 `OnAttack` 对应帧和前后各一帧量取可见前缘，采样已计入战场统一缩放。检查测量点确实对应攻击部位。多事件、特殊形态或缺事件要分段核实，不能用最后一个事件代表所有击次。当前通用入口 `UnitDefinitionSO.AttackReach` 取 `visualScale × meleeReachPerScale`，系数未设置则沿用 `attackRange`。核对 `BattleUnitState.Reach` 和特殊技能的独立覆盖，起手、命中、攻塔和调参页都要一致。
4. **远程弧线。** 查 `SpawnUnitProjectile → ResolveProjectileArcHeight → ProjectileState.Advance`。对普通高抛弹，峰高取水平距离乘 `projectileArcFactor`，再限制在 `projectileArcMin` 与 `projectileArcMax` 之间。进度为 t 时，在起止点直线高度上加 `4 × 峰高 × t × (1 − t)`。同时设置 `projectileSpeed` 与 `projectileSplashRadius`。当前显式使用系数的能力是心涛和集养者，其他能力可能走固定弧高、弹种回退或追踪分支。新增远程必须核查实际走到的分支。
5. **碰撞结算。** `TickProjectiles → FirstContact → ModelContact.Intersect → StopAt` 逐步扫过上一位置到当前位置之间的弧段，算入目标移动与朝向，按最早交点裁停。检查大步长和短程高弧时的分段精度。`InSplash → IntersectsDisk` 取碰撞时刻的模型轮廓与溅射圆相交者。先移除弹体再结算，避免塔清场、死亡召唤或残留弹体重复出伤。命中位置、角度、拖尾、爆炸与 `ProjectileDetonatedEvent` 一致。
6. **新期生效条件。** 当前 `FirstContact`、移动前坐标和模型溅射受 `HasEpisodeThreeFactions` 控制。该条件检查阵营技能类型，不能当作通用开关。两边换成新阵营后，按新期需要单独接入轮廓与扫掠逻辑，避免一并开启第三期专属技能。缺轮廓的单位会跳过途中截击，溅射退回距离判定。逐项查 [远程必测](balance-and-testing.md#远程必测) 并保留历史期次行为。

## 逐击核对近战

- 新期在本期 MatchSetup 显式开启 `meleeHitsAllInReach`，按[近战判定](enemy-design.md#近战判定)设计所有近战。新技能不能另写“先选一人、再找旁人”的伤害分支。攻击模式与起手看 `FactionMechanics.cs`，近战不锁定单位 ID。追击也要在每次命中时重新取样。
- 沿 `BattleSimulation.cs` 的 `CollectTargetsForImpact → CollectMeleeSweep → InMeleeReach` 查实际范围。另查绕开普通命中路径的 `BloodDebt.cs` 中 `StrikeWolf`、`TerraCombat.cs` 的近战技能。检查没有二次截断、首人加成、溅射衰减或重复命中，攻塔和远程另验。`maxTargets = 1` 不能单独证明近战只打一人。
- 阵营联动再沿 `BurningReeds.cs`、`BloodDebt.cs` 和 `TerraCombat.cs` 核对。技能参数可能挂在派生的阵营技能资产，查实际取值和缺省回退，勿把录制期的规则推广到所有期。

## 实施顺序

1. 读取场景引用，明确哪个资产或代码分支决定结果。查所有写入点及硬编码 ID；单期变动先看 [多期管理](episode-management.md)。为新增文件保持新 GUID，为原有文件保留 GUID，禁止复制 .meta 制造冲突。
2. 优先用现有字段和能力。新枚举保持已序列化整数稳定，追加而不插队。出兵单位、召唤物、投射物分开处理。不要假定 `traits` 字段已有对应运行逻辑。状态以单位/对局为单位存储，不把对局计时写进共享 ScriptableObject。
3. `Battle` 不反向引用 Visual、UI、Plinko；只在 Spine38 相关程序集直接引用 Spine。保持 asmdef 无环、Physics2D 层隔离、中文字体回退和 0.02 秒模拟。用事件传递攻击者、目标、落点、阶段等，表现不重复算伤害。检查新开局的订阅与资源释放。
4. 修改单期时沿该期 MatchSetup 的实际引用走。Boss 主动技能和阶段值查本期 Unit → skullSettings / bloodKnightSettings，赞助和隐匿查本期 factionSkill。避免同步修改模板或共享 C# 默认值。
5. 新模型用 Episodes → 只补齐新敌怪映射和兵种，接入方式见 [多期管理](episode-management.md)。仅维护生成模板时检查 SpineFactionAutoBuilder、MvpSampleAssetsGenerator。菜单 4 仍会重写旧模板和重建场景，存在 EP01 时优先恢复 EP01 启动。
6. 检查 `MatchValidator.Validate`、左右各四槽、T4 展示、召唤依赖、中文、缺材质、T3/T4 血条与旧阵容。执行 [验收](balance-and-testing.md)。只报告确实跑过的检查。保留本地素材忽略规则，不能用强制提交解决缺资源。
