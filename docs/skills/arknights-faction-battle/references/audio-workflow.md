# 原版音效的选择和接入

## 先核对原版事件

按[素材检索](asset-library.md)逐个查精确 ID、召唤物和全局信号。按需对照 `GameData/cn/gamedata/excel/audio_data.json` 里的 bank、别名和停止控制。记录动作、阶段、事件钩子、bank、WAV 路径、依据和待核项。

1. `direct_audio_bindings` 用精确敌怪 ID、实际挂载的专属弹道或可追溯的专属 Buff 确证。公共信号用 `--signal` 单查，确认本次事件确实触发该信号。
2. `ability_node_audio_bindings` 只作能力节点证据。核对本体节点、技能阶段和实际触发事件，排除同名通用节点、`ambiguous` 项与其他敌怪或干员的专属 bank。仅凭 `audio_clips`、相似文件名或 `exists_local` 不能宣称原版对应。排除 `empty.wav` 和缺文件项。没有确证时明确标注候选或通用替代。
3. 保留 `delay`、音高、音量、权重、并发上限和 `ctrl_banks`。分清出手、弹道到达、实际受击、循环退出。将原事件时间、模拟出手帧与 WAV 首个瞬态对齐，避免重复等待前摇，排查片头静音和加载延迟。

## 接入与静音验收

- 按精确角色与事件绑定 `Scripts/UI/BattleAudio.cs`。沿用分组、限流、密度衰减和关键技能压低普通攻击的逻辑。T1 刃击只在实际命中时触发。T2 发射和命中分开。群攻同一击合并同类命中声，连击逐段判断。落空仍可保留独立的发射和爆炸，不能补受击声。
- 获准接入时，`python -B -X utf8 Tools/prepare_battle_sfx.py` 从 `new Cue("片段名", …)` 静态声明收集名称，按 `Audio_SFX/audio_index.csv` 验证唯一性和 16-bit PCM，写入 `Art/ArknightsNative/Resources/BattleSfx`。先查动态名称和同名冲突。保留原始 WAV，必要时处理副本。
- 后台全程不向播放设备输出声音，保持用户系统音量不变。用离线文件、频谱、波形和事件日志核对 1 倍速单兵、双方技能同放、后期混战、暂停和重开。对照命中帧与瞬态时间差、同组每秒触发数、短时响度、峰值削波和循环残留。只有源 WAV 时只能证明素材情况。没有实际混音就注明未验收混战音量，离线分析不能写成试听。
