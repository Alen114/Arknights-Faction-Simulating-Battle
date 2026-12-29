using UnityEngine;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Battle
{
    // Presentation cues for actions that have no damage event (or land much later).
    public enum CombatAction { Windup, Launch, SummonBlades, Revive }

    public readonly struct CombatActionEvent
    {
        public readonly CombatAction Action;
        public readonly UnitDefinitionSO Definition;
        public readonly FactionSide Side;
        public readonly AttackMode Mode;
        public readonly bool SecondForm;
        public readonly bool Executing;
        public readonly bool PalsyPending;

        public CombatActionEvent(CombatAction action, BattleUnitState unit)
        {
            Action = action;
            Definition = unit.Definition;
            Side = unit.Side;
            Mode = unit.Mode;
            SecondForm = unit.SecondForm || unit.Kindled;
            Executing = unit.Executing && !unit.LockedTargetIsBase;
            PalsyPending = unit.ParalysisStacks > 0;
        }
    }

    public sealed partial class BattleSimulation
    {
        private FactionSkillController Skill(FactionSide side) => side == FactionSide.Left ? LeftSkill : RightSkill;
        private float EnemyBaseX(FactionSide side) => side == FactionSide.Left ? LaneLength : 0f;

        private void SummonDrone(FactionSide side, UnitDefinitionSO def)
        {
            if (def != null && def.ability == UnitAbility.SponsorDrone)
                AddSummon(side, def, side == FactionSide.Left ? 0f : LaneLength, 2.4f, null);
        }

        private void AddSummon(FactionSide side, UnitDefinitionSO def, float x, float y, BattleUnitState owner)
        {
            var summon = new BattleUnitState(_nextUnitId++, side, def, x, y, 0.1f) { Owner = owner };
            _units.Add(summon);
        }

        private void TickAbilities(float dt)
        {
            int count = _units.Count;
            for (int i = 0; i < count; i++)
            {
                BattleUnitState u = _units[i];
                if (!u.IsAlive || u.IsBlade || u.IsDrone || u.IsEmber) continue;
                // The targeting window runs from impact, including any time spent reviving.
                if (u.BloodBindRetargetDelay > 0f)
                    u.BloodBindRetargetDelay = Countdown(u.BloodBindRetargetDelay, dt);
                if (u.Reviving)
                {
                    if (!u.BladesReleased)
                    {
                        u.BladesReleased = true;
                        foreach (float distance in u.Knight.revivalBladeDistances)
                            ReleaseBlade(u, distance);
                    }
                    u.PhaseTimer += dt;
                    if (u.PhaseTimer >= u.RevivalDuration - 0.0001f)
                    {
                        u.Revive();
                        _bus.Publish(new CombatActionEvent(CombatAction.Revive, u));
                    }
                    continue;
                }

                if (u.RevivalProtectionRemaining > 0f)
                    u.RevivalProtectionRemaining = Countdown(u.RevivalProtectionRemaining, dt);
                u.Mark = Mathf.Max(0, u.Mark - dt);
                u.Stun = Countdown(u.Stun, dt);
                if (u.Bleed > 0f)
                {
                    // One hit per whole second crossed, including the final tick at expiry.
                    int before = Mathf.CeilToInt(u.Bleed - 0.0001f);
                    u.Bleed = Countdown(u.Bleed, dt);
                    int ticks = before - Mathf.CeilToInt(u.Bleed - 0.0001f);
                    for (int tick = 0; tick < ticks && u.CanFight; ++tick)
                        ApplyHitToUnit(u, u.BleedDamage, 0f, HitEffectKind.BloodBind, -u.ForwardDirection);
                    if (!u.CanFight) continue;
                }

                FactionSkillController skill = Skill(u.Side);
                u.AnimationSpeed = skill.AttackSpeed * (u.Enraged ? u.Skull.rageSpeed : 1f);
                u.RevealDelay = Mathf.Max(0, u.RevealDelay - dt);
                bool concealed = skill.IsStealthActive || u.ConcealRemaining > 0f;
                if (concealed && !u.IsRelic && (NearOpponent(u, skill.RevealRange) ||
                    Mathf.Abs(EnemyBaseX(u.Side) - u.X) <= u.Reach || u.LockedTargetIsBase))
                    u.RevealDelay = skill.RevealSeconds;
                u.Hidden = concealed && u.RevealDelay <= 0f;

                if (u.IsCleaner) UpdateCleaner(u, dt);
                if (u.Frightened || u.MenaceSlow > 0)
                    u.AnimationSpeed *= 1f - Mathf.Max(u.Frightened ? u.FearSlow : 0, u.MenaceSlow);
                if (!u.IsKnight) continue;
                if (u.BindCooldown > 0f) u.BindCooldown = Countdown(u.BindCooldown, dt);
                if (u.SecondForm && u.Heals < u.Knight.maxHeals && (u.BladeCooldown -= dt) <= 0)
                {
                    u.BladeCooldown = u.Knight.bladeInterval;
                    ReleaseBlade(u, u.Knight.bladeDistance);
                }
            }
            for (int i = 0; i < count; ++i)
            {
                BattleUnitState u = _units[i];
                if (!u.CanFight) continue;
                if (u.IsDrone) TickDrone(u, dt);
                if (u.IsBlade) TickBlade(u, dt);
            }
        }

        private static float Countdown(float remaining, float dt)
        {
            return remaining <= dt + 0.0001f ? 0f : remaining - dt;
        }

        private bool NearOpponent(BattleUnitState unit, float distance)
        {
            foreach (BattleUnitState other in _units)
                if (other.Side != unit.Side && other.CanFight && !other.IsEmber && (!other.IsSummon || other.IsCleaner) &&
                    Mathf.Abs(other.X - unit.X) <= distance) return true;
            return false;
        }

        private void ReleaseBlade(BattleUnitState owner, float distance)
        {
            UnitDefinitionSO def = owner.Definition.summon;
            if (def == null || def.ability != UnitAbility.BloodBlade) return;
            float x = Mathf.Clamp(owner.X + distance * owner.ForwardDirection, 0, LaneLength);
            AddSummon(owner.Side, def, x, 0.2f, owner);
            _bus.Publish(new CombatActionEvent(CombatAction.SummonBlades, owner));
        }

        private void TickBlade(BattleUnitState blade, float dt)
        {
            BattleUnitState owner = blade.Owner;
            if (owner == null || !owner.IsAlive)
            {
                blade.RemoveImmediately();
                return;
            }
            blade.Slide(owner.X, dt);
            if (Mathf.Abs(blade.X - owner.X) > 0.1f) return;
            blade.Absorbed = true;
            blade.RemoveImmediately();
            if (owner.Reviving)
            {
                owner.ReturnedBlades++;
                return;
            }
            if (owner.Heals >= owner.Knight.maxHeals) return;
            float hp = owner.ApplyHeal(owner.Knight.bladeHeal);
            if (hp <= 0) return;
            owner.Heals++;
            _bus.Publish(new UnitHealedEvent(owner.UnitId, owner.Side, hp, owner.X, owner.VisualYOffset));
        }

        // No global aerial targeting rule. Only the selected ally may strike this low, stationary drone.
        private void TickDrone(BattleUnitState drone, float dt)
        {
            if (drone.ShotInFlight) return;
            if (drone.ShooterId != 0)
            {
                BattleUnitState assigned = FindAliveUnitById(drone.ShooterId);
                if (assigned != null && assigned.CanFight && assigned.Stun <= 0f &&
                    assigned.LockedTargetUnitId == drone.UnitId) return;
                drone.ShooterId = 0;
            }

            BattleUnitState front = null;
            foreach (BattleUnitState ally in _units)
                if (ally.Side == drone.Side && !ally.IsSummon && ally.CanFight &&
                    (front == null || (ally.X - front.X) * drone.ForwardDirection > 0)) front = ally;
            if (front == null) return;

            float dest = Mathf.Clamp(front.X + drone.ForwardDirection, 0, LaneLength);
            bool inBattle = NearOpponent(front, 8f) || Mathf.Abs(EnemyBaseX(front.Side) - front.X) <= 8f;
            if (!drone.Hovering || Mathf.Abs(dest - drone.X) > 1.25f)
            {
                drone.Slide(dest, dt);
                drone.Hovering = inBattle && Mathf.Abs(drone.X - dest) < 0.05f;
            }
            drone.VisualYOffset = Mathf.MoveTowards(drone.VisualYOffset, drone.Hovering ? 0.8f : 2.4f, dt * 5f);
            if (!drone.Hovering || drone.VisualYOffset > 0.81f) return;

            BattleUnitState shooter = null;
            int priority = 3;
            foreach (BattleUnitState ally in _units)
            {
                if (ally.Side != drone.Side || !ally.CanFight || ally.IsSummon || ally.Stun > 0 || ally.PalsyRemaining > 0 ||
                    ally.Phase == UnitActionPhase.Windup || ally.Power < drone.CurrentHp) continue;
                if (ally.IsCoolingDown && ally.PhaseTimer + dt * ally.AnimationSpeed < ally.CooldownSeconds) continue;
                float distance = (drone.X - ally.X) * ally.ForwardDirection;
                if (distance < -0.3f || distance > ally.Reach) continue;
                int rank = ally.Definition.archetype == UnitArchetype.Ranged ? 0 :
                    ally.Definition.archetype == UnitArchetype.Boss ? 2 : 1;
                if (rank >= priority) continue;
                shooter = ally;
                priority = rank;
            }
            if (shooter == null)
            {
                if ((front.X - drone.X) * drone.ForwardDirection > 0.3f) drone.Hovering = false;
                return;
            }
            // Reserve one shooter while the other troops keep fighting.
            drone.ShooterId = shooter.UnitId;
            StartWindup(shooter, AttackMode.Sponsor, drone.UnitId, false);
        }

        private bool StrikeSponsor(BattleUnitState unit)
        {
            BattleUnitState drone = FindAliveUnitById(unit.LockedTargetUnitId);
            if (drone == null || drone.ShooterId != unit.UnitId) return false;
            if (unit.Definition.archetype == UnitArchetype.Ranged || unit.SecondForm)
            {
                drone.ShotInFlight = true;
                SpawnUnitProjectile(unit, drone.X, drone.VisualYOffset, unit.Power, drone.UnitId, false);
            }
            else FinishSponsor(drone);
            unit.ClearTargetLock();
            return true;
        }

        private void FinishSponsor(BattleUnitState drone)
        {
            if (drone == null || !drone.IsDrone || !drone.IsAlive) return;
            ApplyHitToUnit(drone, drone.CurrentHp, 0f, HitEffectKind.SponsorDrone, drone.ForwardDirection);
            Skill(drone.Side).ReceiveSponsorship();
        }

        private void StartWindup(BattleUnitState unit, AttackMode mode, int id, bool tower)
        {
            unit.PrepareAttack(mode, id, tower);
            if (unit.IsCleaner && !tower && unit.Executing)
                unit.CooldownSecondsForExecution(Family(unit.Side).executionInterval);
            _bus.Publish(new CombatActionEvent(CombatAction.Windup, unit));
        }

        private static bool IsBloodBindTarget(BattleUnitState caster, BattleUnitState target)
        {
            return target != null && target.Side != caster.Side && target.Targetable && !target.IsInvincible && !target.IsSummon &&
                   (target.Definition.tier == 3 || target.Definition.tier == 4) &&
                   Mathf.Abs(target.X - caster.X) <= caster.Knight.bindRange;
        }

        private bool BloodBindPending(int targetId)
        {
            // Derive reservations from live windups so an interrupted cast releases its target.
            foreach (BattleUnitState caster in _units)
                if (caster.Phase == UnitActionPhase.Windup && caster.Mode == AttackMode.BloodBind &&
                    caster.LockedTargetUnitId == targetId) return true;
            return false;
        }

        private bool TryStartAttack(BattleUnitState unit)
        {
            if (IsTerraMatch && StartTerraSkill(unit)) return true;
            if (unit.IsKnight && unit.BindCooldown <= 0)
            {
                BattleUnitState target = null;
                foreach (BattleUnitState other in _units)
                    if (IsBloodBindTarget(unit, other) && other.BloodBindRetargetDelay <= 0f &&
                        (target == null || other.Power > target.Power) && !BloodBindPending(other.UnitId))
                        target = other;
                if (target != null)
                {
                    StartWindup(unit, AttackMode.BloodBind, target.UnitId, false);
                    return true;
                }
            }
            if (!TryAcquireTargetForWindup(unit, out int id, out bool tower)) return false;
            AttackMode mode = unit.SecondForm ? AttackMode.BloodShot : AttackMode.Normal;
            if (unit.IsSkull)
            {
                float x = tower ? EnemyBaseX(unit.Side) : FindAliveUnitById(id).X;
                unit.CloseCombat = Mathf.Abs(x - unit.X) <= (unit.CloseCombat ? unit.Skull.meleeExitRange : unit.Skull.meleeEnterRange);
                mode = unit.CloseCombat ? AttackMode.Slam : AttackMode.Grenade;
            }
            if (unit.IsCleaner && !tower && unit.CleanerReady) BeginExecution(unit);
            if (unit.Executing && !tower) id = ExecutionTarget(unit)?.UnitId ?? id;
            if (unit.Ability == UnitAbility.Eblana && !tower)
            {
                float targetX = FindAliveUnitById(id).X;
                float reach = Fire(unit.Side).spearReach;
                if (_setup.meleeHitsAllInReach ? InMeleeReach(unit, targetX, reach) : Mathf.Abs(targetX - unit.X) <= reach)
                    mode = AttackMode.LeaderMelee;
            }
            if (unit.Ability == UnitAbility.FamilyCar && !tower) unit.CarEngaged = true;
            // Proximity selects an animation, never a privileged victim for a sweep.
            if (_setup.meleeHitsAllInReach && !UsesProjectile(unit, mode)) id = 0;
            StartWindup(unit, mode, id, tower);
            return true;
        }

        private bool CastBloodBind(BattleUnitState caster)
        {
            BattleUnitState target = FindAliveUnitById(caster.LockedTargetUnitId);
            if (!IsBloodBindTarget(caster, target)) return false;
            caster.BindCooldown = caster.Knight.bindCooldown;
            caster.ClearTargetLock();
            target.Stun = target.Bleed = caster.Knight.bindSeconds;
            target.BleedDamage = caster.Knight.bindDamagePerSecond;
            target.BloodBindRetargetDelay = caster.Knight.bindRetargetSeconds;
            return true;
        }
    }
}
