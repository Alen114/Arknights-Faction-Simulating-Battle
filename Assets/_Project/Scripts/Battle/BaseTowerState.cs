using UnityEngine;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Battle
{
    public sealed class BaseTowerState : IDamageable
    {
        public FactionSide Side { get; }
        public float X { get; }
        public float MaxHp { get; }
        public float CurrentHp { get; private set; }
        public bool IsAlive => CurrentHp > 0f;

        public BaseTowerState(FactionSide side, float x, float maxHp)
        {
            Side = side;
            X = x;
            MaxHp = maxHp;
            CurrentHp = maxHp;
        }

        public DamageResult ApplyDamage(float rawDamage)
        {
            if (!IsAlive || rawDamage <= 0f)
            {
                return new DamageResult(0f, 0f, false);
            }

            float loss = Mathf.Min(CurrentHp, rawDamage);
            CurrentHp -= loss;
            bool killed = CurrentHp <= 0f;
            if (killed) CurrentHp = 0f;
            return new DamageResult(loss, 0f, killed);
        }

        public void ApplyKnockback(float signedPushDelta, float laneLength)
        {
            // 基地免疫击退
        }
    }
}
