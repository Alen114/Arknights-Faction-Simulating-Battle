using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ArknightsPlinko.Battle;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;
using NUnit.Framework;
using UnityEngine;
using static ArknightsPlinko.Data.FactionSide;

namespace ArknightsPlinko.Tests.EditMode
{
    public class EpisodeThreeCombatTests
    {
        private readonly List<ScriptableObject> owned = new List<ScriptableObject>();
        private readonly List<EpisodeThreeEvent> cues = new List<EpisodeThreeEvent>();
        private BattleSimulation sim;
        private MatchEventBus bus;
        private MatchSetupSO match;
        private InvitationSkillSO invitation;
        private SalviaSkillSO salvia;

        private T Make<T>() where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            owned.Add(asset);
            return asset;
        }

        private UnitDefinitionSO MakeUnit(UnitAbility ability, int tier)
        {
            var unit = Make<UnitDefinitionSO>();
            unit.unitId = ability.ToString();
            unit.ability = ability;
            unit.tier = tier;
            unit.archetype = tier == 2 ? UnitArchetype.Ranged : tier == 4 ? UnitArchetype.Boss : UnitArchetype.Melee;
            unit.attackDamage = 100;
            unit.maxHp = ability == UnitAbility.Maritus ? 3000 : 1000;
            unit.attackRange = tier == 2 ? 7 : 1.5f;
            unit.attackInterval = 1f;
            unit.attackWindupRatio = .1f;
            unit.moveSpeed = 0;
            if (tier == 2)
            {
                unit.projectileSpeed = ability == UnitAbility.Gatherer ? 9.5f : 12f;
                if (ability == UnitAbility.Gatherer)
                {
                    unit.projectileArcFactor = .36f;
                    unit.projectileArcMin = .75f;
                    unit.projectileArcMax = 2.6f;
                }
                unit.projectileSplashRadius = .3f;
            }
            return unit;
        }

        [SetUp]
        public void Setup()
        {
            match = Make<MatchSetupSO>();
            match.episodeNumber = 3;
            match.meleeHitsAllInReach = true;
            match.towerRangeOverride = 8;
            match.leftFaction = Make<FactionDefinitionSO>();
            match.rightFaction = Make<FactionDefinitionSO>();
            invitation = Make<InvitationSkillSO>();
            invitation.kind = FactionSkillKind.RelicAmplification;
            invitation.ballsRequired = 15;
            salvia = Make<SalviaSkillSO>();
            salvia.kind = FactionSkillKind.Division;
            salvia.ballsRequired = 5;
            salvia.neuralPerHit = 8;
            match.leftFaction.factionSkill = invitation;
            match.rightFaction.factionSkill = salvia;
            for (int i = 0; i < 4; i++)
            {
                var body = MakeUnit(UnitAbility.Mingjian + i, i + 1);
                body.summon = MakeUnit(UnitAbility.Relic, 1);
                body.summon.maxHp = i < 2 ? 1 : i == 2 ? 15 : 20;
                body.summon.moveSpeed = 2;
                match.leftFaction.roster[i] = body;
                match.rightFaction.roster[i] = MakeUnit(UnitAbility.Predator + i, i + 1);
            }
            bus = new MatchEventBus();
            bus.Subscribe<EpisodeThreeEvent>(cues.Add);
            sim = new BattleSimulation(match, bus, new DeterministicRng(8907));
        }

        [TearDown]
        public void Clear()
        {
            sim.Dispose();
            foreach (var asset in owned) Object.DestroyImmediate(asset);
            owned.Clear();
            cues.Clear();
        }

        private object Call(string name, params object[] args) =>
            typeof(BattleSimulation).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(sim, args);

        private BattleUnitState Put(FactionSide side, int tier, float x = 20f) =>
            (BattleUnitState)Call("AddAt", side, (side == Left ? match.leftFaction : match.rightFaction).roster[tier - 1], x, .45f);

        [TestCase(Left)]
        [TestCase(Right)]
        public void RealSilhouetteInterceptsBeforeLandingAndSplashCountsEachModelOnce(FactionSide shooter)
        {
            var team = shooter == Left ? Right : Left;
            var live = Resources.Load<MatchSetupSO>("Episodes/EP03/MatchSetup_EP03");
            var victim = Copy(live.leftFaction.roster[0]);
            victim.maxHp = 1000;
            int dir = shooter == Left ? 1 : -1;
            BattleUnitState Add(float offset) => (BattleUnitState)Call("AddAt", team, victim, 20f + dir * offset, 0f);
            var far = Add(4f);
            var outside = Add(.45f);
            var splash = Add(.18f);
            var first = Add(0f);
            var shot = new ProjectileState(500, shooter, 20f - dir * 4, far.X, .95f, .95f, 100, 80, 0, far.UnitId,
                false, arcHeight: .16f, splashRadius: .3f);
            ((List<ProjectileState>)sim.Projectiles).Add(shot);
            Call("TickProjectiles", .12f);
            Assert.Less(shot.FlightProgress, .5f);
            Assert.Greater(Mathf.Abs(shot.X - first.X), .3f);
            Assert.AreEqual(920f, first.CurrentHp);
            Assert.AreEqual(920f, splash.CurrentHp);
            Assert.AreEqual(1000f, outside.CurrentHp);
            Assert.AreEqual(1000f, far.CurrentHp);
            Assert.IsFalse(shot.IsAlive);
            Assert.IsEmpty(sim.Projectiles);
        }

        [TestCase(Left)]
        [TestCase(Right)]
        public void FastShotCrossingThinRelicStopsButHighArcPassesAbove(FactionSide shooter)
        {
            var team = shooter == Left ? Right : Left;
            var model = Resources.Load<MatchSetupSO>("Episodes/EP03/MatchSetup_EP03").leftFaction.roster[0].summon;
            int dir = shooter == Left ? 1 : -1;
            var relic = (BattleUnitState)Call("AddAt", team, model, 20f, 0f);
            ProjectileState Fire(float height)
            {
                var p = new ProjectileState(501, shooter, 20f - dir * 5f, 20f + dir * 5f,
                    .5f, .5f, 100f, 80f, 0, 0, false, arcHeight: height, splashRadius: .3f);
                ((List<ProjectileState>)sim.Projectiles).Add(p);
                Call("TickProjectiles", .12f);
                return p;
            }
            Assert.AreEqual(1f, Fire(2f).FlightProgress);
            Assert.IsTrue(relic.IsAlive);
            Assert.Less(Fire(.05f).FlightProgress, .51f);
            Assert.IsFalse(relic.IsAlive);
        }

        [TestCase(Left, 1)]
        [TestCase(Left, 3)]
        [TestCase(Left, 4)]
        [TestCase(Right, 1)]
        [TestCase(Right, 3)]
        public void AuthoredMeleeSweepStopsAtScaledVisibleReach(FactionSide side, int tier)
        {
            var live = Resources.Load<MatchSetupSO>("Episodes/EP03/MatchSetup_EP03");
            var def = Copy((side == Left ? live.leftFaction : live.rightFaction).roster[tier-1]);
            Assert.IsNotNull(def.Contact);
            var actor = (BattleUnitState)Call("AddAt", side, def, 20f, 0f);
            float reach = def.attackRange;
            Assert.AreEqual(reach, actor.Reach, .00001f);
            var opposite = side == Left ? Right : Left;
            BattleUnitState At(float d) => Put(opposite, 1, 20f + d * actor.ForwardDirection);
            var inner = At(reach - .01f);
            var edge = At(reach);
            var outer = At(reach + .001f);
            At(-.001f);
            var targets = new List<BattleUnitState>();
            Call("CollectTargetsForImpact", actor, false, targets);
            CollectionAssert.AreEquivalent(new[] { inner, edge }, targets);
            def.visualScale *= 1.2f;
            Call("CollectTargetsForImpact", actor, false, targets);
            CollectionAssert.AreEquivalent(new[] { inner, edge, outer }, targets);
        }

        private void Hit(BattleUnitState unit, float damage = 10000) =>
            Call("ApplyHitToUnit", unit, damage, 0f, HitEffectKind.MeleeSlash, -unit.ForwardDirection, null, null);

        private void Step(int count = 1)
        {
            for (int i = 0; i < count; i++) sim.Tick(.02f);
        }

        private void Charge(FactionSide side, int count)
        {
            for (int i = 0; i < count; i++) bus.Publish(new SkillBallScoredEvent(side));
        }

        private T Copy<T>(T asset) where T : ScriptableObject
        {
            var copy = Object.Instantiate(asset);
            owned.Add(copy);
            return copy;
        }

        private MatchSetupSO Snapshot()
        {
            var copy = Copy(match);
            copy.leftFaction = Copy(match.leftFaction);
            copy.rightFaction = Copy(match.rightFaction);
            foreach (var team in new[] { copy.leftFaction, copy.rightFaction })
            {
                team.factionSkill = Copy(team.factionSkill);
                for (int i = 0; i < team.roster.Length; ++i)
                {
                    var def = team.roster[i] = Copy(team.roster[i]);
                    if (def.summon != null) def.summon = Copy(def.summon);
                }
            }
            return copy;
        }

        [Test]
        public void SwarmUsesSmallerTroopsAndRelicsWhilePreservingMaritusSize()
        {
            var matchAsset = Resources.Load<MatchSetupSO>("Episodes/EP03/MatchSetup_EP03");
            var left = matchAsset.leftFaction.roster;
            var right = matchAsset.rightFaction.roster;
            var previousLeft = new[] { .48f, .43f, .5f, .61f };
            var previousRelics = new[] { .73f, .65f, .92f, .87f };
            var previousRight = new[] { .5f, .5f, .55f, .5f };
            for (int i = 0; i < 4; i++)
            {
                Assert.AreEqual(previousLeft[i] * .9f, left[i].visualScale, .00001f);
                Assert.AreEqual(previousRelics[i] * .9f * .8f, left[i].summon.visualScale, .00001f);
                Assert.AreEqual(previousRight[i] * (i == 3 ? 1f : .9f), right[i].visualScale, .00001f);
            }
        }

        [Test]
        public void LiveEpisodeOwnsItsRosterAndUsesTheApprovedRangedAndSummonSettings()
        {
            var episode = Resources.Load<MatchSetupSO>("Episodes/EP03/MatchSetup_EP03");
            Assert.IsTrue(MatchValidator.Validate(episode, out var errors), string.Join("\n", errors));
            Assert.AreEqual(3, episode.episodeNumber);
            Assert.IsTrue(episode.meleeHitsAllInReach);
            var old = Resources.Load<MatchSetupSO>("Episodes/EP02/MatchSetup_EP02");
            Assert.AreNotSame(old.plinkoConfig, episode.plinkoConfig);
            var sea = (SalviaSkillSO)episode.rightFaction.factionSkill;
            Assert.AreEqual(.005f, sea.firstPhaseLoss);
            Assert.AreEqual(.01f, sea.linkedLoss);
            Assert.AreEqual(10f, sea.summonInterval);
            Assert.AreEqual(5f, sea.linkedSummonInterval);
            Assert.AreEqual(2, sea.predatorsPerSummon);
            Assert.AreEqual(10f, sea.evolutionInterval);
            Assert.AreEqual(2, sea.evolutionLimit);
            Assert.AreEqual(10f, sea.neuralWaveInterval);
            Assert.AreEqual(5f, sea.neuralWaveDuration);
            Assert.AreEqual(8f, sea.neuralPerHit);
            Assert.AreEqual(1.5f, sea.evolvedNeuralMultiplier);
            Assert.AreEqual(400f, sea.burstDamage);
            Assert.AreEqual(3, sea.paralysisStacks);
            Assert.AreEqual(.5f, sea.paralysisDuration);
            Assert.AreEqual(2f, sea.paralysisWindupLimit);
            Assert.AreEqual(5, sea.ballsRequired);
            Assert.AreEqual(.5f, sea.divisionChance);
            Assert.AreEqual(.05f, sea.divisionGrowth);
            var wine = (InvitationSkillSO)episode.leftFaction.factionSkill;
            Assert.AreEqual("化物器伥", wine.skillName);
            Assert.AreEqual(15, wine.ballsRequired);
            CollectionAssert.AreEqual(new[] { 1, 1, 5, 5 }, wine.extraHits);
            Assert.AreEqual(1.6f, episode.rightFaction.roster[0].attackInterval);
            Assert.AreEqual(.7434f, episode.rightFaction.roster[0].AttackReach, .001f);
            Assert.AreEqual(2.41956f, episode.rightFaction.roster[2].AttackReach, .001f);
            Assert.AreEqual(1.40659f, episode.leftFaction.roster[0].AttackReach, .001f);
            Assert.AreEqual(1.27935f, episode.leftFaction.roster[2].AttackReach, .001f);
            var sword = episode.leftFaction.roster[3];
            Assert.AreEqual(2000f, sword.maxHp);
            Assert.AreEqual(2.75f, sword.attackInterval);
            Assert.AreEqual(1.87f, sword.moveSpeed, .00001f);
            Assert.AreEqual(3.9528f, sword.AttackReach, .001f);
            foreach (var side in new[] { episode.leftFaction, episode.rightFaction })
            {
                var ranged = side.roster[1];
                Assert.AreEqual(UnitArchetype.Ranged, ranged.archetype);
                Assert.AreEqual(.3f, ranged.projectileSplashRadius);
                bool gatherer = side == episode.rightFaction;
                Assert.AreEqual(gatherer ? 9.5f : 12f, ranged.projectileSpeed);
                Assert.AreEqual(gatherer ? .36f : .28f, ranged.projectileArcFactor);
                Assert.AreEqual(gatherer ? .75f : .6f, ranged.projectileArcMin);
                Assert.AreEqual(gatherer ? 2.6f : 2.2f, ranged.projectileArcMax);
                Assert.AreEqual(side == episode.rightFaction ? 2 : 4, ranged.plinkoBallCost);
                Assert.AreEqual(side == episode.rightFaction ? 6 : 10, side.roster[2].plinkoBallCost);
                foreach (var unit in side.roster)
                {
                    Assert.IsNotNull(unit.spineAnimationMap);
                    if (side == episode.leftFaction)
                    {
                        Assert.IsNotNull(unit.summon.spineAnimationMap);
                        Assert.AreEqual(unit.tier < 3 ? 1 : unit.tier == 3 ? 15 : 20, unit.summon.maxHp);
                    }
                }
            }
        }

        [TestCase(FactionSide.Left)]
        [TestCase(FactionSide.Right)]
        public void SplashUsesActualLandingPointAndIncludesOnlyThePointThreeBoundary(FactionSide attackers)
        {
            var defenders = attackers == Left ? Right : Left;
            Put(attackers, 2, attackers == Left ? 14 : 26);
            var first = Put(defenders, 1);
            Step(8);
            var shot = sim.Projectiles.Single();
            float x = shot.TargetX;
            var edgeA = Put(defenders, 1, x - .3f);
            var edgeB = Put(defenders, 1, x + .3f);
            var outside = Put(defenders, 1, x + .301f);
            Step(36);
            Assert.AreEqual(900, first.CurrentHp);
            Assert.AreEqual(900, edgeA.CurrentHp);
            Assert.AreEqual(900, edgeB.CurrentHp);
            Assert.AreEqual(1000, outside.CurrentHp);
        }

        [TestCase(0, 1, 1)]
        [TestCase(15, 1, 2)]
        [TestCase(29, 2, 5)]
        [TestCase(30, 2, 8)]
        [TestCase(44, 3, 1)]
        [TestCase(45, 3, 2)]
        [TestCase(59, 4, 5)]
        [TestCase(85, 4, 6)]
        public void RelicLevelsApplyAtDeathAndNeverCreateAnActiveWindow(int balls, int tier, int count)
        {
            var unit = Put(Left, tier);
            Charge(Left, balls);
            Hit(unit);
            Assert.IsFalse(sim.LeftSkill.IsActive);
            Assert.AreEqual(Mathf.Min(8, balls / 15), sim.LeftSkill.RelicLevel);
            Step();
            Assert.AreEqual(1, sim.Units.Count(u => u.IsRelic));
            Step(4);
            Assert.AreEqual(1, sim.Units.Count(u => u.IsRelic));
            Step(50);
            Assert.AreEqual(count, sim.Units.Count(u => u.IsRelic && u.Definition == unit.Definition.summon));
            Assert.IsTrue(sim.Units.All(u => u.VisualYOffset == 0f));
        }

        [TestCase(1, 1, 2, 2)]
        [TestCase(2, 1, 2, 8)]
        [TestCase(3, 15, 20, 2)]
        [TestCase(4, 20, 25, 6)]
        public void DurabilityPassUpgradesLivingAndQueuedRelicsWithoutResettingDamage(
            int tier, int before, int after, int count)
        {
            Charge(Left, 15 * (4 + tier) - 1);
            var parent = Put(Left, tier);
            Hit(parent);
            Step();
            var first = sim.Units.Single(u => u.IsRelic);
            Assert.AreEqual(before, first.MaxHp);
            if (before > 1) Hit(first);
            Charge(Left, 1);
            Assert.AreEqual(after, first.MaxHp);
            Assert.AreEqual(before > 1 ? after - 1 : after, first.CurrentHp);
            Assert.AreEqual(before, parent.Definition.summon.maxHp);
            Step(50);
            var relics = sim.Units.Where(u => u.IsRelic).ToArray();
            Assert.AreEqual(count, relics.Length);
            Assert.IsTrue(relics.All(u => u.MaxHp == after));
            Assert.IsTrue(relics.Where(u => u != first).All(u => u.CurrentHp == after));
            Charge(Left, 150);
            Assert.AreEqual(8, sim.LeftSkill.RelicLevel);
            Assert.AreEqual(15, sim.LeftSkill.CurrentCharge);
            Assert.AreEqual(after, first.MaxHp);
            Hit(Put(Left, tier));
            Step();
            Assert.AreEqual(after, sim.Units.Last(u => u.IsRelic).CurrentHp);
        }

        [Test]
        public void TuningRetainsUnlockedRelicBonusAndResizesRemainingHitsOnlyOnce()
        {
            Charge(Left, 105);
            Hit(Put(Left, 3));
            Step();
            var relic = sim.Units.Single(u => u.IsRelic);
            for (int i = 0; i < 10; ++i) Hit(relic);
            Assert.AreEqual(10, relic.CurrentHp);
            var previous = Snapshot();
            invitation.extraHits[2] = 9;
            sim.ApplyLiveTuning(previous);
            Assert.AreEqual(24, relic.MaxHp);
            Assert.AreEqual(12, relic.CurrentHp);
            previous = Snapshot();
            invitation.relicDamage = 55f;
            sim.ApplyLiveTuning(previous);
            Assert.AreEqual(12, relic.CurrentHp);
            Assert.AreEqual(24, relic.MaxHp);
            Step(10);
            Assert.AreEqual(24, sim.Units.Last(u => u.IsRelic).CurrentHp);
        }

        [TestCase(3, 15)]
        [TestCase(4, 20)]
        public void IronCountsHitsAndCannotBeHealedOrPassOnItsDrop(int tier, int requiredHits)
        {
            Hit(Put(Left, tier));
            Step();
            var relic = sim.Units.Single(u => u.IsRelic);
            Assert.AreEqual(requiredHits, relic.CurrentHp);
            for (int i = 0; i < requiredHits - 1; i++) Hit(relic, 10000);
            Assert.AreEqual(1, relic.CurrentHp);
            Assert.AreEqual(0, relic.ApplyHeal(100));
            Call("AddNeural", relic, 500f, "test");
            Assert.AreEqual(0, relic.NeuralDamage);
            Hit(relic, .1f);
            Step();
            Assert.IsFalse(relic.IsAlive);
            Assert.AreEqual(1, cues.Count(e => e.Cue == EpisodeThreeCue.RelicBorn));
        }

        [Test]
        public void RelicCrossesAnEnemyAndScoresOnceAtTower()
        {
            Put(Right, 1, 39.99f);
            Hit(Put(Left, 1, 39.98f));
            Step(4);
            Assert.AreEqual(sim.RightBase.MaxHp - 50, sim.RightBase.CurrentHp);
            Assert.AreEqual(1, cues.Count(e => e.Cue == EpisodeThreeCue.RelicImpact));
            Assert.IsFalse(sim.Units.Any(u => u.IsAlive && u.IsRelic));
        }

        [Test]
        public void SwordSpendsOneBladeForAFullSweepAndNoBladeOnWhiff()
        {
            var boss = Put(Left, 4);
            var a = Put(Right, 1, 21);
            var b = Put(Right, 1, 21.5f);
            Step(8);
            Assert.AreEqual(820f, a.CurrentHp, .001f);
            Assert.AreEqual(a.CurrentHp, b.CurrentHp);
            Assert.AreEqual(3, boss.BladesRemaining);
            for (int i = 0; i < 65 && boss.Phase != UnitActionPhase.Windup; i++) Step();
            Assert.AreEqual(UnitActionPhase.Windup, boss.Phase);
            Hit(a);
            Hit(b);
            Step(10);
            Assert.AreEqual(3, boss.BladesRemaining);
            Hit(boss);
            Step(25);
            Assert.AreEqual(4, sim.Units.Count(u => u.IsRelic));
        }

        [Test]
        public void ConcealExcludesCasterAndOnlyRevealsTroopsOnContact()
        {
            invitation.concealInterval = .2f;
            invitation.concealDuration = .1f;
            var caster = Put(Left, 3);
            var troop = Put(Left, 1, 24);
            var distant = Put(Left, 1, 24.1f);
            Hit(Put(Left, 1, 23));
            Step(10);
            var relic = sim.Units.Single(u => u.IsRelic);
            Assert.IsTrue(troop.Hidden && relic.Hidden);
            Assert.IsFalse(caster.Hidden || distant.Hidden);
            Put(Right, 1, 24);
            Step();
            Assert.IsFalse(troop.Hidden);
            Assert.IsTrue(relic.Hidden);
            Step(5);
            Assert.IsFalse(relic.Hidden);
        }

        [Test]
        public void StressUsesStrictHalfAndOnlyTheParentCanTrigger()
        {
            var parent = Put(Right, 2);
            Hit(parent, 500);
            Step();
            Assert.IsFalse(parent.StressUsed);
            Hit(parent, 100);
            Step();
            var child = sim.Units.Single(u => u != parent);
            Assert.AreEqual(400, child.CurrentHp);
            Assert.IsTrue(child.StressUsed && parent.StressUsed);
            Hit(parent, 100);
            Hit(child, 100);
            Hit(Put(Right, 2));
            Step();
            Assert.AreEqual(1, cues.Count(e => e.Cue == EpisodeThreeCue.Stress));
        }

        [Test]
        public void DivisionUsesOneSnapshotAndChildrenCanJoinTheNextPulse()
        {
            salvia.divisionChance = 1f;
            salvia.divisionGrowth = 0;
            var original = Put(Right, 2);
            Hit(original, 350);
            var breeder = Put(Right, 3);
            Put(Right, 4);
            Charge(Right, 4);
            Assert.IsFalse(cues.Any(e => e.Cue == EpisodeThreeCue.DivisionPulse));
            Assert.AreEqual(2, sim.Units.Count(u => u.IsSalviaTroop));
            Charge(Right, 1);
            Assert.AreEqual(4, sim.Units.Count(u => u.IsSalviaTroop));
            var clone = sim.Units.Single(u => u.Ability == UnitAbility.Gatherer && u != original);
            Assert.AreEqual(650, clone.CurrentHp);
            Assert.IsTrue(clone.StressUsed);
            Assert.IsFalse(original.StressUsed);
            Charge(Right, 5);
            Assert.AreEqual(8, sim.Units.Count(u => u.IsSalviaTroop));
            Assert.AreEqual(1, sim.Units.Count(u => u.IsMaritus));
            Assert.AreEqual(2, cues.Count(e => e.Cue == EpisodeThreeCue.DivisionPulse));
            Hit(breeder);
            Step();
            var childId = cues.Single(e => e.Cue == EpisodeThreeCue.Release).TargetId;
            var child = sim.Units.Single(u => u.UnitId == childId);
            Assert.AreEqual(breeder.BreederChildTier, child.Definition.tier);
            Assert.IsFalse(child.StressUsed);
            child.Definition.moveSpeed = 1;
            Step(10);
            Assert.AreEqual(19.4f, child.X, .001f);
        }

        [Test]
        public void DivisionGrowsAfterEachFiveBallsAndRollsTheRemainderPerOriginal()
        {
            var chances = new List<float>();
            bus.Subscribe<EpisodeThreeEvent>(e =>
            {
                if (e.Cue == EpisodeThreeCue.DivisionPulse) chances.Add(sim.RightSkill.StackPercent);
            });
            Assert.AreEqual(50, sim.RightSkill.StackPercent);
            Charge(Right, 70);
            CollectionAssert.AreEqual(Enumerable.Range(0, 14).Select(i => 50f + i * 5), chances);
            Assert.AreEqual(120, sim.RightSkill.StackPercent);
            var originals = Enumerable.Range(0, 40).Select(i => Put(Right, 1)).ToArray();
            Charge(Right, 5);
            var rolls = new DeterministicRng(8907);
            var copies = cues.Where(e => e.Cue == EpisodeThreeCue.Division).ToArray();
            foreach (var unit in originals)
                Assert.AreEqual(rolls.NextFloat(0, 1) < .2f ? 2 : 1, copies.Count(e => e.UnitId == unit.UnitId));
            Assert.IsTrue(copies.All(c => originals.Any(o => o.UnitId == c.UnitId)));
            Assert.AreEqual(125, sim.RightSkill.StackPercent);
            Charge(Right, 100);
            Assert.AreEqual(225, sim.RightSkill.StackPercent);
            Assert.AreEqual(match.maxUnitsPerSide, sim.Units.Count);
        }

        [Test]
        public void DivisionGuaranteesSeveralCopiesAndFinishesFullRoundsBeforeBonusRolls()
        {
            salvia.divisionChance = 3.2f;
            match.maxUnitsPerSide = 12;
            for (int i = 0; i < 3; ++i) Put(Right, 1);
            Charge(Right, 5);
            var groups = cues.Where(e => e.Cue == EpisodeThreeCue.Division).GroupBy(e => e.UnitId).ToArray();
            Assert.AreEqual(3, groups.Length);
            Assert.IsTrue(groups.All(g => g.Count() == 3));
            Assert.AreEqual(12, sim.Units.Count);
            Assert.AreEqual(325, sim.RightSkill.StackPercent);
        }

        [Test]
        public void EvolutionPreservesHealthRatioButDoesNotTransferToDivision()
        {
            salvia.divisionChance = 1f;
            salvia.evolutionInterval = .1f;
            var boss = Put(Right, 4);
            var troop = Put(Right, 1);
            Hit(troop, 200);
            Step(5);
            Assert.AreSame(boss, troop.EvolutionOwner);
            Assert.AreEqual(1600, troop.CurrentHp);
            Assert.AreEqual(2000, troop.MaxHp);
            Assert.AreEqual(200, troop.Power);
            Charge(Right, 5);
            var clone = sim.Units.Single(u => u.IsSalviaTroop && u != troop);
            Assert.IsFalse(clone.IsEvolved);
            Assert.AreEqual(800, clone.CurrentHp);
            Assert.AreEqual(1000, clone.MaxHp);
            Hit(clone);
            Assert.AreEqual(2985, boss.CurrentHp);
            Hit(troop);
            Assert.AreEqual(2470, boss.CurrentHp);
            Assert.AreEqual(0, boss.ApplyHeal(300));
            Hit(boss);
            Assert.AreEqual(2470, boss.CurrentHp);
            Assert.IsFalse(boss.Targetable);
        }

        [Test]
        public void AllLivingMaritusPayForEachTroopAndOnlyItsOwnerPaysExtra()
        {
            salvia.evolutionInterval = .1f;
            salvia.evolutionLimit = 1;
            var first = Put(Right, 4);
            var second = Put(Right, 4);
            var a = Put(Right, 1);
            var b = Put(Right, 1);
            Step(5);
            Assert.AreSame(first, a.EvolutionOwner);
            Assert.AreSame(second, b.EvolutionOwner);
            var losses = new List<UnitDamagedEvent>();
            bus.Subscribe<UnitDamagedEvent>(e => { if (e.HitKind == HitEffectKind.LinkLoss) losses.Add(e); });
            Hit(Put(Left, 1));
            var ordinary = Put(Right, 2);
            Hit(ordinary, 10);
            Assert.IsEmpty(losses);
            Hit(ordinary);
            Hit(ordinary);
            Assert.AreEqual(2985f, first.CurrentHp);
            Assert.AreEqual(2985f, second.CurrentHp);
            Hit(a);
            Assert.AreEqual(2470f, first.CurrentHp);
            Assert.AreEqual(2970f, second.CurrentHp);
            Hit(b);
            Assert.AreEqual(2455f, first.CurrentHp);
            Assert.AreEqual(2455f, second.CurrentHp);
            CollectionAssert.AreEqual(new float[] { 15, 15, 515, 15, 15, 515 },
                losses.Select(e => e.DamageDealt).ToArray());
        }

        [Test]
        public void OrdinaryLossesCrossHalfOnceAndEachMaritusKeepsItsOwnHistory()
        {
            var early = Put(Right, 4);
            for (int i = 0; i < 99; ++i) Hit(Put(Right, 1));
            Assert.AreEqual(1515f, early.CurrentHp);
            Assert.IsFalse(early.MaritusPhaseTwo);
            var late = Put(Right, 4);
            Hit(Put(Right, 3));
            Assert.AreEqual(1500f, early.CurrentHp);
            Assert.IsTrue(early.MaritusPhaseTwo);
            Assert.AreEqual(2985f, late.CurrentHp);
            Assert.IsFalse(late.MaritusPhaseTwo);
            Hit(Put(Right, 1));
            Assert.AreEqual(1470f, early.CurrentHp);
            Assert.AreEqual(2970f, late.CurrentHp);
            Assert.AreEqual(1, cues.Count(e => e.Cue == EpisodeThreeCue.Link));
            for (int i = 0; i < 49; ++i) Hit(Put(Right, 1));
            Assert.IsFalse(early.IsAlive);
            Assert.AreEqual(2235f, late.CurrentHp, "A departing boss must not trigger another loss");
            Assert.IsFalse(late.MaritusPhaseTwo);
            Assert.AreEqual(1, cues.Count(e => e.Cue == EpisodeThreeCue.Link));
            for (int i = 0; i < 49; ++i) Hit(Put(Right, 1));
            Assert.AreEqual(1500f, late.CurrentHp);
            Assert.IsTrue(late.MaritusPhaseTwo);
            Assert.AreEqual(2, cues.Count(e => e.Cue == EpisodeThreeCue.Link));
        }

        [Test]
        public void CrossingLossUsesFirstRateAndTheNextDeathUsesEachBossCurrentRate()
        {
            salvia.firstPhaseLoss = .03f;
            salvia.linkedLoss = .02f;
            var early = Put(Right, 4);
            for (int i = 0; i < 17; ++i) Hit(Put(Right, 1));
            Assert.AreEqual(1470f, early.CurrentHp);
            Assert.IsTrue(early.MaritusPhaseTwo);
            var late = Put(Right, 4);
            Hit(Put(Right, 1));
            Assert.AreEqual(1410f, early.CurrentHp);
            Assert.AreEqual(2910f, late.CurrentHp);
            Assert.IsFalse(late.MaritusPhaseTwo);
        }

        [Test]
        public void MaritusRanksCurrentHpAndOnlyFillsVacantEvolutionSlots()
        {
            salvia.summonInterval = 60f;
            var boss = Put(Right, 4);
            match.rightFaction.roster[2].maxHp = 2000;
            var damagedBreeder = Put(Right, 3);
            Hit(damagedBreeder, 1450);
            var second = Put(Right, 2);
            Hit(second, 150);
            var first = Put(Right, 1);
            Hit(first, 50);
            Step(499);
            Assert.IsFalse(sim.Units.Any(u => u.IsEvolved));
            Step();
            CollectionAssert.AreEqual(new[] { first.UnitId, second.UnitId },
                cues.Where(e => e.Cue == EpisodeThreeCue.Evolve).Select(e => e.TargetId).ToArray());
            Assert.AreSame(boss, first.EvolutionOwner);
            Assert.AreSame(boss, second.EvolutionOwner);
            Assert.IsFalse(damagedBreeder.IsEvolved);
            Hit(first);
            Assert.AreEqual(2485, boss.CurrentHp);
            var replacement = Put(Right, 1);
            Step(499);
            Assert.IsFalse(replacement.IsEvolved);
            Step();
            Assert.AreSame(boss, replacement.EvolutionOwner);
            Assert.AreSame(boss, second.EvolutionOwner);
            Assert.IsFalse(damagedBreeder.IsEvolved);
            Assert.AreEqual(3, cues.Count(e => e.Cue == EpisodeThreeCue.Evolve));
        }

        [TestCase(FactionSide.Left)]
        [TestCase(FactionSide.Right)]
        public void MaritusHoldsAgainstBriefFrontChangesAndRetreatsAfterSustainedLoss(FactionSide side)
        {
            if (side == Left)
            {
                sim.Dispose();
                var original = match.leftFaction;
                match.leftFaction = match.rightFaction;
                match.rightFaction = original;
                sim = new BattleSimulation(match, bus, new DeterministicRng(8907));
            }
            salvia.summonInterval = salvia.evolutionInterval = 60f;
            var boss = Put(side, 4, 20);
            boss.Definition.moveSpeed = 2f;
            int sign = boss.ForwardDirection;
            float advanced = 20 + sign * 4;
            var back = Put(side, 1, 20 + sign * 2);
            var front = Put(side, 1, 20 + sign * 7);
            Step(14);
            Assert.AreEqual(20f, boss.X);
            Step(120);
            Assert.AreEqual(advanced, boss.X, .001f);
            Hit(front);
            Step(45);
            Assert.AreEqual(advanced, boss.X, .001f);
            var relief = Put(side, 1, 20 + sign * 7.5f);
            Step(100);
            Assert.AreEqual(advanced, boss.X, .001f);
            Hit(relief);
            Step(59);
            Assert.AreEqual(advanced, boss.X, .001f);
            Step(2);
            Assert.Less((boss.X - advanced) * sign, 0f);
            Step(130);
            Assert.AreEqual(back.X - sign * salvia.followDistance, boss.X, .001f);
            Hit(back);
            float held = boss.X;
            Step(90);
            Assert.AreEqual(held, boss.X);
        }

        [Test]
        public void MaritusSummonsBeforeEvolutionAndSwitchesToFiveSecondPairs()
        {
            var boss = Put(Right, 4);
            Step(499);
            Assert.AreEqual(1, sim.Units.Count);
            Step();
            Assert.AreEqual(2, sim.Units.Count(u => u.IsSalviaTroop));
            Assert.AreEqual(2, sim.Units.Count(u => u.IsEvolved));
            Assert.AreEqual(2, cues.Count(e => e.Cue == EpisodeThreeCue.Evolve));
            Step(1000);
            Assert.AreEqual(2, sim.Units.Count(u => u.IsEvolved));
            Assert.AreEqual(2, cues.Count(e => e.Cue == EpisodeThreeCue.Evolve));
            foreach (var troop in sim.Units.Where(u => u.IsEvolved).ToArray()) Hit(troop);
            Step(1000);
            Assert.AreEqual(2, sim.Units.Count(u => u.IsEvolved));
            Hit(sim.Units.First(u => u.IsEvolved));
            Assert.AreEqual(1455, boss.CurrentHp);
            Assert.IsTrue(boss.MaritusPhaseTwo);
            Assert.IsFalse(sim.Units.Any(u => u.IsAlive && u.IsEvolved));
            int count = sim.Units.Count(u => u.IsAlive);
            Step(249);
            Assert.AreEqual(count, sim.Units.Count(u => u.IsAlive));
            Step();
            Assert.AreEqual(count + 2, sim.Units.Count(u => u.IsAlive));
            Step(250);
            Assert.AreEqual(count + 4, sim.Units.Count(u => u.IsAlive));
            Assert.IsTrue(sim.Units.Where(u => u.IsSalviaTroop && u.IsAlive).All(u => u.MaritusStacks == 1));
            var late = Put(Right, 1);
            Assert.AreEqual(0, late.MaritusStacks);
            Step(3000);
            Assert.AreEqual(5, late.MaritusStacks);
            Assert.AreEqual(200f, late.Power);
            for (int i = 0; i < 48; i++) Hit(Put(Right, 1));
            Assert.AreEqual(15f, boss.CurrentHp, .001f);
            Hit(Put(Right, 1));
            Assert.IsFalse(boss.IsAlive);
            Assert.AreEqual(0, late.MaritusStacks);
        }

        [Test]
        public void TwoSourcesUseTheHighestLiveStackInsteadOfAddingThem()
        {
            salvia.lossesToLink = 1;
            salvia.evolutionLimit = 1;
            salvia.empowerInterval = salvia.evolutionInterval = .1f;
            var first = Put(Right, 4);
            Put(Right, 1);
            Put(Right, 1);
            Step(5);
            Hit(sim.Units.Single(u => u.EvolutionOwner == first));
            var second = Put(Right, 4);
            var receiver = Put(Right, 1);
            Step(10);
            Hit(sim.Units.Single(u => u.EvolutionOwner == second));
            Step(5);
            Assert.AreEqual(3, receiver.MaritusStacks);
            Assert.AreEqual(1455, first.CurrentHp, .001);
            Assert.AreEqual(1485, second.CurrentHp, .001);
            for (int i = 0; i < 49; ++i) Hit(Put(Right, 1));
            Assert.IsFalse(first.IsAlive);
            Assert.IsTrue(second.IsAlive);
            Assert.AreEqual(1, receiver.MaritusStacks);
        }

        [Test]
        public void TwoMaritusShareOneWaveAndNewTroopsJoinTheSameWindow()
        {
            Put(Right, 4);
            Step(250);
            Put(Right, 4);
            Step(249);
            Assert.IsFalse(cues.Any(e => e.Cue == EpisodeThreeCue.NeuralWave));
            Step();
            var late = Put(Right, 1);
            Assert.IsTrue(late.NeuralActive);
            Assert.IsTrue(sim.Units.Where(u => u.IsSalviaTroop).All(u => u.NeuralActive));
            Step(249);
            Assert.IsTrue(late.NeuralActive);
            Step();
            Assert.IsFalse(sim.Units.Any(u => u.NeuralActive));
            Assert.AreEqual(1, cues.Count(e => e.Cue == EpisodeThreeCue.NeuralWave));
            Step(250);
            Assert.IsTrue(late.NeuralActive);
            Assert.AreEqual(2, cues.Count(e => e.Cue == EpisodeThreeCue.NeuralWave));
        }

        [Test]
        public void FullArmyAndFullEvolutionSlotsDoNotSuppressNeuralWaves()
        {
            match.maxUnitsPerSide = 8;
            salvia.evolutionLimit = 6;
            Put(Right, 4);
            for (int i = 0; i < 7; ++i) Put(Right, 1);
            Step(1000);
            Assert.AreEqual(8, sim.Units.Count);
            Assert.AreEqual(6, sim.Units.Count(u => u.IsEvolved));
            Assert.AreEqual(6, cues.Count(e => e.Cue == EpisodeThreeCue.Evolve));
            Assert.AreEqual(2, cues.Count(e => e.Cue == EpisodeThreeCue.NeuralWave));
            Assert.AreEqual(7, sim.Units.Count(u => u.NeuralActive));
        }

        [Test]
        public void LinkedPhaseKeepsWaveScheduleAndLastCastSurvivesSourceDeath()
        {
            salvia.lossesToLink = 1;
            salvia.linkedLoss = .5f;
            var boss = Put(Right, 4);
            Step(550);
            Hit(sim.Units.First(u => u.IsEvolved));
            Assert.IsTrue(boss.MaritusPhaseTwo);
            Step(449);
            Assert.AreEqual(1, cues.Count(e => e.Cue == EpisodeThreeCue.NeuralWave));
            Step();
            Assert.AreEqual(2, cues.Count(e => e.Cue == EpisodeThreeCue.NeuralWave));
            Hit(sim.Units.First(u => u.IsAlive && u.IsSalviaTroop));
            Assert.IsFalse(boss.IsAlive);
            var late = Put(Right, 1);
            Step(249);
            Assert.IsTrue(late.NeuralActive);
            Step();
            Assert.IsFalse(late.NeuralActive);
            Put(Right, 4);
            Step(499);
            Assert.IsFalse(late.NeuralActive);
            Step();
            Assert.IsTrue(late.NeuralActive);
        }

        [Test]
        public void SameTickBossReplacementWaitsForPriorWaveThenChargesFullInterval()
        {
            salvia.lossesToLink = 1;
            salvia.linkedLoss = .5f;
            var boss = Put(Right, 4);
            Step(500);
            Hit(sim.Units.First(u => u.IsEvolved));
            Hit(sim.Units.First(u => u.IsSalviaTroop && u.IsAlive));
            Assert.IsFalse(boss.IsAlive);
            Put(Right, 4);
            var troop = Put(Right, 1);
            Assert.IsTrue(troop.NeuralActive);
            Step(250);
            Assert.IsFalse(troop.NeuralActive);
            Step(499);
            Assert.AreEqual(1, cues.Count(e => e.Cue == EpisodeThreeCue.NeuralWave));
            Step();
            Assert.AreEqual(2, cues.Count(e => e.Cue == EpisodeThreeCue.NeuralWave));
            Assert.IsTrue(troop.NeuralActive);
        }

        [Test]
        public void NeuralMeleeUsesEightPerTroopAndTwelvePerEvolutionOnlyInsideWave()
        {
            salvia.summonInterval = 100f;
            salvia.neuralWaveDuration = .2f;
            Put(Right, 4);
            Step(499);
            for (int i = 0; i < 3; ++i) Put(Right, 1);
            var target = Put(Left, 1, 19);
            Step(8);
            Assert.AreEqual(500, target.CurrentHp);
            Assert.AreEqual(32, target.NeuralDamage);
            Step(10);
            Assert.IsFalse(sim.Units.Any(u => u.NeuralActive));
        }

        [TestCase(480, 0)]
        [TestCase(499, 12)]
        public void NeuralProjectilesSnapshotAtLaunchEvenAcrossWaveBoundaries(int startTick, int amount)
        {
            salvia.summonInterval = 100;
            salvia.neuralWaveDuration = .5f;
            Put(Right, 4);
            Step(startTick);
            var shooter = Put(Right, 2, 25);
            var target = Put(Left, 1, 19);
            Step(8);
            Assert.AreEqual(amount > 0, shooter.NeuralActive);
            Assert.AreEqual(1, sim.Projectiles.Count);
            Step(36);
            Assert.AreEqual(amount == 0, shooter.NeuralActive);
            Assert.AreEqual(amount, target.NeuralDamage);
            Assert.AreEqual(amount > 0 ? 800 : 900, target.CurrentHp);
        }

        [Test]
        public void GathererLobsOneShotAndAllVictimsReceiveFullDamageAndNeuralBurst()
        {
            salvia.summonInterval = 100;
            Put(Right, 4);
            Step(499);
            Put(Right, 2, 25);
            var a = Put(Left, 1, 19);
            var b = Put(Left, 1, 19);
            var outside = Put(Left, 1, 18.5f);
            Call("AddNeural", a, 176f, "test");
            Call("AddNeural", b, 176f, "test");
            Step(8);
            var shot = sim.Projectiles.Single();
            Assert.IsFalse(shot.IsHoming);
            Assert.AreEqual(.3f, shot.SplashRadius);
            Assert.AreEqual(9.5f, shot.Speed);
            Assert.AreEqual((25 - shot.TargetX) * .36f, shot.ArcHeight, .001f);
            Step(36);
            Assert.AreEqual(188, a.NeuralDamage);
            Assert.AreEqual(188, b.NeuralDamage);
            Assert.AreEqual(800, b.CurrentHp);
            for (int i = 0; i < 200 && a.NeuralRecovery <= 0; i++) Step();
            Assert.AreEqual(200, a.CurrentHp);
            Assert.AreEqual(200, b.CurrentHp);
            Assert.AreEqual(3, a.ParalysisStacks);
            Assert.AreEqual(10, b.NeuralRecovery);
            Assert.AreEqual(1000, outside.CurrentHp);
            Assert.AreEqual(0, outside.NeuralDamage);
            Call("AddNeural", a, 15f, "test");
            Assert.AreEqual(0, a.NeuralDamage);
        }

        [Test]
        public void ParalysisInterruptsThreeImpactsWithoutSpendingBlades()
        {
            match.leftFaction.roster[3].attackInterval = 2.75f;
            match.leftFaction.roster[3].attackWindupRatio = (16f / 30f) / 2.75f;
            match.rightFaction.roster[0].attackDamage = 0f;
            var sword = Put(Left, 4);
            var enemy = Put(Right, 1, 21);
            for (int i = 0; i < 39; i++) Call("AddNeural", sword, 10f, "test");
            Assert.AreEqual(390f, sword.NeuralDamage);
            Assert.AreEqual(0, sword.ParalysisStacks);
            Call("AddNeural", sword, 10f, "test");
            Assert.AreEqual(600f, sword.CurrentHp);
            Step();
            for (int cycle = 1; cycle <= 3; ++cycle)
            {
                Assert.AreEqual(UnitActionPhase.Windup, sword.Phase);
                Assert.AreEqual(cycle, sword.AttackCycleId);
                Step(27); // 16/30 s of windup at 50 Hz.
                Assert.AreEqual(3 - cycle, sword.ParalysisStacks);
                Assert.AreEqual(.5f, sword.PalsyRemaining);
                Assert.AreEqual(0, sword.Stun);
                Assert.AreEqual(0, sword.PhaseTimer);
                Step(26);
                Assert.AreEqual(0, sword.PalsyRemaining);
                Assert.AreEqual(UnitActionPhase.InterruptedCooldown, sword.Phase);
                Assert.AreEqual(.52f, sword.PhaseTimer, .001f);
                Step(84);
                Assert.AreEqual(cycle, sword.AttackCycleId, "No early retry when the shake stops");
                Step();
                Assert.AreEqual(0, sword.PhaseTimer);
            }
            Assert.AreEqual(3, cues.Count(e => e.Cue == EpisodeThreeCue.Paralysis));
            Assert.AreEqual(4, sword.BladesRemaining);
            Assert.AreEqual(1000, enemy.CurrentHp);
            Assert.AreEqual(4, sword.AttackCycleId);
            Step(26);
            Assert.AreEqual(1000, enemy.CurrentHp);
            Step();
            Assert.AreEqual(3, sword.BladesRemaining);
            Assert.AreEqual(820, enemy.CurrentHp, .001f);
        }

        [Test]
        public void LongWindupIsInterruptedAtTwoSecondsEvenBeforeImpact()
        {
            match.leftFaction.roster[3].attackInterval = 4f;
            match.leftFaction.roster[3].attackWindupRatio = .8f;
            match.rightFaction.roster[0].attackDamage = 0f;
            var sword = Put(Left, 4);
            var target = Put(Right, 1, 21);
            Call("AddNeural", sword, 400f, "test");
            Step(100);
            Assert.AreEqual(3, sword.ParalysisStacks);
            Assert.AreEqual(UnitActionPhase.Windup, sword.Phase);
            Step();
            Assert.AreEqual(2, sword.ParalysisStacks);
            Assert.AreEqual(.5f, sword.PalsyRemaining);
            Assert.AreEqual(UnitActionPhase.InterruptedCooldown, sword.Phase);
            Assert.AreEqual(0f, sword.PhaseTimer);
            Step(39);
            Assert.AreEqual(1, sword.AttackCycleId);
            Step(2);
            Assert.AreEqual(2, sword.AttackCycleId);
            Assert.AreEqual(UnitActionPhase.Windup, sword.Phase);
            Assert.AreEqual(4, sword.BladesRemaining);
            Assert.AreEqual(1000, target.CurrentHp);
        }

        [Test]
        public void InterruptedProjectileClearsTheLockAndWaitsForANewTarget()
        {
            // Both phase boundaries fall between ticks: .101 s windup and .909 s cooldown.
            match.leftFaction.roster[1].attackInterval = 1.01f;
            var shooter = Put(Left, 2);
            var target = Put(Right, 1, 25);
            Step();
            Assert.AreEqual(target.UnitId, shooter.LockedTargetUnitId);
            Call("AddNeural", shooter, shooter.NeuralLimit, "test");
            Step(6);
            Assert.AreEqual(UnitActionPhase.InterruptedCooldown, shooter.Phase);
            Assert.AreEqual(0, shooter.LockedTargetUnitId);
            Assert.AreEqual(0, sim.Projectiles.Count);
            Hit(target);
            var replacement = Put(Right, 1, 26);
            Step(45);
            Assert.AreEqual(1, shooter.AttackCycleId);
            Assert.AreEqual(0, shooter.LockedTargetUnitId);
            Step();
            Assert.AreEqual(2, shooter.AttackCycleId);
            Assert.AreEqual(replacement.UnitId, shooter.LockedTargetUnitId);
            Assert.AreEqual(0, sim.Projectiles.Count);
        }

        [Test]
        public void ShortInterruptedCooldownCannotStartAnotherWindupDuringTheShake()
        {
            match.leftFaction.roster[0].attackInterval = .2f;
            var actor = Put(Left, 1);
            Put(Right, 1, 21);
            Call("AddNeural", actor, actor.NeuralLimit, "test");
            Step(4);
            Assert.AreEqual(.5f, actor.PalsyRemaining);
            Step(24);
            Assert.AreEqual(1, actor.AttackCycleId);
            Assert.AreEqual(UnitActionPhase.InterruptedCooldown, actor.Phase);
            Step();
            Assert.AreEqual(2, actor.AttackCycleId);
            Assert.AreEqual(UnitActionPhase.Windup, actor.Phase);
        }

        [Test]
        public void TuningRebasesWindupAndCooldownWithoutRestartingOrRefundingBlades()
        {
            var sword = Put(Left, 4);
            var target = Put(Right, 1, 21);
            Step(3);
            Assert.AreEqual(UnitActionPhase.Windup, sword.Phase);
            float elapsed = sword.PhaseTimer / sword.WindupSeconds;
            int cycle = sword.AttackCycleId;
            var previous = Snapshot();
            sword.Definition.attackInterval = 2f;
            invitation.bladeAttackBonus = .5f;
            sim.ApplyLiveTuning(previous);
            Assert.AreEqual(.2f, sword.WindupSeconds, .0001f);
            Assert.AreEqual(elapsed, sword.PhaseTimer / sword.WindupSeconds, .0001f);
            Assert.AreEqual(cycle, sword.AttackCycleId);
            Step(10);
            Assert.AreEqual(850f, target.CurrentHp, .001f);
            Assert.AreEqual(UnitActionPhase.Cooldown, sword.Phase);
            Assert.AreEqual(3, sword.BladesRemaining);
            elapsed = sword.PhaseTimer / sword.CooldownSeconds;
            previous = Snapshot();
            sword.Definition.attackInterval = .5f;
            invitation.blades = 0;
            sim.ApplyLiveTuning(previous);
            Assert.AreEqual(.45f, sword.CooldownSeconds, .0001f);
            Assert.AreEqual(elapsed, sword.PhaseTimer / sword.CooldownSeconds, .0001f);
            Assert.AreEqual(0, sword.BladesRemaining);
            Assert.AreEqual(100f, sword.Power);
            previous = Snapshot();
            invitation.blades = 6;
            sim.ApplyLiveTuning(previous);
            Assert.AreEqual(5, sword.BladesRemaining);
            Assert.AreEqual(150f, sword.Power);
            Assert.AreEqual(cycle, sword.AttackCycleId);
        }

        [Test]
        public void TuningKeepsTowerHealthCooldownPurgeAndSkillProgress()
        {
            Charge(Left, 22);
            Charge(Right, 3);
            Call("ApplyHitToBase", sim.RightBase, 5000f, HitEffectKind.MeleeSlash, null);
            Assert.IsTrue(sim.RightBase.HasTriggeredEmergencyPurge);
            sim.LeftBase.ApplyDamage(1000f);
            Step(2);
            var previous = Snapshot();
            float cooldown = sim.LeftBase.AttackCooldown;
            match.leftFaction.baseMaxHp = 5000;
            match.rightFaction.baseMaxHp = 10000;
            match.towerRangeOverride = 7;
            match.towerDamageOverride = 130;
            match.towerIntervalOverride = .75f;
            invitation.ballsRequired = 30;
            salvia.ballsRequired = 10;
            sim.ApplyLiveTuning(previous);
            Assert.AreEqual(3000, sim.LeftBase.CurrentHp, .001f);
            Assert.AreEqual(2000, sim.RightBase.CurrentHp, .001f);
            Assert.IsTrue(sim.RightBase.HasTriggeredEmergencyPurge);
            Assert.AreEqual(7, sim.RightBase.AttackRange);
            Assert.AreEqual(130, sim.LeftBase.AttackDamage);
            Assert.AreEqual(.75f, sim.RightBase.AttackInterval);
            Assert.AreEqual(cooldown * 3, sim.LeftBase.AttackCooldown, .0001f);
            Assert.AreEqual(1, sim.LeftSkill.RelicLevel);
            Assert.AreEqual(14, sim.LeftSkill.CurrentCharge);
            Assert.AreEqual(6, sim.RightSkill.CurrentCharge);
            Assert.IsFalse(cues.Any(e => e.Cue == EpisodeThreeCue.DivisionPulse));
            Charge(Left, 100);
            previous = Snapshot();
            invitation.ballsRequired = 3;
            sim.ApplyLiveTuning(previous);
            Assert.AreEqual(4, sim.LeftSkill.RelicLevel);
            Assert.AreEqual(2, sim.LeftSkill.CurrentCharge);
            Charge(Left, 10);
            Assert.AreEqual(8, sim.LeftSkill.RelicLevel);
            Assert.AreEqual(3, sim.LeftSkill.CurrentCharge);
            previous = Snapshot();
            invitation.ballsRequired = 5;
            sim.ApplyLiveTuning(previous);
            Assert.AreEqual(5, sim.LeftSkill.CurrentCharge);
            using (var restarted = new BattleSimulation(match, bus, new DeterministicRng(1)))
                Assert.AreEqual(.75f, restarted.LeftBase.AttackInterval);
        }

        [Test]
        public void TuningResizesRelicHitsAndReleaseDelaysButPreservesQueuedCount()
        {
            invitation.baseRelics[2] = 3;
            invitation.releaseInterval = .2f;
            Hit(Put(Left, 3));
            Step(5);
            var relic = sim.Units.Single(u => u.IsRelic);
            for (int i = 0; i < 7; ++i) Hit(relic);
            Assert.AreEqual(8, relic.CurrentHp);
            var previous = Snapshot();
            invitation.baseRelics[2] = 1;
            invitation.releaseInterval = .4f;
            relic.Definition.maxHp = 20f;
            sim.ApplyLiveTuning(previous);
            Assert.AreEqual(11, relic.CurrentHp);
            Assert.AreEqual(20, relic.MaxHp);
            Step(9);
            Assert.AreEqual(1, sim.Units.Count(u => u.IsRelic));
            Step();
            Assert.AreEqual(2, sim.Units.Count(u => u.IsRelic));
            Step(20);
            Assert.AreEqual(3, sim.Units.Count(u => u.IsRelic));
            Hit(Put(Left, 3));
            Step(45);
            Assert.AreEqual(4, sim.Units.Count(u => u.IsRelic));
        }

        [Test]
        public void TuningKeepsEvolutionRatiosVacanciesAndPerBossLossRules()
        {
            salvia.neuralWaveInterval = salvia.summonInterval = 2f;
            salvia.neuralWaveDuration = 1f;
            salvia.evolutionInterval = .2f;
            var first = Put(Right, 4);
            var a = Put(Right, 1);
            var b = Put(Right, 1);
            Hit(a, 200);
            Step(50);
            Assert.IsTrue(a.IsEvolved && b.IsEvolved);
            var previous = Snapshot();
            a.Definition.maxHp = 1500;
            first.Definition.maxHp = 6000;
            salvia.evolutionHp = 3;
            salvia.evolutionAttack = 2.5f;
            salvia.evolutionLimit = 1;
            salvia.lossesToLink = 1;
            salvia.firstPhaseLoss = .25f;
            salvia.linkedLoss = .25f;
            salvia.summonInterval = salvia.neuralWaveInterval = 4f;
            sim.ApplyLiveTuning(previous);
            Assert.AreEqual(4500, a.MaxHp);
            Assert.AreEqual(3600, a.CurrentHp, .001f);
            Assert.AreEqual(250, a.Power);
            Step(99);
            Assert.IsFalse(a.NeuralActive);
            Assert.AreEqual(2, sim.Units.Count(u => u.IsSalviaTroop));
            Step();
            Assert.IsTrue(a.NeuralActive);
            Assert.AreEqual(4, sim.Units.Count(u => u.IsSalviaTroop));
            Assert.AreEqual(2, sim.Units.Count(u => u.IsEvolved));
            Hit(a);
            Assert.AreEqual(4970, first.CurrentHp, .001f);
            Assert.IsFalse(first.MaritusPhaseTwo);
            var second = Put(Right, 4);
            Step(10);
            Hit(sim.Units.Single(u => u.EvolutionOwner == second));
            Assert.IsTrue(second.MaritusPhaseTwo);
            Assert.AreEqual(1500, second.CurrentHp);
            Assert.AreEqual(4940, first.CurrentHp);
            Hit(b);
            Assert.IsFalse(second.IsAlive);
            Assert.AreEqual(3910, first.CurrentHp, .001f);
        }

        [Test]
        public void TuningCapsExistingLinkedPowerAndUpdatesOnlyReleasedTroopsSpeed()
        {
            salvia.lossesToLink = 1;
            salvia.evolutionInterval = salvia.empowerInterval = .2f;
            salvia.releaseSpeedMultiplier = 1f;
            Put(Right, 4);
            var evolved = Put(Right, 1);
            Step(10);
            Hit(evolved);
            var receiver = Put(Right, 1);
            Hit(Put(Right, 3));
            Step(30);
            var childId = cues.Single(e => e.Cue == EpisodeThreeCue.Release).TargetId;
            var child = sim.Units.Single(u => u.UnitId == childId);
            Assert.AreEqual(3, receiver.MaritusStacks);
            Assert.AreEqual(3, child.MaritusStacks);
            var previous = Snapshot();
            salvia.attackPerStack = .5f;
            salvia.stackLimit = 2;
            salvia.releaseSpeedMultiplier = 3f;
            child.Definition.moveSpeed = receiver.Definition.moveSpeed = 1f;
            sim.ApplyLiveTuning(previous);
            Assert.AreEqual(2, receiver.MaritusStacks);
            Assert.AreEqual(200f, receiver.Power);
            Assert.AreEqual(200f, child.Power);
            Step(10);
            Assert.AreEqual(2, receiver.MaritusStacks);
            Assert.AreEqual(19.8f, receiver.X, .001f);
            Assert.AreEqual(19.4f, child.X, .001f);
        }

        [Test]
        public void TuningPreservesNeuralCapacityFractionRecoveryAndLiveWindow()
        {
            salvia.neuralWaveInterval = 2f;
            salvia.neuralWaveDuration = 1f;
            Put(Right, 4, 30);
            var sensor = Put(Right, 1, 30);
            var boss = Put(Left, 4);
            var troop = Put(Left, 1);
            var recovering = Put(Left, 3);
            Call("AddNeural", boss, 100f, "test");
            Call("AddNeural", troop, 120f, "test");
            Call("AddNeural", recovering, 200f, "test");
            Step(125);
            var previous = Snapshot();
            salvia.neuralLimit = 100f;
            salvia.neuralBossLimit = 800f;
            salvia.neuralRecovery = 4f;
            salvia.neuralWaveDuration = .4f;
            salvia.paralysisStacks = 2;
            sim.ApplyLiveTuning(previous);
            Assert.AreEqual(200, boss.NeuralDamage);
            Assert.AreEqual(60, troop.NeuralDamage);
            Assert.AreEqual(3f, recovering.NeuralRecovery, .001f);
            Assert.AreEqual(2, recovering.ParalysisStacks);
            Step(9);
            Assert.IsTrue(sensor.NeuralActive);
            Step();
            Assert.IsFalse(sensor.NeuralActive);
        }

        [Test]
        public void TuningDoesNotRewriteAProjectileAlreadyInFlight()
        {
            salvia.neuralWaveInterval = 2f;
            salvia.neuralWaveDuration = 1f;
            Put(Right, 4);
            Step(99);
            var shooter = Put(Right, 2, 25);
            var target = Put(Left, 1, 19);
            var bystander = Put(Left, 1, 18.5f);
            Step(8);
            var shot = sim.Projectiles.Single();
            var previous = Snapshot();
            shooter.Definition.projectileSpeed = 4f;
            shooter.Definition.projectileSplashRadius = .6f;
            shooter.Definition.projectileArcFactor = .2f;
            shooter.Definition.attackDamage = 120;
            salvia.neuralPerHit = 60;
            sim.ApplyLiveTuning(previous);
            Assert.AreSame(shot, sim.Projectiles.Single());
            Assert.AreEqual(9.5f, shot.Speed);
            Assert.AreEqual(.3f, shot.SplashRadius);
            Assert.AreEqual(Mathf.Abs(shot.StartX - shot.TargetX) * .36f, shot.ArcHeight, .001f);
            Step(36);
            Assert.AreEqual(900, target.CurrentHp);
            Assert.AreEqual(8, target.NeuralDamage);
            Assert.AreEqual(1000, bystander.CurrentHp);
            Step(20);
            var next = sim.Projectiles.Single();
            Assert.AreEqual(120, next.Damage);
            Assert.AreEqual(4f, next.Speed);
            Assert.AreEqual(.6f, next.SplashRadius);
            Assert.AreEqual(Mathf.Abs(next.StartX - next.TargetX) * .2f, next.ArcHeight, .001f);
        }

        [Test]
        public void EmergencyWaveAndFinalDefeatDoNotTriggerDeathSpawns()
        {
            Put(Left, 2, 39.9f);
            Put(Left, 4, 39.9f);
            Call("ApplyHitToBase", sim.RightBase, 5000f, HitEffectKind.MeleeSlash, null);
            Step(80);
            Assert.AreEqual(500, sim.RightBase.CurrentHp);
            Assert.AreEqual(0, cues.Count(e => e.Cue == EpisodeThreeCue.RelicBorn));
            Put(Right, 3);
            Call("ApplyHitToBase", sim.RightBase, 5000f, HitEffectKind.MeleeSlash, null);
            Step();
            Assert.IsTrue(sim.IsEnded);
            Assert.AreEqual(0, cues.Count(e => e.Cue == EpisodeThreeCue.Release));
        }
    }
}
