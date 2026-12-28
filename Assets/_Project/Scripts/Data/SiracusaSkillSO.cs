using UnityEngine;

namespace ArknightsPlinko.Data
{
    [CreateAssetMenu(menuName = "Arknights Plinko/阵营/叙拉古")]
    public sealed class SiracusaSkillSO : FactionSkillSO
    {
        [Header("血债账款 · 清算持续时间用 baseDurationSeconds")]
        public UnitDefinitionSO cleaner;
        public int cleanerLimit = 2, passengers = 3;
        public float revealRange = 2, restoreDelay = 1, executionDamage = 180, executionInterval = 1.08f;
        [Range(0, .5f)] public float executionReduction = .15f;
        [Range(0, .5f)] public float familyAttackBonus = .15f;
        [Header("扎罗双爪")]
        [Tooltip("勾选后每爪命中范围内所有敌人，否则总人数受兵种 maxTargets 限制。")]
        public bool clawHitsAll;
        [Min(0f)] public float clawRadius = 1.5f;
        [Range(0f, 1f)] public float clawSplashMultiplier = .5f;
        [Header("溶血骇惧")]
        public float terrorRange = 5, terrorCooldown = 14, breakDamage = 300, attackSlow = .35f;
        public int terrorTargets = 3;
        [Header("远古威慑 · 单命形态")]
        [Range(0f, 1f)] public float menaceAt = .6f;
        public float menaceRadius = 3.8f;
        [Range(0f, .8f)] public float menaceSlow = .2f;
        public float[] fearLoss = { 50, 80, 110 };
        public override FactionSkillActivationResult EvaluateActivation(float percent)
            => new FactionSkillActivationResult(baseDurationSeconds, 1, 1);
    }
}
