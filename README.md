# 明日方舟小球阵营模拟战 · 制作 Skill

[打开制作指南](docs/skills/arknights-faction-battle/SKILL.md) · [查看 Unity 工程](https://github.com/Alen114/Arknights-Faction-Simulating-Battle/tree/main)

本分支独立维护阵营设计、分期管理、素材核对、对局验收、封面和开场讲解流程。游戏代码与对局配置在 `main`，本分支不含 Unity 工程或游戏原生素材。

## 接入工程

首次安装时，在 `main` 工程根目录运行以下命令。若已有同名 Skill 或 `AGENTS.md`，先对比差异，只取需要的文件，避免覆盖本地修改。

```bash
git fetch origin skill
git restore --source=FETCH_HEAD --worktree -- docs/skills/arknights-faction-battle AGENTS.md
```

保持 Unity 工程在 `main`。将 Agent 的技能入口指向 `docs/skills/arknights-faction-battle/`，或让 Agent 先读该目录的 `SKILL.md`。需要独立维护工作流时，在另一目录检出 `skill`，单独提交改动。

## 选用工作流

| 任务 | 从这里开始 |
| --- | --- |
| 查期次、换阵营 | [多期管理](docs/skills/arknights-faction-battle/references/episode-management.md) |
| 设计兵种与 Boss | [敌怪与近战判定](docs/skills/arknights-faction-battle/references/enemy-design.md) · [地面同线与动作](docs/skills/arknights-faction-battle/references/vfx-workflow.md#地面站位) |
| 找素材、对齐事件 | [素材检索](docs/skills/arknights-faction-battle/references/asset-library.md) · [原版音效](docs/skills/arknights-faction-battle/references/audio-workflow.md) |
| 录制与剪辑 | [对局验收](docs/skills/arknights-faction-battle/references/balance-and-testing.md) · [视频封面](docs/skills/arknights-faction-battle/references/video-cover.md) · [开场讲解与剪映](docs/skills/arknights-faction-battle/references/commentary-workflow.md) |

新期有两条强制规则。双方地面单位从生成起共用同一脚点 Y，保留原生动作。所有近战每击按实际范围全额命中所有合格敌军，不选主目标。

配置检索需要 Python 3.10+ 与 PyYAML。生成 SRT 只需 Python，透明标注图另需 Pillow 与中文字体，透明视频另需 FFmpeg。命令从 Unity 工程根目录运行。
