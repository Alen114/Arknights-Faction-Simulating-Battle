using ArknightsPlinko.Core;
using ArknightsPlinko.Data;
using UnityEngine;

namespace ArknightsPlinko.Battle
{
    public sealed partial class BattleUnitState
    {
        public bool IsRelic => Ability == UnitAbility.Relic;
        public int BladesRemaining { get; internal set; }
        public float ConcealRemaining { get; internal set; }
        internal float BladePower;
        internal int BladesSpent;

        internal void GainRelicHits(int bonus)
        {
            // An unlock grants exactly the extra hits even if a relic was already damaged.
            MaxHp += bonus;
            CurrentHp += bonus;
        }
    }

    public sealed partial class BattleSimulation
    {
        private int RelicHitBonus(FactionSide side, UnitDefinitionSO relic)
        {
            // Relic assets are all tier one. Identify the owning slot by its summon reference.
            int unlocked = Skill(side).RelicLevel - 4;
            for (int tier = 1; tier <= unlocked; tier++)
                if (Roster(side, tier).summon == relic)
                    return Invitation(side).extraHits[tier - 1];
            return 0;
        }

        private void UpgradeRelicDurability(FactionSide side)
        {
            var rules = Invitation(side);
            if (IsEnded || rules == null) return;
            int tier = Skill(side).RelicLevel - 4;
            if (tier < 1) return;
            var relic = Roster(side, tier).summon;
            foreach (var unit in _units)
                if (unit.Side == side && unit.IsAlive && unit.IsRelic && unit.Definition == relic)
                    unit.GainRelicHits(rules.extraHits[tier - 1]);
        }

        private void DropRelics(BattleUnitState unit)
        {
            int tier = unit.Definition.tier;
            var rules = Invitation(unit.Side);
            int count = rules.baseRelics[tier - 1];
            if (Skill(unit.Side).RelicLevel >= tier) count += rules.extraRelics[tier - 1];
            EnqueueRelease(unit, unit.Definition.summon, EpisodeThreeCue.RelicBorn, count + unit.BladesRemaining);
        }

        private void SpendBlade(BattleUnitState attacker)
        {
            attacker.BladesRemaining--;
            attacker.BladesSpent++;
            _bus.Publish(new EpisodeThreeEvent(EpisodeThreeCue.BladeSpend, attacker));
        }

        private void ConcealAllies(BattleUnitState caster)
        {
            var rules = Invitation(caster.Side);
            caster.ActionCountdown = rules.concealInterval;
            foreach (var ally in _units)
            {
                if (ally == caster || !ally.CanFight || ally.Side != caster.Side ||
                    Mathf.Abs(ally.X - caster.X) > rules.concealRadius + .00001f) continue;
                ally.ConcealRemaining = rules.concealDuration;
            }
            _bus.Publish(new EpisodeThreeEvent(EpisodeThreeCue.Conceal, caster));
        }

        private void AdvanceRelic(BattleUnitState relic, float dt)
        {
            var tower = relic.Side == FactionSide.Left ? RightBase : LeftBase;
            relic.Slide(tower.X, dt);
            if (relic.X != tower.X || !tower.IsAlive) return;
            // Remove first so the tower's emergency wave cannot score a second death.
            relic.RemoveImmediately();
            _bus.Publish(new EpisodeThreeEvent(EpisodeThreeCue.RelicImpact, relic));
            _bus.Publish(new UnitDiedEvent(relic.UnitId, relic.Side, relic.Definition));
            ApplyHitToBase(tower, Invitation(relic.Side).relicDamage, HitEffectKind.RelicImpact, relic.Definition.unitId);
        }
    }
}
