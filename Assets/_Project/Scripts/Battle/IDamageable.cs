using ArknightsPlinko.Data;

namespace ArknightsPlinko.Battle
{
    public readonly struct DamageResult
    {
        public readonly float HpDamage;
        public readonly float ShieldAbsorbed;
        public readonly bool Killed;

        public DamageResult(float hpDamage, float shieldAbsorbed, bool killed)
        {
            HpDamage = hpDamage;
            ShieldAbsorbed = shieldAbsorbed;
            Killed = killed;
        }
    }

    public interface IDamageable
    {
        FactionSide Side { get; }
        float X { get; }
        bool IsAlive { get; }
        DamageResult ApplyDamage(float rawDamage);
        void ApplyKnockback(float signedPushDelta, float laneLength);
    }
}
