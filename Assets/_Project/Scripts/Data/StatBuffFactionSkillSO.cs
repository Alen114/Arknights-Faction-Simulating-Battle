using UnityEngine;

namespace ArknightsPlinko.Data
{
    [CreateAssetMenu(menuName = "Arknights Plinko/Faction Skill (Stat Buff)", fileName = "Skill_")]
    public class StatBuffFactionSkillSO : FactionSkillSO
    {
        [Header("激活期属性加成")]
        [Min(0f)] public float baseAttackBonusPercent = 20f;
        [Min(0f)] public float stackToAttackRatio = 0.5f;
        [Min(0f)] public float stackToDurationRatio = 1.0f;
        [Min(0f)] public float moveSpeedBonusPercent = 15f;

        public override FactionSkillActivationResult EvaluateActivation(float currentStackPercent)
        {
            float clampedStack = Mathf.Max(0f, currentStackPercent);
            float duration = baseDurationSeconds * (1f + (clampedStack / 100f) * stackToDurationRatio);
            float attackMult = 1f + (baseAttackBonusPercent + clampedStack * stackToAttackRatio) / 100f;
            float moveMult = 1f + moveSpeedBonusPercent / 100f;
            return new FactionSkillActivationResult(duration, attackMult, moveMult);
        }
    }
}
