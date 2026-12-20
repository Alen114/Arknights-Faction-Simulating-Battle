# Arknights-Faction-Simulating-Battle（明日方舟小球阵营模拟战）

基于 **Unity 2020.3.48f1 LTS（Built-in 2D Render Pipeline）+ 官方 `spine-unity 3.8`** 构建的《明日方舟》风格**全自动双层弹珠出兵 × 横版推塔阵营模拟战**。

> **版权声明**：本项目仅用于非商用同人学习、技术研究与娱乐创作。仓库中**不包含**任何《明日方舟》官方美术、Spine 骨骼模型、解包贴图或音效素材（已通过 `.gitignore` 严格隔离在本地目录），相关素材版权归鹰角网络及相关权利人所有。

---

## 一、当前版本核心特性

### 1. 38% / 62% 上下分屏布局与观战体验
- **上半屏（38%，`PlinkoCamera`，Layers 8–11）**：左右镜像双层弹珠物理盘 + 中央阵营 `VS` 旗舰立绘面板（右侧自动镜像对视）+ 实时全景战术小地图。
- **下半屏（62%，`BattleCamera`，Layers 12–14）**：加宽加高横版罗德岛战术走廊战场，角色模型按 `1.20x` 比例强化视觉可读性，支持自动前线镜头追踪与自由拖镜。

### 2. 上层时间制弹珠盘与分裂双球回运
- **上层三栏比例**：**技能 `SKILL`（5/15）｜分裂 `SPLIT`（3/15）｜兵种 `UNIT`（7/15）**，技能占比稳定、分裂更克制、出兵更流畅。
- **纯时间分段发射频率（不受 `SUPPLY` 限制）**：
  - `0 ~ 60s`：**5 秒/颗**
  - `60 ~ 120s`：**4 秒/颗**
  - `120 ~ 180s`：**3 秒/颗**
  - `180 ~ 240s`：**2 秒/颗**
  - `240s` 及以后：**1 秒/颗**
  - 顶部角标实时显示当前档位（`FIRE 5s` → `FIRE 1s`）。
- **分裂双球底轨回运连发**：小球落入 `SPLIT` 后变为 2 颗回运球（原色球 + 金色分裂球），沿底轨与外墙慢速平滑运回上层大炮（约 `0.88s`），抵达炮膛后**立刻连续发射 2 颗球**（间隔 `0.14s`），不打断基础定时发射节奏。
- **弧形传送带旋转钉阵**：上下层均采用凸抛物线轨道匀速循环旋转的运动学金属钉（`PlinkoConveyorPegTrack`），钉距预留充足防卡球净空。

### 3. 下层选兵槽与 180 秒匀速推进封锁墙
- **渐进解锁封锁墙（`PlinkoSlidingLockWall`）**：开局仅开放最内侧 T1，外侧 T2/T3/T4 由竖直弹性反弹墙 + 半透明磨砂幕帘 + `LOCKED XX%` 遮挡；弹珠撞墙自然弹回开放区。
- **匀速推进节奏**：墙体全程匀速滑动 **180 秒**：
  - **60s**：完全解锁 **T2**（需求 `2` 球）
  - **120s**：完全解锁 **T3**（需求 `6` 球）
  - **180s**：完全解锁 **T4 Boss**（需求 `14` 球，封锁墙与遮罩完全退场）
- **实时 Spine 待机展台**：接入 Spine 3.8 后，下层 4 个选兵槽位直接渲染对应兵种的透明动态 Spine 待机立绘。

### 4. 横版推塔战斗、抛物线非锁头弹幕与打击感反馈
- **远程抛物线非锁头弹幕**：
  - 所有远程单位发射真实二次抛物线弹道，弹头朝向每帧对齐切线（仰角起飞 → 过顶平飞 → 下坠扎入），发射时瞄准目标当时位置且**不锁头**，敌方走位时可真实躲避。
  - 按兵种武器自动匹配实体弹丸与拖尾：**弩手 → 弩箭**、**弓箭/狙击手 → 羽箭**、**炮手 → 迫击炮弹（高抛 + `±1.45u` 范围爆炸溅射）**、**术师/法系 → 法球与能量拖尾**；箭矢/弩箭为单点 `±0.68u` 窄判定，落空时会短暂扎地并冒出尘环反馈。
- **近战稳定命中与无击退规则**：
  - 近战单位采用起手锁敌 + 劈砍跟进判定，彻底消除“播放攻击动画却 0 伤害”问题；若目标在前摇期间被友军击杀则自动跳过冷却继续前进。
  - 已关闭受击位移击退，保留原地短促受击闪光/微震动。
- **全角色多层打击特效与三段式死亡消散**：
  - 区分近战斜切刀光、Boss 重击冲击波、箭矢星芒、炮弹卡通烟团与金橙火花、护盾青蓝波纹环。
  - 仅 **T4 Boss** 显示头顶血条、延迟扣血拖尾、护盾条与 Boss 菱标，T1–T3 保持无血条简洁观感。
  - 支持明日方舟风格三段死亡演进：**Spine 倒地动画 → 尸体暗淡变黑 → 噪声溶解 + 碎片飘散**（`SpineArknightsDeath.shader`）。
- **左蓝 / 右红 L-44「留声机」防御塔与 500 血清屏保护**：
  - 直线精准锁敌（不走抛物线），高攻速（`1.15s/发`）、单发 `88` 伤害、优先锁定射程内最大生命值最高敌军并同步治疗附近低血友军。
  - 任意一方基地首次跌至 **`500 HP`** 时触发唯一一次无文字横幅的物理同步光环冲击波（`26 u/s` 扩散，触碰敌军依次触发死亡消散，保留己方单位）。

---

## 二、完整启动教程

### 第一步：准备开发环境

1. 安装 **Unity Hub** 与精确版本 **Unity `2020.3.48f1 LTS`**（工作负载勾选 Windows Build Support，使用 Built-in 2D 管线）。
2. 克隆本仓库到本地：
   ```bash
   git clone https://github.com/Alen114/Arknights-Faction-Simulating-Battle.git
   ```
3. 打开 **Unity Hub → Open → Add project from disk**，选择仓库根目录，使用 **Unity 2020.3.48f1** 打开项目。

> **注意（关于 `SPINE_38_ENABLED` 宏）**：
> 仓库默认在 `ProjectSettings/ProjectSettings.asset` 中开启了 `SPINE_38_ENABLED` 宏以适配已导入 `spine-unity 3.8` 的完整环境。
> - 如果你打算直接运行**占位方块版（不导入 Spine 插件）**，请按下方 **路线 A** 先移除该编译宏；
> - 如果你要运行**完整 Spine 3.8 版**，请按 **路线 B** 先导入官方 `spine-unity 3.8` 包，无需改宏。

---

### 第二步（路线 A）：零素材快速启动（占位方块模式）

适合快速体验玩法框架、跑单元测试或尚未准备明日方舟素材时：

1. 在 Unity 中打开 `Edit -> Project Settings -> Player -> Other Settings -> Scripting Define Symbols`，清空 `SPINE_38_ENABLED` 并点击 **Apply**，等待编译完成。
2. 依次点击 Unity 顶部菜单：
   - `Tools -> Arknights Plinko -> 1. Apply Project Layers & Physics`（自动配置 Layer 8–14、Physics2D 隔离矩阵、Gamma 色彩空间与 `FixedTimestep = 0.02s`）
   - `Tools -> Arknights Plinko -> 2. Generate Sample Assets & ArenaMain Scene`（自动生成占位阵营资产并构建 `ArenaMain.unity`）
3. 打开场景 `Assets/_Project/Scenes/ArenaMain.unity`，将 **Game** 窗口分辨率设为 **`1920x1080`（16:9）**。
4. 点击 **Play** 即可运行占位版模拟战！

---

### 第二步（路线 B）：完整明日方舟 Spine 3.8 + 原生贴图启动（推荐）

#### 1. 导入官方 `spine-unity 3.8` 插件
1. 前往 Esoteric Software 官方下载页获取 **`spine-unity 3.8`** 的 `.unitypackage`（例如 `spine-unity-3.8-2021-11-10.unitypackage`）。
2. 确保 Unity 处于 **非运行状态（退出 Play Mode）**。
3. 菜单 `Assets -> Import Package -> Custom Package...`，选中下载的 `.unitypackage`，导入 `Spine` 运行时与编辑器目录（`Spine Examples` 可不勾，已在 `.gitignore` 中排除）。
4. 检查 `Edit -> Project Settings -> Player -> Other Settings -> Scripting Define Symbols` 包含 **`SPINE_38_ENABLED`**。等待 Console 无红色编译错误。

#### 2. 放入敌怪 Spine 3.8 素材（本地目录，不入 Git）
将解包好的明日方舟敌怪文件夹放入 `Assets/_Project/Art/SpineEnemies/<enemy_id>/`（例如整合运动本队与卡西米尔骑士团默认首发 8 个敌怪）：
- 整合运动本队：`enemy_1002_nsabr`（T1 士兵）、`enemy_1003_ncbow`（T2 弩手）、`enemy_1006_shield`（T3 重装防御者）、`enemy_1503_talula`（T4 塔露拉）
- 卡西米尔骑士团：`enemy_1099_nbkght`（T1 无名独立骑士）、`enemy_1179_aruarw`（T2 无胄盟弩手）、`enemy_1102_sdkght`（T3 持盾独立骑士）、`enemy_1524_bldkgt`（T4 血骑士）

每个敌怪文件夹包含：
- `<name>.skel.bytes`（若为 `.skel`，后续菜单会自动改名为 `.skel.bytes`）
- `<name>.atlas.txt`（若为 `.atlas`，后续菜单会自动改名为 `.atlas.txt`）
- `<name>.png`（图集纹理）
- `icon.png`（可选，用于头像与槽位回退）
- `enemy_meta.json`（可选，包含中文名与官方参考数值）

> 若导入 Spine 文件时弹出 `AtlasAsset` 关联提示，请先执行一次 `Tools -> Arknights Plinko -> 3. Normalize Spine 3.8 Assets`，再对 `Assets/_Project/Art/SpineEnemies` 文件夹右键 **Reimport**，Spine 插件即可自动生成全部 `*_SkeletonData.asset`。

#### 3. （可选）放入原生场景 / 留声机 / 打击特效贴图
如需完整复原罗德岛地板、L-44 蓝红留声机、实体箭矢/炮弹与原版打击特效，可将从个人本地客户端只读提取的贴图放到 `Assets/_Project/Art/ArknightsNative/` 下对应目录（缺失任意贴图时系统均会自动安全回退，不会报错）：
- `Stage/`：`ArknightsStageCorridor_Native.png`、`ArknightsCenterConsole_Native.png`
- `Gramophone/`：`L44_Gramophone_Blue.png`、`L44_Gramophone_Red.png`、`L44_HaloRing_Blue.png`、`L44_HaloRing_Red.png`、`L44_PurgeWave_Blue.png`、`L44_PurgeWave_Red.png`、`FX_AttackTrail_77.png`、`FX_AttackOrb_Star02.png`、`FX_AttackSpark_Star06.png`、`FX_AttackHit_Star19.png`
- `BattleFX/`：`FX_UnitGroundShadow.png`、`FX_DeathDissolveNoise.png`、`FX_DeathShard_Star35.png`、`UI_BossDiamondEmblem.png`、`FX_Projectile_Crossbow.png`、`FX_Projectile_ClassicArrow.png`、`FX_Projectile_Arrow.png`、`FX_Projectile_MortarShell.png`、`FX_Trail_Smooth.png`、`FX_Trail_Mortar.png`、`FX_Trail_Arts.png`、`FX_Hit_MeleeSlash.png`、`FX_Hit_PhysicalBurst.png`、`FX_Hit_ArrowStar.png`、`FX_Hit_ShockRing.png`、`FX_Hit_BlastSpark.png`、`FX_Hit_BlastSmoke.png`

#### 4. 一键自动装配并启动对局
1. 点击顶部菜单 **`Tools -> Arknights Plinko -> 1. Apply Project Layers & Physics`**（首次打开项目执行一次）。
2. 点击顶部菜单 **`Tools -> Arknights Plinko -> 4. Auto-Build Imported Spine Factions`**。
   - 会自动规范后缀、扫描全部 `*_SkeletonData.asset`、匹配动作名与 `OnAttack` 帧事件、生成 `SpineMap_*.asset` / `Unit_*.asset` / 阵营资产，并将全部贴图装配至 `Assets/_Project/Scenes/ArenaMain.unity`。
3. 打开 `Assets/_Project/Scenes/ArenaMain.unity`，将 **Game** 窗口分辨率设为 **`1920x1080`（16:9）**，按 **Play** 即可开打！

---

## 三、运行时操作与快捷键

| 按键 / 操作 | 功能 |
| :--- | :--- |
| **`H`** | 一键隐藏 / 显示底部录屏调试栏（录视频时按 `H` 可全屏纯净观战） |
| **`A` / `D`** 或 **鼠标右键 / 中键拖拽** | 手动左右平移下方战场镜头 |
| **`Space`** | 镜头立即回锁自动前线追踪模式 |
| 底部调试栏 | 切换左右阵营并重开、暂停、`1x / 2x / 4x` 倍速、重开、手动刷出左/右 T1–T4 单位 |

---

## 四、运行自动化测试

在 Unity 菜单打开 **`Window -> General -> Test Runner`**：
- **EditMode 标签页**：点击 **Run All**（共 6 个测试文件、40+ 项单元测试，覆盖程序集层隔离、配置校验、战斗模拟、近战命中、无击退、抛物线躲避/溅射、留声机高速锁敌、500 血清屏波、时间制射速、上层 5/15:3/15:7/15 比例、60/120/180s 封锁墙、仅 T4 血条与死亡消散）。
- **PlayMode 标签页**：点击 **Run All**（覆盖弹珠物理闭环、分裂回运连发、防卡球看门狗与完整对局端到端仿真）。

---

## 五、项目结构概览

```text
Assets/_Project/
├── Art/
│   ├── PlinkoUI/                  # 弹珠盘高清面板、金属钉、炮台与 VS 徽章贴图
│   ├── Environment/               # 默认回退战场环境贴图
│   ├── SpineEnemies/              # 本地敌怪 Spine 3.8 素材（.gitignore 忽略）
│   └── ArknightsNative/           # 本地原生场景/留声机/战斗特效贴图（.gitignore 忽略）
├── Scenes/
│   └── ArenaMain.unity            # 主对局场景
├── ScriptableObjects/
│   ├── Units/                     # Unit_*.asset（各兵种数值、弹丸类型与解锁时间）
│   ├── Factions/                  # 阵营配置（4 阶编队 + 主题色 + 阵营技能）
│   ├── Skills/                    # 阵营 0/10 技能配置
│   ├── SpineMaps/                 # Spine 动作名与 OnAttack 事件映射表
│   ├── Plinko/                    # 弹珠盘物理配置
│   └── Matches/                   # 默认对局配置 MatchSetup_Default.asset
├── Shaders/
│   └── SpineArknightsDeath.shader # Spine PMA 安全物体空间噪声溶解死亡着色器
├── Scripts/                       # 严格无环 11 程序集（.asmdef）架构
│   ├── Data/                      # ScriptableObject 定义与枚举
│   ├── Core/                      # 事件总线、确定性 RNG、校验器、时间倍率、立绘注册表
│   ├── Battle/                    # 纯 C# 1D 战斗引擎、抛物线弹道、防御塔与清屏波
│   ├── Plinko/                    # 弹珠物理盘、传送带钉阵、匀速封锁墙、分裂回运
│   ├── Visual/                    # 战场表现层、留声机塔、实体弹丸/拖尾/打击 VFX、死亡幽灵
│   ├── Visual.Spine38/            # Spine 3.8 运行时适配器（SPINE_38_ENABLED）
│   ├── UI/                        # MatchController、HUD、前线相机、小地图、飘字、中文字体回退
│   ├── Editor/                    # 层/物理初始化、场景生成器、Spine 文件名规范器
│   └── Editor.Spine38/            # Spine 动作自动匹配与阵营自动构建工具
└── Tests/
    ├── EditMode/                  # 6 个 EditMode 单元测试文件
    └── PlayMode/                  # 2 个 PlayMode 集成测试文件
```

---

## 六、更多文档

- **AI Agent / 接手开发者详细交接文档**：[AGENT_HANDOFF.md](AGENT_HANDOFF.md)（包含完整架构 DAG、全部核心常量与参数、完整版本修改历史、踩坑清单与验证流水线）
- **Unity 2020.3 + Spine 3.8 安装备忘**：[docs/setup-unity-2020.3-spine38.md](docs/setup-unity-2020.3-spine38.md)
- **初版架构设计与计划**：[docs/superpowers/specs/2026-12-19-arknights-plinko-battler-design.md](docs/superpowers/specs/2026-12-19-arknights-plinko-battler-design.md)
