using UnityEngine;

namespace ArknightsPlinko.Data
{
    [CreateAssetMenu(menuName = "Arknights Plinko/阵营/深池")]
    public sealed class DublinnSkillSO : FactionSkillSO
    {
        [Header("燃烧的芦苇丛 · 大火持续时间用 baseDurationSeconds")]
        public float fieldWidth = 6, spreadTime = 1, smallWidth = 2, smallDuration = 3, igniteInterval = 6;
        public float proximity = 1.5f, guardReduction = .15f, deathDamage = 45, deathRadius = 1.5f;
        [Header("灼燃损伤 · 积累与爆发")]
        public float normalLimit = 200, bossLimit = 400, burstDamage = 400, recovery = 10;
        [Min(0f)] public float scorchDamagePerSecond;
        [Tooltip("爆发恢复期内，引火者与领袖对该目标的直接伤害加成。")]
        [Min(0f)] public float scorchAttackBonus;
        public float firePerSecond = 20, soldierBurn = 30, guardBurn = 60, igniterBurn = 50, deathBurn = 60;
        [Header("主宰")]
        public float castRange = 5, sealDuration = 2, explosionRadius = 1.5f, damage = 200, burn = 120;
        [Tooltip("爆炸命中半径内全部敌军和敌塔，不改变封锁人数。")]
        public bool dominionHitsAll;
        [Tooltip("关闭全体命中时，每个爆心最多命中的目标数。")]
        public int targets = 3;
        public float cooldown = 12, retargetDelay = 8;
        [Tooltip("领袖齐射副弹的基础伤害。0 表示每发均使用当前普攻伤害。")]
        [Min(0)] public float secondaryDamage = 80;
        [Header("领袖 · 单命转形与长枪")]
        [Range(0f, 1f)] public float kindleAt = .5f;
        public float empoweredAttack = 1.2f, spearReach = 2.15f, kindleDuration = 4f;
        [Min(1)] public int spearTargets = 3;
        [Header("予取予夺与新生")]
        public float sacrificeAt = .5f;
        [Tooltip("献祭距离（格）。0 表示全场。")]
        [Min(0)] public float sacrificeRange = 4;
        public float shieldPerSoldier = 150, shieldTime = 6;
        [Tooltip("新生的全队冷却（秒）。0 表示每名阵亡的引火者均可触发。")]
        [Min(0)] public float newLifeInterval = 10;
        public int sacrifices = 2;
        [Header("余烬")]
        public float soldierDelay = 4, guardDelay = 5, emberSpeed = .45f, detectionRange = 2, reviveHp = .5f;
        public float emberRestoreDelay = 3f;
        public int soldierHits = 5, guardHits = 10;

        public override FactionSkillActivationResult EvaluateActivation(float percent)
            => new FactionSkillActivationResult(baseDurationSeconds, 1, 1);
    }
}
