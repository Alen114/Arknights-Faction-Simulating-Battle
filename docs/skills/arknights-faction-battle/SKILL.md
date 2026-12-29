---
name: arknights-faction-battle
description: 为 Unity 明日方舟小球阵营模拟战设计阵营、四档敌怪、近战动作测距、远程抛物线与碰撞出伤、Boss 与阵营技，按期查数值、换队、接入原生模型和音画、验证对局。也用于按实际录像编写开场机制讲解、制作标注与透明字幕轨、在剪映叠加复核、用原版 Spine 图层制作对阵封面。
---

# 明日方舟小球阵营模拟战

目标是把一场有辨识度、可反制、便于录制的对局放进已经能运行的工程。优先用中文回答，先说结论。不要从头搭建 Unity。

## 先确定本次交付

- “先看、想法、方案、怎么实现”只做调查与方案。没有修改需求时保持工程只读。用户明确要求开做或已确认同一方案后，沿用其决定，直接实现并验证授权范围内的事项。
- “改一个数值、修一个问题、找一个素材”只走相关分支。不要借机换阵容、改物理、重建默认场景、升级插件或制作无关产物。
- “下一期”先确定左右阵营和各自四档。用户已定的角色、技能和数值优先。信息不足先查本地数据和现有文档。只有影响身份或方向且查不到的歧义才向用户确认。语音中的雪骑士、血归等称呼结合上下文和 ID 核对。
- “复刻某期”先确认当期阵容和版本。先读 [多期管理](references/episode-management.md)。场景默认 EP01，面板默认隐藏，按 H 切换。先另存再改新期，避免反写旧期。配置存档不含战斗进度。
- “开场讲解、机制字幕”先对齐录像与录制时的规则。只要文案就交短句或 SRT，要求图文再做透明轨，要求剪映操作才改指定草稿。录屏和剪辑任务无需改游戏。

## 跨 Agent 使用

本工程维护入口是 `docs/skills/arknights-faction-battle/`。本机 Codex、Antigravity 和 Claude Code 共用此目录。只更新工作流时仅改这里，无需同步多份或改动游戏。

从 Unity 工程根目录工作。支持 Skills 的工具可以直接加载本目录。其他工具可先读本文，再按任务打开下方链接。所有 references、assets、scripts 均相对本文件所在目录。若另行安装，把命令中的 $skill 设为当前 SKILL.md 的父目录绝对路径。无需复制 Unity 工程或原始素材到 Skill 目录。

查询配置需要 Python 3.10+ 和 PyYAML。若只有文档读取权限，可以提供设计和核对清单，标明未执行的步骤。封面导出脚本用于 Windows，在其他安装位置通过 -Unity 指定 Unity.exe。不要假定当前工具拥有上一个 Agent 的会话记录或运行权限。

## 开工定位

1. 从当前工作区找 `ProjectSettings/ProjectVersion.txt`、`Assets/_Project`、`LocalAssets`。脚本位置以本 Skill 的实际目录为准。不要把脚本装进 Unity 的 Assets。
2. 首次接手看工程 `README.md`、`AGENT_HANDOFF.md` 相关段落和 [项目地图](references/project-overview.md)。素材任务再读 `LocalAssets/README_LOCAL_ASSETS.md`。文档记录可能滞后，沿场景引用、实际资产、运行时代码和测试核实当前效果。重建后的行为另查生成器。先区分当前默认、调试临时换队和目标期。
3. 需要核对对局时，从工程根目录执行下面的只读命令。若安装目录不同，把 `$skill` 换为实际路径。脚本失败时先解释缺项，可沿引用手查。涉及改动时记录原有工作区变化，保护用户未提交工作。

```powershell
$skill = (Resolve-Path -LiteralPath './docs/skills/arknights-faction-battle').Path
python -B -X utf8 "$skill/scripts/inspect_faction.py"
# 查指定期，替换成目标期号
python -B -X utf8 "$skill/scripts/inspect_faction.py" --episode 1
```

## 按需求读取

| 需求 | 打开的指南 | 给用户的结果 |
|---|---|---|
| 新一期、选角、机制建议 | [设计原则](references/design-principles.md)、[阵营](references/faction-design.md)、[敌怪与 Boss](references/enemy-design.md)、[素材检索](references/asset-library.md) | 两队各四档、阵营技、Boss 出手与反制、缺失项。用 [阵容表](assets/faction-design-template.md)、[Boss 表](assets/boss-design-template.md) 组织，按需精简 |
| 查素材、补动作或技能 | [素材检索](references/asset-library.md)，按需看 [Spine](references/spine-workflow.md)、[粒子特效](references/vfx-workflow.md)、[音效](references/audio-workflow.md) | 精确 ID、路径、验证程度、替代方案 |
| 已确认制作、修逻辑、调数值 | [Unity 接入](references/unity-integration.md)、[实机验收](references/balance-and-testing.md)，再选对应表现指南 | 实际变更、验证结果、未确认事项和重建风险 |
| 录制、封面 | [录制与封面](references/video-cover.md) | 需要的比例和可直接使用的文件，人物全部来自用户提供的原版贴图 |
| 开场机制介绍、讲解字幕、剪映叠加 | [讲解制作与验收](references/commentary-workflow.md)、[讲解模板](assets/commentary-template.json) | 按需交付分段文案、SRT、透明图层与视频、静音预览或已复核的草稿 |
| 留档、换期、混搭 | [多期管理](references/episode-management.md)、[单期记录](assets/episode-template.md) | 说清当前能复用什么、哪些依赖共享、怎样恢复。按需生成记录，不自动改架构 |

## 始终保留的约定

- **所有地面敌怪生成时必须共用同一条地面线，脚点 Y 坐标一致，保留原生动作。** 双方普通兵、精英、Boss 和地面召唤物都适用，增援、复活和变身也要遵守。取消随机纵向偏移，不按阵营、体型或人群密度分排。只统一站位基准，保留 Spine 原生起伏、跳跃与落地。见[地面站位](references/vfx-workflow.md#地面站位)和[验收用例](references/balance-and-testing.md#地面同线必测)。
- **近战射程对齐出手动作，范围内全员受击。** 按实际模型缩放测量武器、爪或身体在命中帧的前缘，不选主目标。普通兵、召唤物、Boss 各形态的普攻、近战技能和多段追击都适用。每击按命中时的实际范围，对所有可受击敌军各结算一次全额基础伤害，无人数上限、主次差别或距离衰减。详见[近战判定](references/enemy-design.md#近战判定)。旧期复刻忠于录制版本，不能据此回改历史期次。
- **远程投射物默认走可见抛物线，首次碰到可受击敌方模型就出伤。** 从离手到落地沿弹道连续检查，实际接触点或未被拦截的落点周围 0.3 格内全额溅射，同一发对同一人只结算一次。防御塔和有明确特殊规则的技能单列。详见[远程判定](references/enemy-design.md#远程判定)和[模型轮廓与弹道接入](references/unity-integration.md#模型轮廓与弹道接入)。
- **密集战斗允许重叠。** 血条固定在角色头顶，伤害数字从受击部位向上、左上或右上随机淡入淡出。小兵可做极小的固定横向显示偏移，不能改变脚点高度、真实距离或碰撞。见[画面与命中反馈](references/vfx-workflow.md#地面站位)。
- 每方四个出兵槽，召唤物独立。保留弹珠随机发射、障碍位置和轨迹、分裂回运、分屏与战术转播风格，除非用户要求改变。T1 多、T4 少，调频率要兼顾总兵量。
- 先找用户提供的原版专属素材，再找同机制通用素材、适配素材。按模型、动作、特效、音效分别注明依据。仅有候选名不算完成。已有原版角色优先直接渲染，封面人物禁止生成式重画。原始素材只读，按需拷贝。不把本机原生素材打包到 Skill、提交到仓库或上传发布。
- 原作机制要可辨认，数值服从当前横版战场。先用已有属性和状态。逻辑在模拟层，表现跟随事件，不让粒子、音效或动画重复结算伤害。
- 后台测试全程静音，音频看离线频谱和事件时点。完成时区分配置核对、模拟、实机看帧、音频分析和剪映复核，注明缺失替代与未跑项。纯文案、剪辑或封面不用跑战斗测试。
