using UnityEngine;

namespace ArknightsPlinko.Data
{
    public readonly struct FactionSkillActivationResult
    {
        public readonly float DurationSeconds;
        public readonly float AttackMultiplier;
        public readonly float MoveSpeedMultiplier;

        public FactionSkillActivationResult(float durationSeconds, float attackMultiplier, float moveSpeedMultiplier)
        {
            DurationSeconds = durationSeconds;
            AttackMultiplier = attackMultiplier;
            MoveSpeedMultiplier = moveSpeedMultiplier;
        }
    }

    public abstract class FactionSkillSO : ScriptableObject
    {
        public FactionSkillKind kind;
        public UnitDefinitionSO sponsorDrone;
        [Min(1f), Tooltip("赞助击落后攻速倍率，2 表示 +100%")]
        public float sponsorAttackSpeed = 2f;
        [Min(0)] public float stealthRevealRange = 2f;
        [Min(0)] public float stealthRevealSeconds = 1f;
        public string skillName = "战术指令";
        [Min(1)] public int ballsRequired = 10;
        [Min(0f)] public float stackPercentPerBall = 2f;
        [Min(0.5f)] public float baseDurationSeconds = 5f;

        public abstract FactionSkillActivationResult EvaluateActivation(float currentStackPercent);
    }
}
