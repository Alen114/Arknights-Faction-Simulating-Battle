# Arknights-Faction-Simulating-Battle（明日方舟小球阵营模拟战）

基于 **Unity 2020.3.48f1 LTS（Built-in 2D Render Pipeline）+ 官方 `spine-unity 3.8`** 构建的《明日方舟》风格**全自动双层弹珠出兵 × 横版推塔阵营模拟战**。

> **版权声明**：本项目仅用于非商用同人学习、技术研究与娱乐创作。仓库中**不包含**任何《明日方舟》官方美术、Spine 骨骼模型、解包贴图或音效素材（已通过 `.gitignore` 严格隔离在本地目录），相关素材版权归鹰角网络及相关权利人所有。

---

## 选择对局

打开 `Assets/_Project/Scenes/ArenaMain.unity` 并点击 Play，默认进入第一期。按 **H** 打开操作面板，选择期号后点击 **加载对局**，再按 **H** 收起面板。加载会从头开局。

| 期次 | 对阵 | 主要机制 |
| --- | --- | --- |
| [EP01](Assets/_Project/ScriptableObjects/Resources/Episodes/EP01) | 整合运动 VS 卡西米尔骑士团 | 碎骨用榴弹施加碎甲，整合运动可全体隐匿。骑士击落赞助无人机提升攻速，血骑士倒地后能复活一次。 |
| [EP02](docs/EP02-Dublinn-Siracusa.md) | 深池逐火部队 VS 叙拉古家族 | 深池以地火和余烬维持前线。叙拉古靠恐惧与灭迹人清算突破，地火能破除隐匿。两名 Boss 各有一条命。 |
| [EP03](docs/EP03-Invitation-Salvia.md) | 将进酒 VS 生路 | 将进酒倒下后留下遗物，穿过阵线撞塔。生路靠分裂和玛利图斯的进化、连接反推。遗物进塔区时自动打开「塔下实况」。 |

第二期的地面单位共用同一脚点 Y 坐标，保留原生动作。近战每次命中都重新检查前方射程，范围内所有可受击敌军各承受一次全额基础伤害，不选主目标。两边 T2 使用直线弹道。领袖的远程普攻和「主宰」射程均为 7 格，每个爆心对半径 2 格内的敌军各造成 300 点基础伤害。

第三期沿用地面同线和近战群攻。生路四档出兵分别消耗 1、2、6、36 球。每 5 颗技能球触发一次分裂，首次 50%，每次增加 5 个百分点，每满 100% 必定分裂 1 只，余数独立判定。将进酒「化物器伥」每 15 球升一级，前四级依次强化遗物数量，后四级强化耐久。心涛和集养者的高抛弹每秒分别飞行 12 格和 9.5 格，首次接触敌方模型即命中，按实际命中点半径 **0.3 格**全额溅射。近战判定距离随模型出手范围和缩放变化。玛利图斯每次召唤两只掠食者，半血前每 10 秒一次并补足两名进化者，半血起每 5 秒一次。两阶段每 10 秒共享一次持续 5 秒的神经损伤附加效果。普通小兵每击 8 点，进化后 12 点。爆发伤害 400，随后打断三次普攻。战场主镜头跟随前线，塔下小窗单独显示遗物数量和撞塔扣血。

按 **H → 数值调整** 可暂停调参。输入数值或点加减，点「应用到当前局」后关闭面板即可继续。重开保留改值，重新加载期次恢复原配置。点击「预设 1」轮换三个本机预设位，读取后需应用。操作详见[第三期数值与测试记录](docs/EP03-Invitation-Salvia.md)。

分期配置位于 [Resources/Episodes](Assets/_Project/ScriptableObjects/Resources/Episodes)。新期制作沿用地面同线和近战群攻规则。现有工程的 `SingleLine` 依赖期号，`meleeHitsAllInReach` 由对局配置控制，另存后需要分别核对。下文的弹珠节奏、阵容和战斗数值以默认第一期为例。

## 一、当前版本核心特性

### 1. 33.25% / 66.75% 上下分屏布局与观战体验
- **上半屏（33.25%）**　左右弹珠盘由 `PlinkoCamera` 和运行时创建的 `RightPlinkoView` 分别取景。四个弹珠框在原有宽度下统一压低 12.5%，轨道水平段仍位于各框中线。弹珠、方块、炮口与人物保持原形。宽屏下两盘贴近外缘，中央对阵区和全景小地图自动扩展。弹珠盘的世界坐标、碰撞与轨道不随窗口变化。
- **下半屏（66.75%，`BattleCamera`，Layers 12–14）**：浅灰渐变背景与低对比度透视地面，两侧显示基地血量、技能蓄力及激活倒计时。角色模型按 `1.20x` 比例强化视觉可读性，支持自动前线镜头追踪与自由拖镜。空场时居中，单方存活时跟随最前方的作战单位。两军相隔过远时先保留近侧前锋，能同框时再跟随双方前线中点。

### 2. 上层时间制弹珠盘与分裂双球回运
- **上层三栏比例**：**技能 42.08%｜分裂 20%｜出兵 37.92%**（精确比例为 101∶48∶91）。
- **炮口摆动**　上层 17°–49°，下层 15°–45°。计入随机偏角后，发射仰角限制在 15°–50°。
- **纯时间分段发射频率（不受 `SUPPLY` 限制）**：
  - `0 ~ 60s`：**5 秒/颗**
  - `60 ~ 120s`：**4 秒/颗**
  - `120 ~ 180s`：**3 秒/颗**
  - `180 ~ 240s`：**2 秒/颗**
  - `240s` 及以后：**1 秒/颗**
  - 中央计时器下方实时显示当前档位（5 秒 / 球 → 1 秒 / 球）。
- **分裂双球底轨回运连发**：小球落入 `SPLIT` 后变为 2 颗回运球（原色球 + 金色分裂球），沿底轨与外墙慢速平滑运回上层大炮（约 `0.88s`），抵达炮膛后**立刻连续发射 2 颗球**（间隔 `0.14s`），不打断基础定时发射节奏。
- **弧形传送带旋转钉阵**：上下层的金属钉都从各自炮口一侧出发，轨道前 30% 先陡后缓，后 70% 沿各自弹珠框的水平中线延伸。方块显示尺寸放大 20%，碰撞半径保持 0.095。方块沿原轨迹匀速移动、自转，到达物理轨道末端后，画面继续沿水平段延伸至框边淡出。

### 3. 下层选兵槽与 180 秒匀速推进封锁墙
- 下层炮台始终按当前炮口方向发射，带有 ±4° 随机偏角和随机初速。兵种解锁只影响落槽，发射参数与兵种等级无关。
- **渐进解锁封锁墙（`PlinkoSlidingLockWall`）**：开局仅开放最内侧 T1，外侧 T2/T3/T4 由竖直弹性反弹墙 + 半透明磨砂幕帘 + 下一兵种倒计时遮挡；弹珠撞墙自然弹回开放区。
- **匀速推进节奏**：墙体全程匀速滑动 **180 秒**。下列时间表示整槽完全露出，实际可进球的时刻更早。倒计时读取原有封锁墙的有效开口阈值，计数在球能通过时显示。
  - **60s**：完全解锁 **T2**（需求 `4` 球）
  - **120s**：完全解锁 **T3**（需求 `9` 球）
  - **180s**：完全解锁 **T4 Boss**（需求 `18` 球，封锁墙与遮罩完全退场）
- **T1 增援**　每方独立累计落入已开放的 T2、T3、T4 槽的有效球数，每满 12 球额外出一名 T1。该球照常计入原槽，同一球可同时触发两次出兵。直接落入 T1 槽仍为一球一兵，不影响增援进度。T1 卡片底部的阵营色细条显示增援进度，重新开局时清零。
- **实时 Spine 待机展台**：接入 Spine 3.8 后，下层 4 个选兵槽位直接渲染对应兵种的透明动态 Spine 待机立绘。

### 4. 横版推塔战斗、抛物线非锁头弹幕与打击感反馈

两方各保留四个出兵槽，每 10 颗技能球发动一次阵营技能。召唤物单独结算，不占出兵名额。

| 阵营 | 阵营技能 | Boss |
| --- | --- | --- |
| 整合运动 | 全体隐匿持续 8 秒，期间新兵也能隐匿。距敌 2 格内或攻击基地时显形，离开接触后 1 秒重新隐匿。 | 碎骨远程榴弹造成碎甲，5 秒内后续部队伤害 ×1.2，同类标记只刷新。近身重击最多命中 3 人。半血时攻击力 +30%，攻速 +25%。 |
| 卡西米尔 | 竞技场赞助召来随军无人机。接敌后降下悬停，优先由可出手的己方弩手击落，近战也能打。击落后全军攻速 +100%，持续 5 秒，再次触发刷新时长。 | 血骑士生命上限 1800，一阶段攻击 230，横扫前方范围内的敌人。两种形态均可施放「血归」，只锁定 7 格内可见的 T3、T4 敌军，排除召唤物，优先选攻击力最高者。命中后眩晕 5 秒，每秒造成 150 点伤害，共 750 点基础伤害。首次倒地后 5 秒复活，拦截血之刃可把复活血量从 65% 压到 35%。进入二阶段时获得 4 秒无敌，二阶段攻击 280，普攻射程 3 格，每次发射一枚弹体，落点半径 1.6 格内造成全额伤害，并可通过血之刃回血。 |

**本地战斗素材**　斗志昂扬无人机（`1106_byokai`）与凝血之刃（`1186_bldbld`）各使用独立的 Spine 3.8 骨骼。卡西米尔的无人机对应加攻速的版本。碎甲图标使用 `jianfang_02`，全体隐匿使用隐形弩手的 `common_invisible`，赞助使用无人机的 `enemy_byokai_die_start` 和 `enemy_byokai_die_buff`。缺少本地素材时保留简化显示。

血骑士复活完成后才开始计时。无敌期间可被普通攻击锁定，也能照常行动，免疫常规伤害、碎甲和眩晕。敌方防御塔的清屏波仍会直接击杀血骑士。己方基地被摧毁时照常退场。无敌特效使用本地 `common_invincible_01` 预制体和共享资源包的 `frstar2_buff_06_start` 循环动画。

「血归」（代码名 `BloodBind`）的两个形态都无初始冷却。血骑士遇到有效目标即可起手，保留施法前摇，命中后冷却 12 秒。多名血骑士不会同时对同一单位起手。若施法中断，其他血骑士可以重新选择该目标。命中时开始计时，全部血骑士在 10 秒内跳过该单位，普通攻击和其他伤害照常生效。没有可选目标时继续普攻或移动，保留技能。

**伤害飘字与战斗音效**

伤害数字采用攻击阵营的 HUD 强调色。整合运动为橙红，卡西米尔为金色。护盾吸收、持续伤害、基地清场和友方击落赞助无人机遵循同一规则。基地血量使用 Novecento wide Medium 和浅阵营色。伤害和治疗数字使用 Novecento wide Bold，带右下短投影，在血条上方短距离上浮后淡出。重击字号略大，治疗保留薄荷绿加号。同一位置连续受击时，数字左右错开。

`MatchController` 的 `Sfx Volume` 默认值为 0.8。运行时最多使用 7 路战斗声和 1 路界面声。普通音效同时最多 4 路，加速后最多 3 路。相同音效按实际时间合并，Boss 出招时压低普通音效，超过 3 路战斗声时自动降低混音增益。暂停时冻结战斗声，重开时清空播放状态。

| 事件 | 本地音效与匹配依据 |
| --- | --- |
| 碎骨 | `e_skill_skulsrshot` 发射，`e_skill_skulsrexplo` 落地爆炸，`e_skill_skulsrsword` 近战命中 |
| 血骑士 | 一阶段长斧和二阶段血剑分别使用 `bldkgtpol_n`、`bldkgtsword` 两套起手与命中声。按当前形态把 `axeon`、`swordon` 配给「血归」起手，`summon` 配给凝血之刃，`rebirth` 配给复活 |
| 普通兵种 | T1 士兵和无名独立骑士仅命中敌军时播放 `p_imp_swordtie` 和 `p_imp_darkatana_n`。T2 弩箭保留发射声，命中时跳过 `e_imp_arrow_n` 的前 38 毫秒，落空不播。T3 保留原有音效 |
| 其他事件 | 使用原版通用的 Boss 登场、阵亡、法术、治疗、加速、警报、暂停、倍速和胜利音效。赞助的加速提示在无人机被击落时播放 |

第一期沿用录制时的音效匹配。第二期的动作与音效核对方式见[制作记录](docs/EP02-Dublinn-Siracusa.md)。如需恢复本地音效，备好 `LocalAssets/Audio_SFX/audio_index.csv` 和对应 WAV，再从工程根运行 `python -B -X utf8 Tools/prepare_battle_sfx.py`。

在项目根目录运行 `python Tools/prepare_battle_sfx.py` 可从 `LocalAssets/Audio_SFX` 重新导入 `BattleAudio.cs` 引用的 30 条 WAV。目标目录为本机的 `Assets/_Project/Art/ArknightsNative/Resources/BattleSfx`。素材缺失时跳过对应声音，不影响战斗。

眩晕期间，目标头顶播放本地原版 `buff_stun` 的环形网格与旋转星点，眩晕解除或单位阵亡时消失。

六个普通兵种按本地角色和弹道预制体里的引用播放命中效果。两种弩箭从各自的 Spine 枪口骨骼发射，保留抛物线判定。无胄盟弩手使用日间攻击版本。

本地 Boss 特效由 `NativeBossEffects.cs` 按起手、命中、倒地和复活事件播放。碎骨使用原有榴弹弹头、烟迹、爆炸、近战地裂和半血特效。血骑士使用两套普攻、血归、血池、复活、召唤与凝血之刃特效。弹道和伤害仍由战斗模拟计算。缺少整套本地预制体时，`FactionEffects.cs` 使用之前的贴图方案。

本机已生成的资源在 `Assets/_Project/Art/ArknightsNative/BossFX/` 下，首次克隆不含这些文件。恢复已有素材时保留对应的 `.meta` 和 GUID，避免分期配置丢失引用。如需重建，在项目根目录用安装了 UnityPy 的 Python 运行 `python Tools/prepare_boss_fx.py`，再在 Unity 2020.3.48f1 中选择 `Tools → Arknights Plinko → Rebuild local boss effects`。输入来自 `LocalAssets/BattleFX_Blueprints/`、贴图映射指向的本地 PNG 和 `LocalAssets/BattleFX_UnityFS_Standard/`。原始文件与生成资源均只保留在本机。


- **远程抛物线非锁头弹幕**：
  - 所有远程单位发射真实二次抛物线弹道，弹头朝向每帧对齐切线（仰角起飞 → 过顶平飞 → 下坠扎入），发射时瞄准目标当时位置且**不锁头**，敌方走位时可真实躲避。
  - 按兵种武器自动匹配实体弹丸与拖尾：**弩手 → 弩箭**、**弓箭/狙击手 → 羽箭**、**炮手 → 迫击炮弹（高抛 + `±1.45u` 范围爆炸溅射）**、**术师/法系 → 法球与能量拖尾**；箭矢/弩箭为单点 `±0.68u` 窄判定，落空时会短暂扎地并冒出尘环反馈。
- **近战稳定命中与无击退规则**：
  - 近战单位采用起手锁敌 + 劈砍跟进判定，彻底消除“播放攻击动画却 0 伤害”问题；若目标在前摇期间被友军击杀则自动跳过冷却继续前进。
  - 已关闭受击位移击退，保留原地短促受击闪光/微震动。
- **全角色多层打击特效与三段式死亡消散**：
  - 区分近战斜切刀光、Boss 重击冲击波、箭矢星芒、炮弹卡通烟团与金橙火花、护盾青蓝波纹环。
  - T3 使用短条，T4 Boss 使用连续长条，护盾单独显示。两者保留阵营色和延迟扣血拖尾，贴身时血条上下错开。T1 和 T2 不显示血条。
  - 支持明日方舟风格三段死亡演进：**Spine 倒地动画 → 尸体暗淡变黑 → 噪声溶解 + 碎片飘散**（`SpineArknightsDeath.shader`）。
- **左蓝 / 右红 L-44「留声机」防御塔与 500 血清屏保护**：
  - 直线精准锁敌（不走抛物线），每 0.25 秒发射一枚，单发伤害 70，优先锁定射程内最大生命值最高的敌军。治疗单独计时，每 1 秒为附近低血友军恢复 16 点生命。
  - 任意一方基地首次跌至 **`500 HP`** 时触发唯一一次无文字横幅的物理同步光环冲击波（`26 u/s` 扩散，触碰敌军依次触发死亡消散，保留己方单位）。
  - 防御塔摧毁时，败方所有存活单位（含召唤物及复活中的血骑士）立即进入死亡动画，无额外伤害数字。胜方单位保留。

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
- 整合运动本队：`enemy_1002_nsabr`（T1 士兵）、`enemy_1003_ncbow`（T2 弩手）、`enemy_1006_shield`（T3 重装防御者）、`enemy_1500_skulsr`（T4 碎骨）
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
- `BattleFX/`：`FX_UnitGroundShadow.png`、`FX_DeathDissolveNoise.png`、`FX_DeathShard_Star35.png`、`FX_Projectile_Crossbow.png`、`FX_Projectile_ClassicArrow.png`、`FX_Projectile_Arrow.png`、`FX_Projectile_MortarShell.png`、`FX_Trail_Smooth.png`、`FX_Trail_Mortar.png`、`FX_Trail_Arts.png`、`FX_Hit_MeleeSlash.png`、`FX_Hit_PhysicalBurst.png`、`FX_Hit_ArrowStar.png`、`FX_Hit_ShockRing.png`、`FX_Hit_BlastSpark.png`、`FX_Hit_BlastSmoke.png`

#### 4. 已装配工程的多期管理

打开 `Assets/_Project/Scenes/ArenaMain.unity`，直接 Play 默认进入 **EP01 整合运动 VS 卡西米尔**。操作面板默认隐藏。按 H 打开或收起。

- 在面板选期号后点「加载对局」从头开局。左右下拉框可混搭已收录的阵营，切换立即重开。普通「重开」保留当前组合。
- Unity 编辑器中点「另存为新一期」复制当前对局配置，并自动载入新期。停止播放后新期仍保留。非播放状态也可在 Project 选中 MatchSetup，使用 `Tools → Arknights Plinko → Episodes → 另存为新一期 (当前对局或选中配置)`。打包版本可加载构建时收录的期次。
- 在 `Assets/_Project/ScriptableObjects/Resources/Episodes/EPxx` 调整新期。MatchSetup 控制标题、战线与弹珠配置，Left 和 Right 各自保存阵营、技能、单位、召唤物、动作映射与 Boss 参数。碎骨看 SkullSettings，血骑士看 BloodKnightSettings。赞助技能的 sponsorAttackSpeed 为 2 时攻速增加 100%。
- 另存不覆盖已有目录。保留 EP01 作为基准，手动换兵时把可修改的单位及依赖一并复制到新期并重绑。Spine 骨骼、贴图、特效、音效与代码仍共享。期次不保存战斗进度或逐帧录像。
- 日常新增模型用 `Tools → Arknights Plinko → Episodes → 只补齐新敌怪映射和兵种`，无需全量装配。

#### 5. 首次装配或主动重建场景

以下流程会重写旧模板并重建场景。已有可运行工程日常换期请用上面的入口。

1. 点击顶部菜单 **`Tools -> Arknights Plinko -> 1. Apply Project Layers & Physics`**（首次打开项目执行一次）。
2. 点击顶部菜单 **`Tools -> Arknights Plinko -> 4. Auto-Build Imported Spine Factions`**。
   - 会自动规范后缀、扫描全部 `*_SkeletonData.asset`、匹配动作名与 `OnAttack` 帧事件、生成 `SpineMap_*.asset` / `Unit_*.asset` / 阵营资产，并将全部贴图装配至 `Assets/_Project/Scenes/ArenaMain.unity`。
3. 打开 `Assets/_Project/Scenes/ArenaMain.unity`，将 **Game** 窗口分辨率设为 **`1920x1080`（16:9）**，按 **Play** 即可开打！

---

## 三、运行时操作与快捷键

| 按键 / 操作 | 功能 |
| :--- | :--- |
| **`H`** | 显示或收起调试栏，进入对局时默认隐藏 |
| **`A` / `D`** 或 **鼠标右键 / 中键拖拽** | 手动左右平移下方战场镜头 |
| **`Space`** | 镜头立即回锁自动前线追踪模式 |
| 底部调试栏 | 切换左右阵营并重开、暂停、`1x / 2x / 4x` 倍速、重开、手动刷出左/右 T1–T4 单位 |

---

## 四、运行自动化测试

在 Unity 菜单打开 **`Window -> General -> Test Runner`**：
- **EditMode 标签页**：点击 **Run All**（包含阵营技能和 Boss 机制测试，覆盖程序集层隔离、配置校验、战斗模拟、近战命中、无击退、抛物线躲避/溅射、留声机高速锁敌、500 血清屏波、时间制射速、上层 101∶48∶91 比例与炮口角度、60/120/180s 封锁墙、T3 和 T4 血条与死亡消散）。
- **PlayMode 标签页**：点击 **Run All**（覆盖 ArenaMain 场景、Boss 复活与赞助、弹珠物理闭环、分裂回运连发、防卡球看门狗与完整对局端到端仿真）。

---

## 五、项目结构概览

```text
Assets/_Project/
├── Art/
│   ├── Resources/Broadcast/       # 观战界面与战场底图，进入 Play 时自动应用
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
│   ├── Resources/Episodes/        # 分期配置，EP01 默认启动
│   └── Matches/                   # 旧生成模板 MatchSetup_Default.asset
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
    ├── EditMode/                  # 判定、分期配置、阵营技能和回归测试
    └── PlayMode/                  # 弹珠、对局、镜头与表现测试
```

---

## 六、制作工作流与分支

`main` 存放 Unity 工程、对局配置、测试和项目文档。[`skill` 分支](https://github.com/Alen114/Arknights-Faction-Simulating-Battle/tree/skill)独立存放[制作指南](https://github.com/Alen114/Arknights-Faction-Simulating-Battle/blob/skill/docs/skills/arknights-faction-battle/SKILL.md)、模板和辅助脚本，涵盖选角、技能设计、素材核对、实机验收、封面和开场讲解。

首次安装时在 `main` 工程根目录执行以下命令，只取工作流文件，无需切换工程分支。若本地已有 `AGENTS.md` 或同名 Skill，先核对差异，避免覆盖自定义内容。

```bash
git fetch origin skill
git restore --source=FETCH_HEAD --worktree -- docs/skills/arknights-faction-battle AGENTS.md
```

从工程根运行 `python -B -X utf8 docs/skills/arknights-faction-battle/scripts/inspect_faction.py --episode 2` 可只读查看第二期配置，需 Python 3.10+ 和 PyYAML。Skill 目录和入口文件由 `skill` 分支维护，提交 `main` 时请按路径选择文件。

## 七、更多文档

- [第二期机制与数值](docs/EP02-Dublinn-Siracusa.md) · [第二期逐版验证记录](docs/EP02-Frontline-Log.md)

- **AI Agent / 接手开发者详细交接文档**：[AGENT_HANDOFF.md](AGENT_HANDOFF.md)（包含完整架构 DAG、全部核心常量与参数、完整版本修改历史、踩坑清单与验证流水线）
- **Unity 2020.3 + Spine 3.8 安装备忘**：[docs/setup-unity-2020.3-spine38.md](docs/setup-unity-2020.3-spine38.md)
- **初版架构设计与计划**：[docs/superpowers/specs/2026-12-19-arknights-plinko-battler-design.md](docs/superpowers/specs/2026-12-19-arknights-plinko-battler-design.md)
