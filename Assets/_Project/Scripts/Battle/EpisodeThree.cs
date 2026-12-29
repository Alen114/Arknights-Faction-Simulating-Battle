using System.Collections.Generic;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;
using UnityEngine;

namespace ArknightsPlinko.Battle
{
    public enum EpisodeThreeCue
    {
        RelicBorn, RelicImpact, Conceal, BladeSpend, Division, Release, Summon, Evolve,
        Link, Empower, NeuralBurst, Stress, Paralysis, DivisionPulse, NeuralWave
    }

    // UnitId is the actor (the victim for neural effects), TargetId the new unit or evolution recipient.
    public readonly struct EpisodeThreeEvent
    {
        public readonly EpisodeThreeCue Cue;
        public readonly FactionSide Side;
        public readonly int UnitId, TargetId;
        public readonly float X, Y;

        internal EpisodeThreeEvent(EpisodeThreeCue cue, BattleUnitState actor, BattleUnitState target = null)
        {
            Cue = cue;
            Side = actor.Side;
            UnitId = actor.UnitId;
            TargetId = target?.UnitId ?? 0;
            X = actor.X;
            Y = actor.VisualYOffset;
        }

        internal EpisodeThreeEvent(FactionSide side)
        {
            Cue = EpisodeThreeCue.DivisionPulse;
            Side = side;
            UnitId = TargetId = 0;
            X = Y = 0;
        }
    }

    public sealed partial class BattleUnitState
    {
        internal float CombatPowerFactor => BladesRemaining > 0 ? BladePower :
            EvolutionAttack * (1 + MaritusStacks * AttackPerStack);
        internal float ReleaseSpeed = 1f;
        internal bool ReleasedByBreeder;
        internal float ActionCountdown;
    }

    public sealed partial class BattleSimulation
    {
        public bool HasEpisodeThreeFactions { get; }
        public float ConcealRadius(FactionSide side) => Invitation(side)?.concealRadius ?? 0f;
        public float NeuralRecoveryDuration(FactionSide side) => Salvia(Other(side))?.neuralRecovery ?? 0f;
        private InvitationSkillSO Invitation(FactionSide side) => Skill(side).Definition as InvitationSkillSO;
        private SalviaSkillSO Salvia(FactionSide side) => Skill(side).Definition as SalviaSkillSO;
        private UnitDefinitionSO Roster(FactionSide side, int tier) =>
            (side == FactionSide.Left ? _setup.leftFaction : _setup.rightFaction).roster[tier - 1];

        private void PrepareEpisodeThreeUnit(BattleUnitState u)
        {
            var invitation = Invitation(u.Side);
            var salvia = Salvia(u.Side);
            switch (u.Ability)
            {
                case UnitAbility.Relic:
                    u.GainRelicHits(RelicHitBonus(u.Side, u.Definition));
                    break;
                case UnitAbility.Tanghuang:
                    u.ActionCountdown = invitation.concealInterval;
                    break;
                case UnitAbility.Xinxing:
                    u.BladesRemaining = invitation.blades;
                    u.BladePower = 1f + invitation.bladeAttackBonus;
                    break;
                case UnitAbility.Breeder:
                    // The passenger can already be seen in the carrier's model.
                    u.BreederChildTier = _rng.NextRange(1, 3);
                    break;
                case UnitAbility.Maritus:
                    u.ActionCountdown = salvia.evolutionInterval;
                    u.SummonCountdown = salvia.summonInterval;
                    u.LossesToLink = salvia.lossesToLink;
                    u.FirstPhaseLoss = salvia.firstPhaseLoss;
                    u.LinkedLoss = salvia.linkedLoss;
                    StartMaritusPresence(u.Side);
                    break;
            }
            if (u.IsSalviaTroop)
            {
                u.AttackPerStack = salvia.attackPerStack;
                u.NeuralWave = _neuralWaves[(int)u.Side];
            }
            var enemy = Salvia(Other(u.Side));
            if (enemy != null && !u.IsRelic && !u.IsMaritus)
                u.NeuralLimit = u.Definition.tier == 4 ? enemy.neuralBossLimit : enemy.neuralLimit;
        }

        private void TickEpisodeThree(float dt)
        {
            int count = _units.Count;
            BattleUnitState leftSource = null, rightSource = null;
            for (int i = 0; i < count; i++)
            {
                var u = _units[i];
                if (!u.IsAlive) continue;
                u.ConcealRemaining = Countdown(u.ConcealRemaining, dt);
                u.NeuralRecovery = Countdown(u.NeuralRecovery, dt);
                u.PalsyRemaining = Countdown(u.PalsyRemaining, dt);
                if (u.IsMaritus)
                {
                    if (u.Side == FactionSide.Left) leftSource = leftSource ?? u;
                    else rightSource = rightSource ?? u;
                }
            }
            for (int i = 0; i < count; i++)
            {
                var u = _units[i];
                if (!u.IsAlive) continue;
                if (u.IsMaritus) TickMaritus(u, dt);
                if (u.Ability == UnitAbility.Tanghuang && u.Stun <= 0 && u.PalsyRemaining <= 0 && !u.Sealed)
                {
                    u.ActionCountdown = Countdown(u.ActionCountdown, dt);
                    if (u.ActionCountdown <= 0) ConcealAllies(u);
                }
            }
            TickNeuralWave(FactionSide.Left, leftSource, dt);
            TickNeuralWave(FactionSide.Right, rightSource, dt);
            for (int i = 0; i < count; i++)
            {
                var u = _units[i];
                if (u.IsAlive && u.IsRelic) AdvanceRelic(u, dt);
                if (IsEnded) return;
            }
        }

        // Queue children until the current hit list has finished. Multiple deaths and both
        // teams can enqueue in one simulation tick. All drops retain the original deck and X.
        private sealed class Release
        {
            public BattleUnitState Parent;
            public UnitDefinitionSO Definition;
            public int Count;
            public double At;
            public EpisodeThreeCue Cue;
            public float HpRatio;
        }

        private readonly List<Release> _releases = new List<Release>();

        private void EnqueueRelease(BattleUnitState parent, UnitDefinitionSO definition,
            EpisodeThreeCue cue, int count = 1, float hpRatio = 1f)
        {
            if (definition == null || count <= 0) return;
            _releases.Add(new Release { Parent = parent, Definition = definition, Count = count,
                At = _battleSeconds, Cue = cue, HpRatio = hpRatio });
        }

        private void FlushReleases()
        {
            for (int index = 0; index < _releases.Count;)
            {
                var release = _releases[index];
                var parent = release.Parent;
                while (release.Count > 0 && release.At <= _battleSeconds + .0001)
                {
                    bool relic = release.Cue == EpisodeThreeCue.RelicBorn;
                    if (!relic && CountAliveUnits(parent.Side) >= _setup.maxUnitsPerSide)
                    {
                        release.Count = 0;
                        break;
                    }
                    var child = AddAt(parent.Side, release.Definition, parent.X, 0);
                    if (release.Cue == EpisodeThreeCue.Stress)
                        child.InitSplit(release.HpRatio);
                    if (release.Cue == EpisodeThreeCue.Release)
                    {
                        child.ReleasedByBreeder = true;
                        child.ReleaseSpeed = Salvia(parent.Side).releaseSpeedMultiplier;
                    }
                    _bus.Publish(new EpisodeThreeEvent(release.Cue, parent, child));
                    if (--release.Count > 0) release.At += Invitation(parent.Side).releaseInterval;
                }
                if (release.Count <= 0) _releases.RemoveAt(index);
                else index++;
            }
        }

        private void ClearReleasesInWave(ActivePurgeWave wave)
        {
            for (int i = _releases.Count - 1; i >= 0; i--)
            {
                var source = _releases[i].Parent;
                if (source.Side != wave.DefendingSide && Mathf.Abs(source.X - wave.OriginX) <= wave.CurrentRadius)
                    _releases.RemoveAt(i);
            }
        }

        private void HandleEpisodeThreeDeath(BattleUnitState u)
        {
            if (u.Ability >= UnitAbility.Mingjian && u.Ability <= UnitAbility.Xinxing)
                DropRelics(u);
            if (!u.IsSalviaTroop) return;
            if (u.Ability == UnitAbility.Breeder)
                EnqueueRelease(u, Roster(u.Side, u.BreederChildTier), EpisodeThreeCue.Release);
            ResolveLinkLoss(u);
        }
    }
}
