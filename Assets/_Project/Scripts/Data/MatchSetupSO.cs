using UnityEngine;

namespace ArknightsPlinko.Data
{
    [CreateAssetMenu(menuName = "Arknights Plinko/Match Setup", fileName = "MatchSetup_")]
    public class MatchSetupSO : ScriptableObject
    {
        [Header("对局期次 · 0 为旧模板")]
        [Min(0)] public int episodeNumber;
        public string episodeTitle;
        public string EpisodeLabel => $"EP{episodeNumber:D2}  " +
            (string.IsNullOrWhiteSpace(episodeTitle) ? $"{leftFaction?.factionName} VS {rightFaction?.factionName}" : episodeTitle);

        public FactionDefinitionSO leftFaction;
        public FactionDefinitionSO rightFaction;
        public PlinkoBoardConfigSO plinkoConfig;

        [Min(10f)] public float laneLength = 40f;
        [Min(10)] public int maxUnitsPerSide = 120;
        [Tooltip("每段近战命中正前方射程内的全部可受击敌军，忽略主目标、人数上限和溅射衰减。")]
        public bool meleeHitsAllInReach;
        [Tooltip("0 沿用不限额规则。大于 0 时，每侧首领上限从 1 名在指定战斗秒数后增至 2 名。")]
        [Min(0)] public float secondBossUnlockAtSeconds;
        [Tooltip("上层常规发射的最短间隔（秒），0 保留原节奏。分裂回运不受影响。")]
        [Range(0, 5)] public float minimumUpperFireInterval;
        [Tooltip("两侧留声机的攻防覆盖半径。0 沿用原始设定。")]
        [Min(0)] public float towerRangeOverride;
        [Tooltip("两侧留声机的单发伤害。0 沿用原始设定。")]
        [Min(0)] public float towerDamageOverride;
        [Tooltip("两侧留声机的攻击间隔（秒）。0 沿用原始设定。")]
        [Min(0)] public float towerIntervalOverride;

        [Header("确定性随机（方便复盘调平衡）")]
        public bool useFixedSeed = false;
        public int randomSeed = 20261219;
    }
}
