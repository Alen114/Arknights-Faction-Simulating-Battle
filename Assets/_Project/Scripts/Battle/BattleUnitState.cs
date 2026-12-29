using UnityEngine;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Battle
{
    public enum UnitActionPhase
    {
        Move = 0,
        Windup = 1,
        Cooldown = 2,
        Dead = 3,
        Reviving = 4,
        InterruptedCooldown = 5
    }

    public sealed partial class BattleUnitState : IDamageable
    {
        public int UnitId { get; }
        public FactionSide Side { get; }
        public UnitDefinitionSO Definition { get; }
        public float X { get; private set; }
        public float VisualYOffset { get; internal set; }
        public float MaxHp { get; private set; }
        public float CurrentHp { get; private set; }
        public float MaxShield { get; private set; }
        public float CurrentShield { get; private set; }
        public UnitActionPhase Phase { get; private set; } = UnitActionPhase.Move;
        public float PhaseTimer { get; internal set; }
        public float WindupSeconds { get; private set; }
        public float CooldownSeconds { get; private set; }
        internal bool IsCoolingDown => Phase == UnitActionPhase.Cooldown || Phase == UnitActionPhase.InterruptedCooldown;
        public int AttackCycleId { get; private set; }
        public int LockedTargetUnitId { get; private set; }
        public bool LockedTargetIsBase { get; private set; }
        public float DeathElapsed { get; private set; }
        public bool IsAlive => Phase != UnitActionPhase.Dead;
        public int ForwardDirection => Side == FactionSide.Left ? 1 : -1;
        internal float PreviousX, WalkTime;
        internal readonly ModelContact Contact;

        internal int ContactFrame()
        {
            bool walk = Phase == UnitActionPhase.Move || IsRelic;
            float time = walk ? WalkTime : Phase == UnitActionPhase.Windup ? PhaseTimer :
                Phase == UnitActionPhase.InterruptedCooldown ? 0f : WindupSeconds + PhaseTimer;
            return Contact.Frame(walk, time);
        }

        public BattleUnitState(int unitId, FactionSide side, UnitDefinitionSO definition, float startX, float visualYOffset, float windupSeconds)
        {
            UnitId = unitId;
            Side = side;
            Definition = definition;
            if (IsSkull) Skull = definition.skullSettings != null ? definition.skullSettings.values : new SkullParameters();
            if (IsKnight)
            {
                Knight = definition.bloodKnightSettings != null ? definition.bloodKnightSettings.values : new BloodKnightParameters();
                BindCooldown = Knight.bindInitialCooldown;
                BladeCooldown = Knight.bladeInterval;
            }
            Contact = definition.Contact;
            X = PreviousX = startX;
            VisualYOffset = visualYOffset;
            MaxHp = definition.maxHp;
            CurrentHp = definition.maxHp;
            MaxShield = Mathf.Max(0f, definition.initialShield);
            CurrentShield = MaxShield;

            float clampedWindup = Mathf.Clamp(windupSeconds, 0.05f, Mathf.Max(0.05f, definition.attackInterval - 0.05f));
            _defaultWindup = WindupSeconds = clampedWindup;
            CooldownSeconds = Mathf.Max(0.05f, definition.attackInterval - clampedWindup);
        }

        public void MoveForward(float speedMultiplier, float dt, float laneLength)
        {
            if (!CanFight) return;
            Phase = UnitActionPhase.Move;
            LockedTargetUnitId = 0;
            LockedTargetIsBase = false;
            X = Mathf.Clamp(X + ForwardDirection * Definition.moveSpeed * speedMultiplier * dt, 0f, laneLength);
        }

        public void BeginWindup(int lockedTargetUnitId = 0, bool lockedTargetIsBase = false)
        {
            if (!CanFight) return;
            Phase = UnitActionPhase.Windup;
            AttackWindupElapsed = 0f;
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

        internal void Relock(int targetUnitId)
        {
            LockedTargetUnitId = targetUnitId;
            LockedTargetIsBase = false;
        }

        public void ResetToMoveAfterWhiff()
        {
            if (!CanFight) return;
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
            // A short attack cycle may finish before the interruption pose releases.
            if (Phase == UnitActionPhase.InterruptedCooldown && PalsyRemaining > 0f)
            {
                PhaseTimer = Mathf.Min(PhaseTimer, CooldownSeconds);
                return false;
            }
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

        public DamageResult ApplyDamage(float rawDamage) => ResolveDamage(rawDamage, false);

        internal DamageResult ResolveDamage(float rawDamage, bool lifeLoss)
        {
            if (!CanFight || IsInvincible || rawDamage <= 0f)
            {
                return new DamageResult(0f, 0f, false);
            }

            float shieldAbsorbed = lifeLoss ? 0f : Mathf.Min(CurrentShield, rawDamage);
            CurrentShield -= shieldAbsorbed;
            float remaining = rawDamage - shieldAbsorbed;

            float hpLoss = Mathf.Min(CurrentHp, remaining);
            CurrentHp -= hpLoss;
            if (Ability == UnitAbility.Zaaro) LostLife += hpLoss;
            if (IsSkull && CurrentHp <= MaxHp * Skull.rageHpFraction) Enraged = true;
            if (CurrentHp <= 0f && IsKnight && !SecondForm)
            {
                Phase = UnitActionPhase.Reviving;
                PhaseTimer = 0f;
                ClearTargetLock();
                Hidden = false;
                Stun = Mark = Bleed = 0f;
                return new DamageResult(hpLoss, shieldAbsorbed, false);
            }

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
            if (!CanFight || IsInvincible) return;
            float effective = signedPushDelta * (1f - Mathf.Clamp01(Definition.knockbackResist));
            X = Mathf.Clamp(X + effective, 0f, laneLength);
        }

        public float ApplyHeal(float healAmount)
        {
            if (IsEmber || IsRelic || !CanFight || healAmount <= 0f || CurrentHp >= MaxHp) return 0f;
            float before = CurrentHp;
            CurrentHp = Mathf.Min(MaxHp, CurrentHp + healAmount);
            return CurrentHp - before;
        }
    }
}
