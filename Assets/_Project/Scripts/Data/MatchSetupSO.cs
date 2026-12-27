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

        [Header("确定性随机（方便复盘调平衡）")]
        public bool useFixedSeed = false;
        public int randomSeed = 20261219;
    }
}
