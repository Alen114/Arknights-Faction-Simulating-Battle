# 素材检索与证据

`LocalAssets` 是用户提供的本地素材库。以实际文件为准。不要依赖开发机曾经存在的其他绝对路径，避免直接改原始库或批量复制整库。以下命令均在工程根目录，`$skill` 见主文件。

## 先查再定

```powershell
python -B -X utf8 "$skill/scripts/inspect_enemy.py" 爱国者 霜星
python -B -X utf8 "$skill/scripts/inspect_enemy.py" enemy_1506_patrt --alias patriot --limit 12
python -B -X utf8 LocalAssets/Tools/import_enemies_to_unity.py --search 爱国者
python -B -X utf8 LocalAssets/Tools/query_fx_blueprint.py patrt --limit 30
python -B -X utf8 LocalAssets/Tools/query_fx_blueprint.py patrt_attack_01_hit --detail
python -B -X utf8 LocalAssets/Tools/query_audio_sfx.py patriot --limit 24
python -B -X utf8 "$skill/scripts/check_assets.py" enemy_1506_patrt --fx patrt_attack_01_hit --sfx e_atk_patriot1_n
```

- `inspect_enemy.py` 与 `check_assets.py` 用 Python 3.10+ 标准库。前者优先精确 ID，再按中文名或 ID 子串检索，默认前 12 个敌人，可调 `--max-enemies`。只报候选。后者可给多个 ID，重复 `--fx` / `--sfx` 精确核对。非零退出时看具体缺项。仅检查指定对象，不能证明整套技能已齐。命令示范的攻击声和特效需要各自核对，未声明一一对应。
- 中文名 → `enemy_index.json` → `enemy_id` 和变体 → `GameData/cn` 对照敌怪档案和数值。例子是霜星 `enemy_1505_frstar` 和冬痕 `enemy_1510_frstar2`。带后缀的条目可能没有 Spine，不能随意合并同名变体。
- `Enemies_Spine/<去掉 enemy_ 的 ID>/` 核对 .skel、.atlas、图集中列出的所有 PNG 页；`Icons/enemy` 查头像，`Icons/camplogo` 查徽章。比对索引绝对路径和实际位置。同名骨骼可能被多个目录共享，例如第一期士兵的索引目录 5068_iznsbr 与 1002_nsabr 文件相同。工具核对 .skel、.atlas、PNG 内容。只有共享目录时还需从原始数据库核实 prefabKey、阶段与皮肤。搬机后优先在副本修索引或按相对路径读取，避免错误导入。
- `BattleFX_Blueprints` 用 `fx_prefab_index.json` 交叉查 `EnemyFX`、`Effects`、`Projectiles`、`TokenFX`、`MapFX` 与 `SharedLibrary`。贴图查 `texture_png_map.json`、`BattleFX_Textures` 和 `BattleCommon_And_Effects`。缺网格/动画时查用户提供的 `BattleFX_UnityFS_Standard/cab_manifest.json` 和对应包。
- 音效先运行 `python -B -X utf8 LocalAssets/Tools/query_enemy_bindings.py enemy_1506_patrt`。按完整 ID、专属弹道和 Buff 确证，能力节点单列，共用节点需复核。全局爆条用 `--signal ep_break_ --event ON_BUFF_START`，第二期用 `--ep02`。保留原事件、延迟、音高、音量和停止条件。未命中再查 `Audio_SFX/audio_index.json`，按音色找到的候选不可标为确证。区分“未检出”“库里没有”和“未导入 Unity”。
- `Fonts`、`Stage_And_Traps` 按需取字体、场景和装置。封面人物只用已有透明层或原版 Spine 姿势。未经用户要求不换地板和塔。

## 提交给用户的信息

每项写「用途 / 原名或 ID / 所在路径 / 状态 / 适配」。状态可用候选、文件已核、成功导入、实机已核、缺失。缺专用时先列同用途原版通用方案；缺关键文件则列精确缺项和受影响的功能，其他可做部分继续。没有实测的匹配不能写成完全还原。
