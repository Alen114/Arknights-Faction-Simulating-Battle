using UnityEngine;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Battle
{
    public sealed partial class BattleSimulation
    {
        private void CallCleaner(FactionSide side)
        {
            var rules = Family(side);
            int count = 0;
            BattleUnitState front = null;
            foreach (var unit in _units)
                if (unit.Side == side && unit.IsCleaner && unit.CanFight)
                {
                    ++count;
                    if (front == null || (unit.X - front.X) * unit.ForwardDirection > 0) front = unit;
                }
            if (count >= rules.cleanerLimit && front != null)
            {
                front.CleanerReady = true;
                return;
            }
            var summoned = AddAt(side, rules.cleaner, side == FactionSide.Left ? .25f : LaneLength - .25f, 0);
            _bus.Publish(new TerraEvent(TerraCue.Cleaner, side, summoned.X));
        }

        private void UpdateCleaner(BattleUnitState u, float dt)
        {
            u.ExecutionTime = Countdown(u.ExecutionTime, dt);
            var rules = Family(u.Side);
            bool lit = u.InHostileFire || u.LockedTargetIsBase || Mathf.Abs(EnemyBaseX(u.Side) - u.X) <= u.Reach ||
                NearOpponent(u, rules.revealRange);
            if (lit) u.RevealDelay = rules.restoreDelay;
            u.Hidden = !lit && u.RevealDelay <= .0001f;
        }

        private void BeginExecution(BattleUnitState unit)
        {
            // The next paid cleaner waits instead of cutting short another one's window.
            if (Skill(unit.Side).IsActive) return;
            unit.CleanerReady = false;
            unit.ExecutionTime = Family(unit.Side).baseDurationSeconds;
            Skill(unit.Side).SetWindow(unit.ExecutionTime);
            _bus.Publish(new TerraEvent(TerraCue.Execution, unit.Side, unit.X, unit.VisualYOffset));
        }

        private static int ExecutionPriority(BattleUnitState unit)
        {
            if (unit.IsEmber) return 0;
            if (unit.Frightened) return 6;
            if (unit.Ability == UnitAbility.Eblana) return 5;
            if (unit.Ability == UnitAbility.Igniter) return 4;
            return Mathf.Min(3, unit.Definition.tier);
        }

        private BattleUnitState ExecutionTarget(BattleUnitState cleaner)
        {
            BattleUnitState best = null;
            foreach (var enemy in _units)
            {
                if (enemy.Side == cleaner.Side || !enemy.Targetable || enemy.IsInvincible) continue;
                float dist = (enemy.X - cleaner.X) * cleaner.ForwardDirection;
                if (dist < -MeleeBackDetectMargin || dist > cleaner.Reach) continue;
                int rank = ExecutionPriority(enemy);
                if (best == null || rank > ExecutionPriority(best) ||
                    (rank == ExecutionPriority(best) && enemy.CurrentHp < best.CurrentHp))
                    best = enemy;
            }
            return best;
        }

        private float FamilySupport(BattleUnitState attacker)
        {
            if (attacker.Ability != UnitAbility.FamilySoldier && attacker.Ability != UnitAbility.FamilyCaster &&
                attacker.Ability != UnitAbility.FamilyCar) return 1f;
            return Skill(attacker.Side).IsActive ? 1f + Family(attacker.Side).familyAttackBonus : 1f;
        }

        private bool CastTerror(BattleUnitState caster)
        {
            var f = Family(caster.Side);
            int count = 0;
            for (; count < f.terrorTargets; ++count)
            {
                var target = SkillTarget(caster, f.terrorRange, false);
                if (target == null) break;
                target.FearCaster = caster;
                target.FearStart = caster.LostLife;
                target.FearSlow = f.attackSlow;
                target.FearIndex = 0;
                target.FearTime = 0;
            }
            if (count == 0) return false;
            caster.CastDelay = f.terrorCooldown;
            _bus.Publish(new TerraEvent(TerraCue.FearCage, caster.Side, caster.X, caster.VisualYOffset));
            return true;
        }

        private void TickFear(BattleUnitState target, float dt)
        {
            var boss = target.FearCaster;
            var rules = Family(boss.Side);
            if (!boss.CanFight || boss.LostLife - target.FearStart >= rules.breakDamage)
            {
                target.FearCaster = null;
                return;
            }
            target.FearTime += dt;
            if (target.FearTime < 1f - .0001f) return;
            target.FearTime -= 1;
            ApplyHitToUnit(target, rules.fearLoss[target.FearIndex++], 0f, HitEffectKind.Terror,
                boss.ForwardDirection, null, boss.Definition.unitId);
            if (target.FearIndex >= rules.fearLoss.Length || !target.CanFight) target.FearCaster = null;
        }

        private void UpdateMenace()
        {
            foreach (var unit in _units) unit.MenaceSlow = 0;
            foreach (var wolf in _units)
            {
                if (wolf.Ability != UnitAbility.Zaaro || !wolf.CanFight) continue;
                var rules = Family(wolf.Side);
                if (wolf.CurrentHp <= wolf.MaxHp * rules.menaceAt) wolf.MenaceRadius = rules.menaceRadius;
                if (!wolf.Menacing) continue;
                foreach (var target in _units)
                {
                    if (target.Side == wolf.Side || !target.CanFight || target.IsEmber || target.IsBlade || target.IsDrone ||
                        Mathf.Abs(target.X - wolf.X) > wolf.MenaceRadius) continue;
                    target.MenaceSlow = Mathf.Max(target.MenaceSlow, rules.menaceSlow);
                }
            }
        }

        // B_Attack hits on frames 19 and 28. Each claw samples the lane independently.
        private bool StrikeWolf(BattleUnitState wolf, bool second)
        {
            // Even a missed opening swing can connect on the follow-through.
            wolf.SecondStrike = !second;
            var kind = second ? HitEffectKind.WolfSecond : HitEffectKind.ArtsBurst;
            bool hitTower = wolf.LockedTargetIsBase &&
                Mathf.Abs(EnemyBaseX(wolf.Side) - wolf.X) <= wolf.Reach + RangedImpactReachGrace;
            if (_setup.meleeHitsAllInReach)
            {
                wolf.ClearTargetLock();
                CollectMeleeSweep(wolf, wolf.Reach, _area);
                foreach (var victim in _area)
                    ApplyHitToUnit(victim, wolf.Power, 0f, kind, wolf.ForwardDirection, wolf.X, wolf.Definition.unitId);

                // Defenders absorb the swing. A later claw can reach an undefended tower.
                hitTower = _area.Count == 0;
                if (hitTower && !InMeleeReach(wolf, EnemyBaseX(wolf.Side), wolf.Reach)) return !second;
            }
            else if (!hitTower)
            {
                var target = FindAliveUnitById(wolf.LockedTargetUnitId);
                if (target == null || !target.Targetable || Mathf.Abs(target.X - wolf.X) > wolf.Reach + RangedImpactReachGrace)
                {
                    if (!TryAcquireTargetForWindup(wolf, out int next, out hitTower)) return !second;
                    target = hitTower ? null : FindAliveUnitById(next);
                    if (!second && !hitTower) wolf.Relock(next);
                }
                if (target != null) SweepClaw(wolf, target, kind);
            }
            if (hitTower)
                ApplyHitToBase(wolf.Side == FactionSide.Left ? RightBase : LeftBase, wolf.Power, kind, wolf.Definition.unitId);
            if (second) _bus.Publish(new TerraEvent(TerraCue.WolfStrike, wolf.Side, wolf.X, wolf.VisualYOffset));
            return true;
        }

        // Sample neighbours before any death or ember transition. Only the locked
        // target may use the extra reach allowed during the attack windup.
        private void SweepClaw(BattleUnitState wolf, BattleUnitState primary, HitEffectKind kind)
        {
            var rules = Family(wolf.Side);
            float center = primary.X;
            _area.Clear();
            if (rules.clawRadius > 0 && rules.clawSplashMultiplier > 0)
            {
                foreach (var enemy in _units)
                {
                    if (enemy == primary || enemy.Side == wolf.Side || !enemy.Targetable || enemy.IsInvincible) continue;
                    float ahead = (enemy.X - wolf.X) * wolf.ForwardDirection;
                    if (ahead >= 0 && ahead <= wolf.Reach && Mathf.Abs(enemy.X - center) <= rules.clawRadius)
                        _area.Add(enemy);
                }
            }
            int count = _area.Count;
            if (!rules.clawHitsAll)
            {
                _area.Sort((a, b) =>
                {
                    int distance = Mathf.Abs(a.X - center).CompareTo(Mathf.Abs(b.X - center));
                    return distance != 0 ? distance : a.UnitId.CompareTo(b.UnitId);
                });
                count = Mathf.Min(count, wolf.Definition.maxTargets - 1);
            }
            ApplyHitToUnit(primary, wolf.Power, 0f, kind, wolf.ForwardDirection, wolf.X, wolf.Definition.unitId);
            float splash = wolf.Power * rules.clawSplashMultiplier;
            for (int i = 0; i < count; i++)
                ApplyHitToUnit(_area[i], splash, 0f, kind, wolf.ForwardDirection, wolf.X, wolf.Definition.unitId);
        }
    }
}
