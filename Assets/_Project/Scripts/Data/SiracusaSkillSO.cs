using UnityEngine;

namespace ArknightsPlinko.Data
{
    [CreateAssetMenu(menuName = "Arknights Plinko/阵营/叙拉古")]
    public sealed class SiracusaSkillSO : FactionSkillSO
    {
        [Header("血债账款 · 清算持续时间用 baseDurationSeconds")]
        public UnitDefinitionSO cleaner;
        public int cleanerLimit = 2, passengers = 3;
        public float revealRange = 2, executionDamage = 120, executionInterval = 1.25f;
        [Header("溶血骇惧")]
        public float terrorRange = 5, terrorCooldown = 14, breakDamage = 300, attackSlow = .35f;
        public int terrorTargets = 2;
        public float[] fearLoss = { 50, 80, 110 };
        public override FactionSkillActivationResult EvaluateActivation(float percent)
            => new FactionSkillActivationResult(baseDurationSeconds, 1, 1);
    }
}
