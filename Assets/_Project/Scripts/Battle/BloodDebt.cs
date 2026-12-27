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
            if (u.LockedTargetIsBase || Mathf.Abs(EnemyBaseX(u.Side) - u.X) <= u.Reach ||
                NearOpponent(u, Family(u.Side).revealRange)) u.Revealed = true;
            u.Hidden = !u.Revealed;
        }

        private void BeginExecution(BattleUnitState unit)
        {
            foreach (var other in _units)
                if (other.IsCleaner && other.Side == unit.Side) other.ExecutionTime = 0;
            unit.CleanerReady = false;
            unit.ExecutionTime = Family(unit.Side).baseDurationSeconds;
            Skill(unit.Side).SetWindow(unit.ExecutionTime);
            _bus.Publish(new TerraEvent(TerraCue.Execution, unit.Side, unit.X, unit.VisualYOffset));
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

        // B_Attack hits on frames 19 and 28. Stay on the first victim while it
        // is valid. If it fell or escaped, the next claw can catch the next rank.
        private bool StrikeWolf(BattleUnitState wolf, bool second)
        {
            wolf.SecondStrike = false;
            var kind = second ? HitEffectKind.WolfSecond : HitEffectKind.ArtsBurst;
            if (wolf.LockedTargetIsBase)
            {
                ApplyHitToBase(wolf.Side == FactionSide.Left ? RightBase : LeftBase, wolf.Power, kind, wolf.Definition.unitId);
            }
            else
            {
                var target = FindAliveUnitById(wolf.LockedTargetUnitId);
                if (target == null || !CanSelect(wolf, target) || Mathf.Abs(target.X - wolf.X) > wolf.Reach + RangedImpactReachGrace)
                {
                    if (!TryAcquireTargetForWindup(wolf, out int next, out bool tower) || tower)
                    {
                        wolf.SecondStrike = !second;
                        return !second;
                    }
                    target = FindAliveUnitById(next);
                    if (!second) wolf.Relock(next);
                }
                ApplyHitToUnit(target, wolf.Power, 0f, kind, wolf.ForwardDirection, wolf.X, wolf.Definition.unitId);
            }
            if (second) _bus.Publish(new TerraEvent(TerraCue.WolfStrike, wolf.Side, wolf.X, wolf.VisualYOffset));
            wolf.SecondStrike = !second;
            return true;
        }
    }
}
