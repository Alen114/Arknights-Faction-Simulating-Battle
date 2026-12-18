using UnityEngine;

namespace ArknightsPlinko.Data
{
    [CreateAssetMenu(menuName = "Arknights Plinko/Faction Definition", fileName = "Faction_")]
    public class FactionDefinitionSO : ScriptableObject
    {
        public string factionId = "faction_default";
        public string factionName = "未命名阵营";
        public Color themeColor = new Color(0.55f, 0.75f, 0.35f, 1f);
        public Sprite flagshipSprite;
        [Min(100f)] public float baseMaxHp = 2500f;

        [Tooltip("固定 4 个兵种槽位，按 1 阶 → 4 阶顺序排列")]
        public UnitDefinitionSO[] roster = new UnitDefinitionSO[4];

        public FactionSkillSO factionSkill;
    }
}
