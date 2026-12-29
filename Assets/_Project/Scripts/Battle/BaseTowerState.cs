using UnityEngine;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Battle
{
    /// <summary>
    /// 基地重装防卫炮塔状态：
    /// 优先索敌射程内【最大生命值最高】的敌方单位发射重炮光球并少量治疗附近友军，
    /// 并在首次生命值跌至 500 时触发一次全屏敌军清屏保护机制。
    /// </summary>
    public sealed class BaseTowerState : IDamageable
    {
        public const float DefaultAttackRange = 9.0f;
        public const float DefaultAttackInterval = 0.25f;
        public const float HealInterval = 1.00f;
        public const float DefaultAttackDamage = 70f;
        public const float DefaultHealAmount = 16f;
        public const float DefaultProjectileSpeed = 19.5f;
        public const float DefaultEmergencyPurgeThreshold = 500f;

        public FactionSide Side { get; }
        public float X { get; }
        public float MaxHp { get; private set; }
        public float CurrentHp { get; private set; }
        public float AttackRange { get; private set; }
        public float AttackInterval { get; private set; }
        public float AttackDamage { get; private set; }
        public float HealAmount { get; }
        public float ProjectileSpeed { get; }
        public float EmergencyPurgeThreshold { get; }
        public bool HasTriggeredEmergencyPurge { get; private set; }
        public float AttackCooldown { get; private set; }
        private float _healCooldown;
        public bool IsAlive => CurrentHp > 0f;

        public BaseTowerState(
            FactionSide side,
            float x,
            float maxHp,
            float attackRange = DefaultAttackRange,
            float attackInterval = DefaultAttackInterval,
            float attackDamage = DefaultAttackDamage,
            float healAmount = DefaultHealAmount,
            float projectileSpeed = DefaultProjectileSpeed,
            float emergencyPurgeThreshold = DefaultEmergencyPurgeThreshold)
        {
            Side = side;
            X = x;
            MaxHp = maxHp;
            CurrentHp = maxHp;
            AttackRange = Mathf.Max(0f, attackRange);
            AttackInterval = Mathf.Max(0.25f, attackInterval);
            AttackDamage = Mathf.Max(0f, attackDamage);
            HealAmount = Mathf.Max(0f, healAmount);
            ProjectileSpeed = Mathf.Max(4f, projectileSpeed);
            EmergencyPurgeThreshold = Mathf.Max(0f, emergencyPurgeThreshold);
            HasTriggeredEmergencyPurge = false;
            AttackCooldown = Mathf.Min(0.65f, AttackInterval * 0.55f);
            _healCooldown = HealInterval * 0.55f;
        }

        public bool TickHealReady(float dt)
        {
            if (!IsAlive || HealAmount <= 0f || AttackRange <= 0f) return false;
            _healCooldown = _healCooldown > 0f ? _healCooldown - dt : 0f;
            return _healCooldown <= 0f;
        }

        internal void ApplyTuning(float maxHp, float range, float damage, float interval)
        {
            if (MaxHp != maxHp)
            {
                CurrentHp = (CurrentHp / MaxHp) * maxHp;
                MaxHp = maxHp;
            }
            AttackRange = range;
            AttackDamage = damage;
            interval = Mathf.Max(.25f, interval);
            if (AttackInterval == interval) return;
            if (AttackCooldown > 0f) AttackCooldown *= interval / AttackInterval;
            AttackInterval = interval;
        }

        public void ResetHealCooldown()
        {
            _healCooldown = HealInterval + Mathf.Min(0f, _healCooldown);
        }

        public bool TickAttackReady(float dt)
        {
            if (!IsAlive || AttackDamage <= 0f || AttackRange <= 0f) return false;
            // Carry only the current tick's overshoot (0.25 s is 12.5 physics ticks).
            // An idle tower cannot bank shots.
            AttackCooldown = AttackCooldown > 0f ? AttackCooldown - dt : 0f;
            return AttackCooldown <= 0f;
        }

        public void ResetAttackCooldown()
        {
            AttackCooldown = AttackInterval + Mathf.Min(0f, AttackCooldown);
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

        /// <summary>
        /// 基地血量首次从高于阈值跌落至阈值及以下时，锁定血量至阈值并消耗唯一一次残血清屏机会。
        /// </summary>
        public bool TryConsumeEmergencyPurge(float hpBeforeDamage)
        {
            if (HasTriggeredEmergencyPurge) return false;
            if (EmergencyPurgeThreshold <= 0f || MaxHp <= EmergencyPurgeThreshold) return false;
            if (hpBeforeDamage <= EmergencyPurgeThreshold || CurrentHp > EmergencyPurgeThreshold) return false;

            CurrentHp = EmergencyPurgeThreshold;
            HasTriggeredEmergencyPurge = true;
            return true;
        }

        public void ApplyKnockback(float signedPushDelta, float laneLength)
        {
            // 防御塔免疫击退
        }
    }
}
