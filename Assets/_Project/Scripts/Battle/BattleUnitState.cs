using UnityEngine;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Battle
{
    public enum UnitActionPhase
    {
        Move = 0,
        Windup = 1,
        Cooldown = 2,
        Dead = 3
    }

    public sealed class BattleUnitState : IDamageable
    {
        public int UnitId { get; }
        public FactionSide Side { get; }
        public UnitDefinitionSO Definition { get; }
        public float X { get; private set; }
        public float VisualYOffset { get; }
        public float MaxHp { get; }
        public float CurrentHp { get; private set; }
        public float MaxShield { get; }
        public float CurrentShield { get; private set; }
        public UnitActionPhase Phase { get; private set; } = UnitActionPhase.Move;
        public float PhaseTimer { get; private set; }
        public float WindupSeconds { get; }
        public float CooldownSeconds { get; }
        public int AttackCycleId { get; private set; }
        public int LockedTargetUnitId { get; private set; }
        public bool LockedTargetIsBase { get; private set; }
        public float DeathElapsed { get; private set; }
        public bool IsAlive => Phase != UnitActionPhase.Dead && CurrentHp > 0f;
        public int ForwardDirection => Side == FactionSide.Left ? 1 : -1;

        public BattleUnitState(int unitId, FactionSide side, UnitDefinitionSO definition, float startX, float visualYOffset, float windupSeconds)
        {
            UnitId = unitId;
            Side = side;
            Definition = definition;
            X = startX;
            VisualYOffset = visualYOffset;
            MaxHp = definition.maxHp;
            CurrentHp = definition.maxHp;
            MaxShield = Mathf.Max(0f, definition.initialShield);
            CurrentShield = MaxShield;

            float clampedWindup = Mathf.Clamp(windupSeconds, 0.05f, Mathf.Max(0.05f, definition.attackInterval - 0.05f));
            WindupSeconds = clampedWindup;
            CooldownSeconds = Mathf.Max(0.05f, definition.attackInterval - clampedWindup);
        }

        public void MoveForward(float speedMultiplier, float dt, float laneLength)
        {
            if (!IsAlive) return;
            Phase = UnitActionPhase.Move;
            LockedTargetUnitId = 0;
            LockedTargetIsBase = false;
            X = Mathf.Clamp(X + ForwardDirection * Definition.moveSpeed * speedMultiplier * dt, 0f, laneLength);
        }

        public void BeginWindup(int lockedTargetUnitId = 0, bool lockedTargetIsBase = false)
        {
            if (!IsAlive) return;
            Phase = UnitActionPhase.Windup;
            PhaseTimer = 0f;
            LockedTargetUnitId = lockedTargetUnitId;
            LockedTargetIsBase = lockedTargetIsBase;
            AttackCycleId++;
        }

        public void ClearTargetLock()
        {
            LockedTargetUnitId = 0;
            LockedTargetIsBase = false;
        }

        public void ResetToMoveAfterWhiff()
        {
            if (!IsAlive) return;
            Phase = UnitActionPhase.Move;
            PhaseTimer = 0f;
            LockedTargetUnitId = 0;
            LockedTargetIsBase = false;
        }

        public bool AdvanceWindup(float dt)
        {
            PhaseTimer += dt;
            if (PhaseTimer >= WindupSeconds)
            {
                Phase = UnitActionPhase.Cooldown;
                PhaseTimer = 0f;
                return true;
            }
            return false;
        }

        public bool AdvanceCooldown(float dt)
        {
            PhaseTimer += dt;
            if (PhaseTimer >= CooldownSeconds)
            {
                PhaseTimer = 0f;
                return true;
            }
            return false;
        }

        public void AdvanceDeath(float dt)
        {
            DeathElapsed += dt;
        }

        public DamageResult ApplyDamage(float rawDamage)
        {
            if (!IsAlive || rawDamage <= 0f)
            {
                return new DamageResult(0f, 0f, false);
            }

            float shieldAbsorbed = Mathf.Min(CurrentShield, rawDamage);
            CurrentShield -= shieldAbsorbed;
            float remaining = rawDamage - shieldAbsorbed;

            float hpLoss = Mathf.Min(CurrentHp, remaining);
            CurrentHp -= hpLoss;

            bool killed = CurrentHp <= 0f;
            if (killed)
            {
                CurrentHp = 0f;
                Phase = UnitActionPhase.Dead;
                DeathElapsed = 0f;
            }

            return new DamageResult(hpLoss, shieldAbsorbed, killed);
        }

        public void ApplyKnockback(float signedPushDelta, float laneLength)
        {
            if (!IsAlive) return;
            float effective = signedPushDelta * (1f - Mathf.Clamp01(Definition.knockbackResist));
            X = Mathf.Clamp(X + effective, 0f, laneLength);
        }

        public float ApplyHeal(float healAmount)
        {
            if (!IsAlive || healAmount <= 0f || CurrentHp >= MaxHp) return 0f;
            float before = CurrentHp;
            CurrentHp = Mathf.Min(MaxHp, CurrentHp + healAmount);
            return CurrentHp - before;
        }
    }
}
