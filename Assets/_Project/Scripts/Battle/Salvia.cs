using System.Collections.Generic;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;
using UnityEngine;

namespace ArknightsPlinko.Battle
{
    // One live window per faction, shared by existing troops and every later spawn.
    internal sealed class NeuralWaveState
    {
        internal float Elapsed, Remaining;
        internal bool Charging;
    }

    public sealed partial class BattleUnitState
    {
        public bool IsMaritus => Ability == UnitAbility.Maritus;
        public bool IsSalviaTroop => Ability >= UnitAbility.Predator && Ability <= UnitAbility.Breeder;
        public bool StressUsed { get; internal set; }
        public int BreederChildTier { get; internal set; }
        public bool MaritusPhaseTwo { get; internal set; }
        public int MaritusStacks { get; private set; }
        public BattleUnitState EvolutionOwner { get; private set; }
        public bool IsEvolved => EvolutionOwner != null;
        public float NeuralDamage { get; internal set; }
        public float NeuralLimit { get; internal set; }
        public float NeuralRecovery { get; internal set; }
        public int ParalysisStacks { get; internal set; }
        public float PalsyRemaining { get; internal set; }
        public bool NeuralActive => CanFight && NeuralWave != null && NeuralWave.Remaining > 0f;
        internal NeuralWaveState NeuralWave;
        internal float AttackWindupElapsed;
        internal float SummonCountdown, AttackPerStack;
        internal float EvolutionAttack = 1f;
        internal int EvolutionLosses, FirstPhaseLosses, LinkedLosses;
        // Changing the death thresholds never rewrites a living boss's HP or phase.
        internal int LossesToLink;
        internal float FirstPhaseLoss, LinkedLoss;
        internal int FollowDirection;
        internal float FollowEvidence;
        private Dictionary<BattleUnitState, int> _linkedPower;

        internal void InterruptForParalysis(float duration)
        {
            ParalysisStacks--;
            PalsyRemaining = duration;
            ClearTargetLock();
            SecondStrike = false;
            // Start the normal post-impact cooldown now, even for a windup cut short.
            // Keep it distinct from a landed attack so no strike or follow-through plays.
            Phase = UnitActionPhase.InterruptedCooldown;
            AttackWindupElapsed = PhaseTimer = 0f;
        }

        internal void InitSplit(float ratio)
        {
            CurrentHp = MaxHp * Mathf.Clamp01(ratio);
            if (Ability == UnitAbility.Gatherer) StressUsed = true;
        }

        internal void SetEvolution(BattleUnitState owner, SalviaSkillSO rules)
        {
            float fraction = CurrentHp / MaxHp;
            EvolutionOwner = owner;
            EvolutionAttack = owner == null ? 1f : rules.evolutionAttack;
            MaxHp = Definition.maxHp * (owner == null ? 1f : rules.evolutionHp);
            CurrentHp = MaxHp * fraction;
        }

        // Each pulse grants a stack only to troops alive at the pulse. A younger source
        // retains its own stack count when the older source dies.
        internal void AddLinkedPower(BattleUnitState owner, int limit)
        {
            if (_linkedPower == null) _linkedPower = new Dictionary<BattleUnitState, int>();
            _linkedPower.TryGetValue(owner, out int stacks);
            _linkedPower[owner] = Mathf.Min(stacks + 1, limit);
            MaritusStacks = Mathf.Max(MaritusStacks, _linkedPower[owner]);
        }

        internal void RemoveLinkedPower(BattleUnitState owner)
        {
            if (_linkedPower == null || !_linkedPower.Remove(owner)) return;
            MaritusStacks = 0;
            foreach (int stacks in _linkedPower.Values) MaritusStacks = Mathf.Max(MaritusStacks, stacks);
        }

        internal float LoseLinkedLife(bool ownedEvolution)
        {
            float before = CurrentHp;
            // Charge the crossing casualty at the old rate. Never reprice earlier
            // losses when a boss changes phase or its maximum HP is tuned.
            if (MaritusPhaseTwo) LinkedLosses++;
            else
            {
                FirstPhaseLosses++;
                if (ownedEvolution) EvolutionLosses++;
            }
            // Decimal keeps half health and the final loss exact.
            decimal fraction = 1m - FirstPhaseLosses * (decimal)FirstPhaseLoss
                - LinkedLosses * (decimal)LinkedLoss - .5m * EvolutionLosses / LossesToLink;
            CurrentHp = fraction <= 0m ? 0f : (float)((decimal)MaxHp * fraction);
            if (CurrentHp <= 0f) RemoveImmediately();
            return before - CurrentHp;
        }
    }

    public sealed partial class BattleSimulation
    {
        private readonly NeuralWaveState[] _neuralWaves = { new NeuralWaveState(), new NeuralWaveState() };
        private readonly List<BattleUnitState> _evolutionCandidates = new List<BattleUnitState>();
        public float NeuralWaveRemaining(FactionSide side) => _neuralWaves[(int)side].Remaining;

        private void StartMaritusPresence(FactionSide side)
        {
            // A same-tick replacement can arrive before the next source scan.
            foreach (var unit in _units)
                if (unit.Side == side && unit.IsMaritus && unit.IsAlive) return;
            var wave = _neuralWaves[(int)side];
            wave.Elapsed = 0;
            wave.Charging = false;
        }

        private void TickNeuralWave(FactionSide side, BattleUnitState source, float dt)
        {
            var wave = _neuralWaves[(int)side];
            bool waitingForLastCast = !wave.Charging && wave.Remaining > 0f;
            wave.Remaining = Countdown(wave.Remaining, dt);
            if (source == null)
            {
                // A completed cast lasts its full duration. A replacement starts a new
                // countdown only once the previous wave has expired.
                wave.Elapsed = 0f;
                wave.Charging = false;
                return;
            }
            if (waitingForLastCast) return;
            wave.Charging = true;
            wave.Elapsed += dt;
            var rules = Salvia(side);
            if (wave.Elapsed + .0001f < rules.neuralWaveInterval || wave.Remaining > 0) return;
            wave.Elapsed = 0f;
            wave.Remaining = rules.neuralWaveDuration;
            _bus.Publish(new EpisodeThreeEvent(EpisodeThreeCue.NeuralWave, source));
        }

        private float NeuralOnAttack(BattleUnitState attacker)
        {
            if (!attacker.NeuralActive) return 0f;
            var rules = Salvia(attacker.Side);
            return rules.neuralPerHit * (attacker.IsEvolved ? rules.evolvedNeuralMultiplier : 1f);
        }

        private void RequestDivision(FactionSide side)
        {
            var rules = Salvia(side);
            if (IsEnded || rules == null) return;
            float chance = Skill(side).StackPercent / 100f;
            _bus.Publish(new EpisodeThreeEvent(side));
            int originalCount = _units.Count;
            int capacity = _setup.maxUnitsPerSide - CountAliveUnits(side);
            if (capacity <= 0 || originalCount == 0 || chance <= 0) return;
            // Apply full copies to every original before rolling for the remainder. Only the
            // board's remaining slots limit work. No child can divide again in this pulse.
            int guaranteed = chance >= capacity ? capacity : Mathf.FloorToInt(chance);
            float remainder = chance - guaranteed;
            int rounds = guaranteed + (remainder > 0f ? 1 : 0);
            for (int copy = 0; copy < rounds && capacity > 0; ++copy)
            {
                for (int i = 0; i < originalCount && capacity > 0; ++i)
                {
                    var u = _units[i];
                    if (u.Side != side || !u.CanFight || !u.IsSalviaTroop) continue;
                    if (copy == guaranteed && _rng.NextFloat(0, 1) >= remainder) continue;
                    var child = AddAt(side, Roster(side, u.Definition.tier), u.X, 0);
                    child.InitSplit(u.CurrentHp / u.MaxHp);
                    capacity--;
                    _bus.Publish(new EpisodeThreeEvent(EpisodeThreeCue.Division, u, child));
                }
            }
        }

        private void CheckStress(BattleUnitState parent)
        {
            if (parent.StressUsed || !parent.CanFight || parent.CurrentHp >= parent.MaxHp * Salvia(parent.Side).stressThreshold)
                return;
            parent.StressUsed = true;
            EnqueueRelease(parent, Roster(parent.Side, 2), EpisodeThreeCue.Stress, hpRatio: parent.CurrentHp / parent.MaxHp);
        }

        private void FollowFront(BattleUnitState boss, float distance, float dt)
        {
            BattleUnitState front = null;
            foreach (var unit in _units)
            {
                if (unit.Side != boss.Side || !unit.CanFight || !unit.IsSalviaTroop) continue;
                if (front == null || (unit.X - front.X) * boss.ForwardDirection > 0) front = unit;
            }
            if (front == null)
            {
                boss.FollowDirection = 0;
                boss.FollowEvidence = 0;
                return;
            }
            // Use lane-relative signs on both sides. A brief loss of the vanguard or
            // two predators spawning at the boss's feet should not cause a reversal.
            float goal = Mathf.Clamp(front.X - boss.ForwardDirection * distance, 0f, LaneLength);
            float gap = (goal - boss.X) * boss.ForwardDirection;
            if (boss.FollowDirection * gap <= 0f) boss.FollowDirection = 0;
            if (boss.FollowDirection == 0)
            {
                if (gap > .75f) boss.FollowEvidence = Mathf.Max(0, boss.FollowEvidence) + dt;
                else if (gap < -1.5f) boss.FollowEvidence = Mathf.Min(0, boss.FollowEvidence) - dt;
                else boss.FollowEvidence = 0f;
                if (boss.FollowEvidence >= .3f - .0001f) boss.FollowDirection = 1;
                else if (boss.FollowEvidence <= -1.2f + .0001f) boss.FollowDirection = -1;
                else return;
                boss.FollowEvidence = 0f;
            }
            // Once committed, continue to the desired spacing, even inside the start thresholds.
            boss.Slide(goal, dt);
        }

        private void TickMaritus(BattleUnitState boss, float dt)
        {
            var rules = Salvia(boss.Side);
            FollowFront(boss, rules.followDistance, dt);
            boss.SummonCountdown = Countdown(boss.SummonCountdown, dt);
            if (boss.SummonCountdown <= 0)
            {
                boss.SummonCountdown = boss.MaritusPhaseTwo ? rules.linkedSummonInterval : rules.summonInterval;
                int count = Mathf.Min(rules.predatorsPerSummon, _setup.maxUnitsPerSide - CountAliveUnits(boss.Side));
                for (int i = 0; i < count; i++) AddAt(boss.Side, Roster(boss.Side, 1), boss.X, 0);
                if (count > 0) _bus.Publish(new EpisodeThreeEvent(EpisodeThreeCue.Summon, boss));
            }
            boss.ActionCountdown = Countdown(boss.ActionCountdown, dt);
            if (boss.ActionCountdown > 0) return;
            if (boss.MaritusPhaseTwo)
            {
                boss.ActionCountdown = rules.empowerInterval;
                foreach (var troop in _units)
                    if (troop.Side == boss.Side && troop.CanFight && troop.IsSalviaTroop)
                        troop.AddLinkedPower(boss, rules.stackLimit);
                _bus.Publish(new EpisodeThreeEvent(EpisodeThreeCue.Empower, boss));
                return;
            }
            boss.ActionCountdown = rules.evolutionInterval;
            int slots = rules.evolutionLimit;
            _evolutionCandidates.Clear();
            foreach (var troop in _units)
            {
                if (troop.Side != boss.Side || !troop.CanFight || !troop.IsSalviaTroop) continue;
                if (troop.EvolutionOwner == boss) slots--;
                else if (!troop.IsEvolved) _evolutionCandidates.Add(troop);
            }
            if (slots <= 0) return;
            _evolutionCandidates.Sort((a, b) =>
            {
                int hp = b.CurrentHp.CompareTo(a.CurrentHp);
                return hp != 0 ? hp : a.UnitId.CompareTo(b.UnitId);
            });
            for (int i = 0; i < slots && i < _evolutionCandidates.Count; i++)
            {
                var chosen = _evolutionCandidates[i];
                chosen.SetEvolution(boss, rules);
                _bus.Publish(new EpisodeThreeEvent(EpisodeThreeCue.Evolve, boss, chosen));
            }
        }

        private void ResolveLinkLoss(BattleUnitState casualty)
        {
            var rules = Salvia(casualty.Side);
            var owner = casualty.EvolutionOwner;
            foreach (var boss in _units)
            {
                if (boss.Side != casualty.Side || !boss.IsAlive || !boss.IsMaritus) continue;
                float loss = boss.LoseLinkedLife(boss == owner);
                _bus.Publish(new UnitDamagedEvent(boss.UnitId, boss.Side, loss, 0, boss.X, boss.VisualYOffset,
                    HitEffectKind.LinkLoss, -boss.ForwardDirection, false, boss.Definition.unitId));
                if (!boss.IsAlive)
                {
                    RemoveLinks(boss);
                    _bus.Publish(new UnitDiedEvent(boss.UnitId, boss.Side, boss.Definition));
                }
                else if (!boss.MaritusPhaseTwo && boss.CurrentHp <= boss.MaxHp * .5f)
                {
                    RemoveLinks(boss);
                    boss.MaritusPhaseTwo = true;
                    boss.SummonCountdown = rules.linkedSummonInterval;
                    boss.ActionCountdown = rules.empowerInterval;
                    _bus.Publish(new EpisodeThreeEvent(EpisodeThreeCue.Link, boss));
                }
            }
        }

        private void RemoveLinks(BattleUnitState boss)
        {
            foreach (var ally in _units)
            {
                if (ally.Side != boss.Side || !ally.IsSalviaTroop) continue;
                if (ally.EvolutionOwner == boss) ally.SetEvolution(null, null);
                ally.RemoveLinkedPower(boss);
            }
        }

        private void AddNeural(BattleUnitState target, float amount, string sourceDefinitionId)
        {
            if (!target.CanFight || target.IsRelic || target.IsEmber || target.IsDrone || target.IsBlade ||
                target.IsInvincible || target.NeuralRecovery > 0 || target.NeuralLimit <= 0) return;
            target.NeuralDamage += amount;
            if (target.NeuralDamage < target.NeuralLimit) return;
            var rules = Salvia(Other(target.Side));
            target.NeuralDamage = 0;
            target.NeuralRecovery = rules.neuralRecovery;
            target.ParalysisStacks = rules.paralysisStacks;
            _bus.Publish(new EpisodeThreeEvent(EpisodeThreeCue.NeuralBurst, target));
            ApplyHitToUnit(target, rules.burstDamage, 0, HitEffectKind.NeuralBurst,
                -target.ForwardDirection, sourceDefinitionId: sourceDefinitionId);
        }

        private bool InterruptAttack(BattleUnitState u, bool atImpact)
        {
            if (u.Mode != AttackMode.Normal && u.Mode != AttackMode.Grenade && u.Mode != AttackMode.Slam &&
                u.Mode != AttackMode.BloodShot && u.Mode != AttackMode.LeaderMelee) return false;
            var rules = Salvia(Other(u.Side));
            if (!atImpact && u.AttackWindupElapsed + .0001f < rules.paralysisWindupLimit) return false;
            u.InterruptForParalysis(rules.paralysisDuration);
            _bus.Publish(new EpisodeThreeEvent(EpisodeThreeCue.Paralysis, u));
            return true;
        }
    }
}
