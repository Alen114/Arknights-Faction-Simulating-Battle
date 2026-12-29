using ArknightsPlinko.Data;
using UnityEngine;

namespace ArknightsPlinko.Battle
{
    public enum AttackMode { Normal, Grenade, Slam, BloodBind, BloodShot, Sponsor, Dominion, Sacrifice, Terror, LeaderMelee, Kindle }

    public sealed partial class BattleUnitState
    {
        private float _defaultWindup;
        internal readonly SkullParameters Skull;
        internal readonly BloodKnightParameters Knight;
        internal float MarkMultiplier = 1f;
        internal float BleedDamage;
        public float RevivalDuration => IsKnight ? Knight.reviveDelay : 0f;
        public bool IsSkull => Definition.ability == UnitAbility.Skullshatterer;
        public bool IsKnight => Definition.ability == UnitAbility.BloodKnight;
        public bool IsDrone => Definition.ability == UnitAbility.SponsorDrone;
        public bool IsBlade => Definition.ability == UnitAbility.BloodBlade;
        public bool IsSummon => IsBlade || IsDrone || IsCleaner || IsRelic;
        public bool Reviving => Phase == UnitActionPhase.Reviving;
        public bool CanFight => IsAlive && !Reviving && !IsMaritus;
        public bool Targetable => CanFight && !IsDrone && !Hidden;
        public bool Enraged { get; private set; }
        public bool SecondForm { get; private set; }
        internal float RevivalProtectionRemaining;
        public bool IsInvincible => CanFight && RevivalProtectionRemaining > 0f;
        public bool Hidden { get; internal set; }
        public bool Hovering { get; internal set; }
        public float Mark { get; internal set; }
        public float Stun { get; internal set; }
        public float Bleed { get; internal set; }
        public float AnimationSpeed { get; internal set; } = 1f;
        public AttackMode Mode { get; private set; }
        public int ReturnedBlades { get; internal set; }
        public float RevivalFraction => IsKnight ? Mathf.Min(1f, Knight.reviveHpFraction + Knight.returnedBladeFraction * ReturnedBlades) : 0f;
        public float Reach => IsSkull ? Skull.grenadeRange : SecondForm ? Knight.secondRange : Definition.AttackReach;
        public float Power => SecondForm ? Knight.secondDamage : Definition.attackDamage *
            (Enraged ? Skull.rageAttack : Kindled ? EmpoweredAttack : CombatPowerFactor);
        internal float RevealDelay, BloodBindRetargetDelay;
        internal float BindCooldown, BladeCooldown;
        internal int Heals, ShooterId;
        internal bool BladesReleased, ShotInFlight, CloseCombat;
        public BattleUnitState Owner { get; internal set; }
        public bool Absorbed { get; internal set; }

        internal void Slide(float x, float dt)
        {
            X = Mathf.MoveTowards(X, x, Definition.moveSpeed * dt);
        }

        internal void Revive()
        {
            SecondForm = true;
            RevivalProtectionRemaining = Knight.protectionSeconds;
            Phase = UnitActionPhase.Move;
            CurrentHp = MaxHp * RevivalFraction;
            BindCooldown = 0f;
            ResetToMoveAfterWhiff();
        }

        internal DamageResult RemoveImmediately()
        {
            float hp = CurrentHp, shield = CurrentShield;
            CurrentHp = CurrentShield = DeathElapsed = 0f;
            Phase = UnitActionPhase.Dead;
            return new DamageResult(hp, shield, true);
        }

        internal void PrepareAttack(AttackMode mode, int targetId, bool targetBase)
        {
            Mode = mode;
            float interval = SecondForm ? Knight.secondInterval : Definition.attackInterval;
            float windup = _defaultWindup;
            // Impact offsets measured in the supplied Spine 3.8 clips, adjusted for playback rate.
            switch (mode)
            {
                case AttackMode.Dominion: windup = 26f / 30; break;
                case AttackMode.Sacrifice: windup = 22f / 30; break;
                case AttackMode.LeaderMelee: windup = (Kindled ? 15f : 29f) / 30; break;
                case AttackMode.Kindle: windup = (276 - KindleStartFrame) / 30f; break;
                case AttackMode.Terror: windup = 11f / 30; break;
                case AttackMode.Grenade: interval = Skull.grenadeInterval; break;
                case AttackMode.Slam: windup = 1.766667f / 1.2f; break;
                case AttackMode.BloodBind: interval = Knight.bindInterval; windup = Knight.bindWindup; break;
                case AttackMode.BloodShot: windup = 1.466667f / 1.15f; break;
            }
            WindupSeconds = Mathf.Clamp(windup, 0.05f, interval - 0.05f);
            CooldownSeconds = interval - WindupSeconds;
            BeginWindup(targetId, targetBase);
        }
    }
}
