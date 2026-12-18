# Arknights-Faction-Simulating-Battle

基于 **Unity 2020.3 LTS（Built-in 2D）+ 官方 `spine-unity 3.8`** 构建的《明日方舟》风格**全自动小球阵营模拟战 / 斗蛐蛐模拟器**（MVP 通用骨架 v1）。

> **版权声明**：本项目仅用于非商用同人学习、技术研究与娱乐创作。仓库中**不包含**任何《明日方舟》官方美术、Spine 模型或音效素材，相关版权归鹰角网络及相关权利人所有。

---

## 核心玩法与架构

采用**双正交相机分屏 + 物理层完全隔离 + 严格无环 `.asmdef` 模块架构**：

* **上半屏（`PlinkoCamera`，Layers 8–11）**：左右镜像双层弹珠物理盘
  * 上层 `DeliveryBoard`：定时补球 + 摆动发射器 → `SKILL`（阵营技能充能与永久叠层）/ `SPLIT`（弹珠倍增回流）/ `UNIT`（输送至下层出兵仓）
  * 下层 `CargoUnitsBoard`：内侧炮口 → Tier 1–4 兵种充能槽 + 渐进解锁连续斜挡板 + 零 GC 对象池 + 卡死看门狗
* **下半屏（`BattleCamera`，Layers 12–14）**：纯 C# 1D 逻辑轴横版推塔战斗引擎
  * 支持 `Melee / Ranged / ShieldTank / Boss` 四类通用原型、护盾优先承伤、击退与边界钳制、远程弹道、阵营 `0/10` 技能爆发与永久百分比叠层、基地胜负判定
  * 视觉层通过 `IUnitVisual` 解耦：未导入 Spine 插件前默认使用 `PlaceholderUnitVisual` 直接运行；导入 `spine-unity 3.8` 后自动激活 `Spine38UnitVisual`
* **观赏 HUD 与调试栏（`HudCanvas`）**：自动前线追踪镜头（右键/中键/`A`/`D` 自由拖镜，`Space` 回锁前线）、实时小地图与视口框、血条/伤害飘字、按 **`H`** 键一键显隐的录屏调试栏（阵营切换、暂停、`1x/2x/4x` 倍速、重开、手动刷兵）。

---

## 快速开始

详细安装与素材导入步骤见 [docs/setup-unity-2020.3-spine38.md](docs/setup-unity-2020.3-spine38.md)：

1. 安装 **Unity 2020.3.48f1 LTS（2D Built-in 模板）** 并用 Unity Hub 打开本仓库目录。
2. 在 Unity 菜单栏依次执行：
   * `Tools > Arknights Plinko > 1. Apply Project Layers & Physics`
   * `Tools > Arknights Plinko > 2. Generate Sample Assets & ArenaMain Scene`
3. 打开生成的 `Assets/_Project/Scenes/ArenaMain.unity`，直接按 **Play** 即可运行占位版模拟战。
4. 接入真实明日方舟敌怪 Spine 3.8 素材时，导入官方 `spine-unity 3.8` `.unitypackage`，将解包目录放入 `Assets/_Project/Art/SpineEnemies/<enemy_id>/` 后点击 `Tools > Arknights Plinko > 3. Normalize Spine 3.8 Assets`。

---

## 文档导航

* 环境与 Spine 3.8 配置手册：[docs/setup-unity-2020.3-spine38.md](docs/setup-unity-2020.3-spine38.md)
* 系统设计规格文档：[docs/superpowers/specs/2026-12-19-arknights-plinko-battler-design.md](docs/superpowers/specs/2026-12-19-arknights-plinko-battler-design.md)
* 分步实现计划：[docs/superpowers/plans/2026-12-19-arknights-plinko-battler.md](docs/superpowers/plans/2026-12-19-arknights-plinko-battler.md)
