using System.Collections.Generic;
using ArknightsPlinko.Data;
using UnityEngine;

namespace ArknightsPlinko.Battle
{
    public sealed partial class BattleSimulation
    {
        private float TowerRange => _setup.towerRangeOverride > 0 ? _setup.towerRangeOverride : BaseTowerState.DefaultAttackRange;
        private float TowerDamage => _setup.towerDamageOverride > 0 ? _setup.towerDamageOverride : BaseTowerState.DefaultAttackDamage;
        private float TowerInterval => _setup.towerIntervalOverride > 0 ? _setup.towerIntervalOverride : BaseTowerState.DefaultAttackInterval;

        // Definitions are edited in place on a private match copy. Rebase only stored
        // state here. Already launched projectiles keep their complete launch snapshot.
        public void ApplyLiveTuning(MatchSetupSO previous)
        {
            if (previous == null || IsEnded) return;
            LeftBase.ApplyTuning(_setup.leftFaction.baseMaxHp, TowerRange, TowerDamage, TowerInterval);
            RightBase.ApplyTuning(_setup.rightFaction.baseMaxHp, TowerRange, TowerDamage, TowerInterval);
            ApplySideTuning(FactionSide.Left, previous.leftFaction, previous.rightFaction);
            ApplySideTuning(FactionSide.Right, previous.rightFaction, previous.leftFaction);
            LeftSkill.ApplyTuning(previous.leftFaction.factionSkill);
            RightSkill.ApplyTuning(previous.rightFaction.factionSkill);
        }

        private static float RebaseTimer(float time, float before, float after)
            => before == after || time <= 0f ? time : before > 0f ? time * (after / before) : 0f;

        private void ApplySideTuning(FactionSide side, FactionDefinitionSO oldTeam, FactionDefinitionSO oldEnemy)
        {
            var oldWine = oldTeam.factionSkill as InvitationSkillSO;
            var oldSea = oldTeam.factionSkill as SalviaSkillSO;
            var oldNeural = oldEnemy.factionSkill as SalviaSkillSO;
            var wine = Invitation(side);
            var sea = Salvia(side);
            var neural = Salvia(Other(side));

            if (sea != null && oldSea != null)
            {
                var wave = _neuralWaves[(int)side];
                wave.Elapsed = RebaseTimer(wave.Elapsed, oldSea.neuralWaveInterval, sea.neuralWaveInterval);
                wave.Remaining = RebaseTimer(wave.Remaining, oldSea.neuralWaveDuration, sea.neuralWaveDuration);
            }
            if (wine != null && oldWine != null && wine.releaseInterval != oldWine.releaseInterval)
            {
                // Quantity was decided at death. Only the delay to the next item changes.
                foreach (var release in _releases)
                    if (release.Parent.Side == side && release.Cue == EpisodeThreeCue.RelicBorn && release.At > _battleSeconds)
                        release.At = _battleSeconds + RebaseTimer((float)(release.At - _battleSeconds),
                            oldWine.releaseInterval, wine.releaseInterval);
            }
            foreach (var u in _units)
            {
                if (u.Side != side || !u.IsAlive) continue;
                var def = u.Definition;
                u.RebaseHealth(u.IsRelic ? def.maxHp + RelicHitBonus(side, def)
                    : def.maxHp * (u.IsEvolved ? sea.evolutionHp : 1f));
                if (!u.IsSummon && !u.IsMaritus)
                {
                    var oldDef = oldTeam.roster[def.tier - 1];
                    if (oldDef.attackInterval != def.attackInterval || oldDef.attackWindupRatio != def.attackWindupRatio)
                        u.RebaseAttack(CustomWindupResolver?.Invoke(def) ?? def.attackInterval * def.attackWindupRatio);
                }
                if (wine != null && oldWine != null)
                {
                    if (u.Ability == UnitAbility.Tanghuang)
                        u.ActionCountdown = RebaseTimer(u.ActionCountdown, oldWine.concealInterval, wine.concealInterval);
                    if (u.Ability == UnitAbility.Xinxing)
                    {
                        u.BladesRemaining = Mathf.Max(0, wine.blades - u.BladesSpent);
                        u.BladePower = 1f + wine.bladeAttackBonus;
                    }
                    u.ConcealRemaining = RebaseTimer(u.ConcealRemaining, oldWine.concealDuration, wine.concealDuration);
                    u.RevealDelay = RebaseTimer(u.RevealDelay, oldWine.stealthRevealSeconds, wine.stealthRevealSeconds);
                }
                if (sea != null && oldSea != null)
                {
                    if (u.IsMaritus)
                    {
                        u.ActionCountdown = u.MaritusPhaseTwo
                            ? RebaseTimer(u.ActionCountdown, oldSea.empowerInterval, sea.empowerInterval)
                            : RebaseTimer(u.ActionCountdown, oldSea.evolutionInterval, sea.evolutionInterval);
                        u.SummonCountdown = u.MaritusPhaseTwo
                            ? RebaseTimer(u.SummonCountdown, oldSea.linkedSummonInterval, sea.linkedSummonInterval)
                            : RebaseTimer(u.SummonCountdown, oldSea.summonInterval, sea.summonInterval);
                    }
                    if (u.IsSalviaTroop) u.RebaseSalviaPower(sea);
                }
                if (neural != null && oldNeural != null && u.NeuralLimit > 0f)
                {
                    float limit = def.tier == 4 ? neural.neuralBossLimit : neural.neuralLimit;
                    u.NeuralDamage = RebaseTimer(u.NeuralDamage, u.NeuralLimit, limit);
                    u.NeuralLimit = limit;
                    u.NeuralRecovery = RebaseTimer(u.NeuralRecovery, oldNeural.neuralRecovery, neural.neuralRecovery);
                    u.PalsyRemaining = RebaseTimer(u.PalsyRemaining, oldNeural.paralysisDuration, neural.paralysisDuration);
                    if (u.ParalysisStacks > 0)
                        u.ParalysisStacks = Mathf.Max(0, u.ParalysisStacks + neural.paralysisStacks - oldNeural.paralysisStacks);
                }
            }
        }
    }

    public sealed partial class BattleUnitState
    {
        internal void RebaseHealth(float newMax)
        {
            if (MaxHp == newMax) return;
            // An ember stores remaining hits in CurrentHp until it returns to its body.
            if (!IsEmber) CurrentHp = CurrentHp / MaxHp * newMax;
            MaxHp = newMax;
            if (IsRelic) CurrentHp = Mathf.Clamp(Mathf.RoundToInt(CurrentHp), 1f, newMax);
        }

        internal void RebaseAttack(float newWindup)
        {
            _defaultWindup = Mathf.Clamp(newWindup, .05f, Definition.attackInterval - .05f);
            if (Mode != AttackMode.Normal || SecondForm) return;
            float cooldown = Definition.attackInterval - _defaultWindup;
            if (Phase == UnitActionPhase.Windup) PhaseTimer *= _defaultWindup / WindupSeconds;
            if (IsCoolingDown) PhaseTimer *= cooldown / CooldownSeconds;
            WindupSeconds = _defaultWindup;
            CooldownSeconds = cooldown;
            // AttackWindupElapsed is real time for the two-second paralysis cutoff.
        }

        internal void RebaseSalviaPower(SalviaSkillSO rules)
        {
            if (ReleasedByBreeder) ReleaseSpeed = rules.releaseSpeedMultiplier;
            if (IsEvolved) EvolutionAttack = rules.evolutionAttack;
            AttackPerStack = rules.attackPerStack;
            if (_linkedPower == null || MaritusStacks <= rules.stackLimit) return;
            foreach (var source in new List<BattleUnitState>(_linkedPower.Keys))
                _linkedPower[source] = Mathf.Min(_linkedPower[source], rules.stackLimit);
            MaritusStacks = rules.stackLimit;
        }
    }
}
