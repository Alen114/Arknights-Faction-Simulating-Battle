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
    public class TerraEpisodeTests
    {
        private MatchSetupSO match;
        private BattleSimulation sim;
        private MatchEventBus bus;
        private DublinnSkillSO fire;
        private readonly List<UnitDefinitionSO> clones = new List<UnitDefinitionSO>();
        private readonly List<UnitDamagedEvent> hits = new List<UnitDamagedEvent>();

        [SetUp]
        public void Init()
        {
            match = Resources.Load<MatchSetupSO>("Episodes/EP02/MatchSetup_EP02");
            Assert.IsNotNull(match);
            Assert.IsTrue(MatchValidator.Validate(match, out var errors), string.Join(", ", errors));
            bus = new MatchEventBus();
            sim = new BattleSimulation(match, bus, new DeterministicRng(120));
            bus.Subscribe<UnitDamagedEvent>(hits.Add);
            fire = (DublinnSkillSO)match.leftFaction.factionSkill;
        }

        [TearDown]
        public void Clear()
        {
            sim?.Dispose();
            if (limitedMatch != null) Object.DestroyImmediate(limitedMatch);
            foreach (var clone in clones) Object.DestroyImmediate(clone);
            clones.Clear(); hits.Clear();
        }

        private void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++) sim.Tick(.02f);
        }

        private BattleUnitState Put(FactionSide side, int tier, float x, float hp = 0)
        {
            var unit = (side == Left ? match.leftFaction : match.rightFaction).roster[tier-1];
            if (hp > 0)
            {
                unit = Object.Instantiate(unit);
                clones.Add(unit);
                unit.ability = UnitAbility.None;
                unit.attackDamage = 0;
                unit.attackInterval = 100;
                unit.attackWindupRatio = .8f;
                unit.attackRange = 6;
                unit.maxHp = hp;
            }
            sim.EnqueueSpawn(side, unit);
            Step(1);
            var actor = sim.Units.Last(u => u.Definition == unit && u.Side == side);
            actor.MoveForward(Mathf.Abs(actor.X - x) / unit.moveSpeed, 1, sim.LaneLength);
            if (hp > 0) unit.moveSpeed = 0;
            return actor;
        }

        // Supply one deterministic impact without relying on the plinko RNG.
        private void Call(string name, params object[] args) =>
            typeof(BattleSimulation).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(sim, args);
        private void Hit(BattleUnitState target, float damage = 5000) =>
            Call("ApplyHitToUnit", target, damage, 0f, HitEffectKind.MeleeSlash, 1, null, null);
        private void Charge(FactionSide side, int n = 10)
        {
            for (int i = 0; i < n; i++) bus.Publish(new SkillBallScoredEvent(side));
        }

        [Test]
        public void SavedRosterAndNativeArtAreIndependentOfEpisodeOne()
        {
            var first = Resources.Load<MatchSetupSO>("Episodes/EP01/MatchSetup_EP01");
            Assert.AreNotSame(first.plinkoConfig, match.plinkoConfig);
            Assert.IsFalse(first.meleeHitsAllInReach);
            Assert.IsTrue(match.meleeHitsAllInReach);
            Assert.AreEqual(0, first.towerRangeOverride);
            Assert.AreEqual(8, sim.LeftBase.AttackRange);
            Assert.AreEqual(8, sim.RightBase.AttackRange);
            Assert.AreEqual(0, first.towerDamageOverride);
            Assert.AreEqual(27.5f, sim.LeftBase.AttackDamage);
            Assert.AreEqual(27.5f, sim.RightBase.AttackDamage);
            using (var original = new BattleSimulation(first, new MatchEventBus(), new DeterministicRng(120)))
            {
                Assert.AreEqual(70, original.LeftBase.AttackDamage);
                Assert.AreEqual(70, original.RightBase.AttackDamage);
            }
            Assert.AreEqual(.25f, sim.LeftBase.AttackInterval);
            Assert.IsTrue(match.leftFaction.roster.Concat(match.rightFaction.roster).All(unit => unit.attackRange < sim.LeftBase.AttackRange));
            Assert.AreEqual(JsonUtility.ToJson(first.plinkoConfig), JsonUtility.ToJson(match.plinkoConfig));
            var family = (SiracusaSkillSO)match.rightFaction.factionSkill;
            Assert.AreEqual(105, family.cleaner.attackDamage);
            foreach (var u in match.leftFaction.roster.Concat(match.rightFaction.roster).Append(family.cleaner))
            {
                Assert.NotNull(u.iconSprite, u.unitId);
                Assert.NotNull(u.spineAnimationMap.skeletonDataAsset, u.unitId);
                Assert.IsNull(u.bloodKnightSettings);
            }
            Assert.AreEqual(60, Resources.LoadAll<GameObject>("TerraFX").Length);
            Assert.AreEqual(UnitAbility.Eblana, match.leftFaction.roster[3].ability);
            Assert.AreEqual(UnitAbility.Zaaro, match.rightFaction.roster[3].ability);
        }

        [Test]
        public void BothRostersAndSponsoringSkillShareTheFloorOnlyInEpisodeTwo()
        {
            for (int tier = 1; tier <= 4; ++tier)
            {
                Put(Left, tier, 5);
                Put(Right, tier, 34);
            }
            Charge(Right, match.rightFaction.factionSkill.ballsRequired);
            Step(2);
            Assert.AreEqual(9, sim.Units.Count);
            Assert.IsTrue(sim.Units.All(u => u.VisualYOffset == 0));
            var first = Resources.Load<MatchSetupSO>("Episodes/EP01/MatchSetup_EP01");
            using (var original = new BattleSimulation(first, new MatchEventBus(), new DeterministicRng(120)))
            {
                foreach (var unit in first.leftFaction.roster) original.EnqueueSpawn(Left, unit);
                original.Tick(.02f);
                Assert.IsFalse(original.SingleLine);
                Assert.AreEqual(9, original.LeftBase.AttackRange);
                Assert.Greater(original.Units.Select(u => u.VisualYOffset).Distinct().Count(), 1);
            }
        }

        private MatchSetupSO limitedMatch;

        private void UseOptionalBossSlots()
        {
            sim.Dispose();
            limitedMatch = Object.Instantiate(match);
            limitedMatch.secondBossUnlockAtSeconds = 600;
            match = limitedMatch;
            sim = new BattleSimulation(match, bus, new DeterministicRng(120));
        }

        [TestCase(Left)]
        [TestCase(Right)]
        public void NaturalBossOrdersAreNeverBlockedByPopulationOrPurge(FactionSide side)
        {
            var boss = (side == Left ? match.leftFaction : match.rightFaction).roster[3];
            Assert.AreEqual(int.MaxValue, sim.BossLimit);
            int count = 0;
            bus.Subscribe<UnitSpawnedEvent>(evt => { if (evt.Definition == boss) ++count; });
            for (int i = 0; i < 3; ++i) sim.EnqueueSpawn(side, boss);
            Step(1);
            Assert.AreEqual(3, count);
            Call("ApplyHitToBase", side == Left ? sim.RightBase : sim.LeftBase,
                3000f, HitEffectKind.MeleeSlash, null);
            Assert.IsTrue(sim.CanDeployBoss(side));
            sim.EnqueueSpawn(side, boss);
            Step(1);
            Assert.AreEqual(4, count);
            Step(96);
            Assert.AreEqual(4, count);
            Assert.IsFalse(sim.Units.Any(u => u.Definition == boss && u.IsAlive));
        }

        [TestCase(Left)]
        [TestCase(Right)]
        public void EnemyTowerSweepHoldsQueuedBossButLetsInfantryThrough(FactionSide attacking)
        {
            UseOptionalBossSlots();
            var roster = (attacking == Left ? match.leftFaction : match.rightFaction).roster;
            var defending = attacking == Left ? Right : Left;
            sim.EnqueueSpawn(attacking, roster[3]);
            sim.EnqueueSpawn(attacking, roster[0]);
            Call("ApplyHitToBase", attacking == Left ? sim.RightBase : sim.LeftBase,
                3000f, HitEffectKind.MeleeSlash, null);
            int orders = 0;
            bus.Subscribe<UnitSpawnedEvent>(e => { if (e.Definition == roster[3]) ++orders; });
            Step(1);
            Assert.AreEqual(0, orders);
            Assert.AreSame(roster[0], sim.Units.Single().Definition);
            Assert.IsTrue(sim.CanDeployBoss(defending));
            Assert.IsFalse(sim.CanDeployBoss(attacking));
            Step(84);
            Assert.AreEqual(0, orders);
            Assert.IsTrue(hits.Any(h => h.HitKind == HitEffectKind.TowerPurge));
            Step(8);
            Assert.AreEqual(1, orders);
            var boss = sim.Units.Single(u => u.Definition == roster[3]);
            Assert.AreEqual(boss.MaxHp, boss.CurrentHp);
            Assert.IsFalse(sim.CanDeployBoss(attacking));
        }

        [Test]
        public void SimultaneousTowerSweepsHoldBothSidesOnlyUntilTheyPass()
        {
            UseOptionalBossSlots();
            Call("ApplyHitToBase", sim.LeftBase, 3000f, HitEffectKind.MeleeSlash, null);
            Call("ApplyHitToBase", sim.RightBase, 3000f, HitEffectKind.MeleeSlash, null);
            Step(84);
            Assert.IsFalse(sim.CanDeployBoss(Left));
            Assert.IsFalse(sim.CanDeployBoss(Right));
            Step(5);
            Assert.IsTrue(sim.CanDeployBoss(Left));
            Assert.IsTrue(sim.CanDeployBoss(Right));
        }

        [Test]
        public void BossSlotsIncludePendingOrdersAndUnlockPerTeamOnTheBattleClock()
        {
            UseOptionalBossSlots();
            Assert.AreEqual(1, sim.BossLimit);
            Assert.AreEqual(600f, match.secondBossUnlockAtSeconds);
            Step(Mathf.RoundToInt(match.secondBossUnlockAtSeconds / .02f) - 2);
            var leader = match.leftFaction.roster[3];
            var wolf = match.rightFaction.roster[3];
            sim.EnqueueSpawn(Left, leader);
            Assert.IsFalse(sim.CanDeployBoss(Left));
            Assert.IsTrue(sim.CanDeployBoss(Right));
            sim.EnqueueSpawn(Left, leader);
            sim.EnqueueSpawn(Right, wolf);
            sim.EnqueueSpawn(Left, match.leftFaction.roster[0]);
            Step(1);
            Assert.AreEqual(1, sim.BossLimit);
            Assert.AreEqual(3, sim.Units.Count, "Rejecting an extra boss must not hold infantry behind it.");
            Step(1);
            Assert.AreEqual(2, sim.BossLimit);
            for (int i = 0; i < 8; i++)
            {
                sim.EnqueueSpawn(Left, leader);
                sim.EnqueueSpawn(Right, wolf);
            }
            Step(1);
            Assert.AreEqual(2, sim.Units.Count(u => u.Definition == leader));
            Assert.AreEqual(2, sim.Units.Count(u => u.Definition == wolf));
            Hit(sim.Units.First(u => u.Definition == leader), 100000);
            Assert.IsTrue(sim.CanDeployBoss(Left));
            Assert.IsFalse(sim.CanDeployBoss(Right));
            sim.EnqueueSpawn(Left, leader);
            Assert.IsFalse(sim.CanDeployBoss(Left));
            Step(1);
            Assert.AreEqual(2, sim.Units.Count(u => u.IsAlive && u.Definition == leader));
            using (var first = new BattleSimulation(Resources.Load<MatchSetupSO>("Episodes/EP01/MatchSetup_EP01"),
                new MatchEventBus(), new DeterministicRng(10)))
                Assert.AreEqual(int.MaxValue, first.BossLimit);
        }

        private void Detonate(BattleUnitState host)
        {
            // Expire the seal through the same path as a natural cast.
            typeof(BattleUnitState).GetField("SealTime", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(host, .02f);
            Call("TickTerra", .02f);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void LeaderAcquiresAtSevenTilesButNotBeyond(bool dominion)
        {
            var target = Put(Right, 3, 23, 4000);
            var boss = Put(Left, 4, 15.9f);
            Assert.AreEqual(7f, boss.Reach);
            Assert.AreEqual(7f, fire.castRange);
            if (!dominion)
                typeof(BattleUnitState).GetField("CastDelay", BindingFlags.NonPublic | BindingFlags.Instance)
                    .SetValue(boss, 20f);
            Step(1);
            Assert.AreEqual(UnitActionPhase.Move, boss.Phase);
            boss.MoveForward((16f - boss.X) / boss.Definition.moveSpeed, 1, sim.LaneLength);
            Step(1);
            Assert.AreEqual(UnitActionPhase.Windup, boss.Phase);
            Assert.AreEqual(dominion ? AttackMode.Dominion : AttackMode.Normal, boss.Mode);
            Assert.AreEqual(target.UnitId, boss.LockedTargetUnitId);
        }

        [Test]
        public void DominionHitsEveryoneOnceThroughBothTwoTileEdges()
        {
            var host = Put(Right, 3, 20, 2000);
            var victims = new[] { host, Put(Right, 3, 20, 2000), Put(Right, 3, 20, 2000),
                Put(Right, 3, 18, 2000), Put(Right, 3, 22, 2000), Put(Right, 3, 21.8f, 2000) };
            var outside = Put(Right, 3, 22.01f, 2000);
            var ally = Put(Left, 3, 20, 2000);
            var bursts = new List<TerraEvent>();
            bus.Subscribe<TerraEvent>(e => { if (e.Cue == TerraCue.Detonate) bursts.Add(e); });
            Detonate(host);
            Assert.AreEqual(2f, bursts.Single().Radius);
            CollectionAssert.AreEquivalent(victims.Select(u => u.UnitId),
                hits.Where(h => h.HitKind == HitEffectKind.Dominion).Select(h => h.UnitId));
            foreach (var u in victims)
            {
                Assert.AreEqual(1700, u.CurrentHp);
                Assert.AreEqual(120, u.Burn);
            }
            Assert.AreEqual(2000, outside.CurrentHp);
            Assert.AreEqual(0, outside.Burn);
            Assert.AreEqual(2000, ally.CurrentHp);
        }

        [Test]
        public void DominionDealsThreeHundredAndChecksEachMeterIndependently()
        {
            var a = Put(Right, 3, 20, 1400);
            var b = Put(Right, 3, 20, 1400);
            Call("AddBurn", a, fire, 79f); Call("AddBurn", b, fire, 80f);
            Detonate(a);
            Assert.AreEqual(1100, a.CurrentHp);
            Assert.AreEqual(199, a.Burn);
            Assert.AreEqual(700, b.CurrentHp);
            Assert.AreEqual(10, b.Recovery);
            Step(499); Call("AddBurn", b, fire, 500f);
            Assert.AreEqual(430, b.CurrentHp);
            Step(1); Call("AddBurn", b, fire, 10f);
            Assert.AreEqual(400, b.CurrentHp);
            Assert.AreEqual(10, b.Burn);
            Assert.AreEqual(1, hits.Count(e => e.HitKind == HitEffectKind.Scorch));
        }

        [Test]
        public void ScorchTicksOnlyOnWholeSecondsOfTheRecoveryWindow()
        {
            var target = Put(Right, 3, 20, 2000);
            Call("AddBurn", target, fire, 200f);
            for (int second = 1; second <= 10; second++)
            {
                Step(49);
                Assert.AreEqual(1600 - 30 * (second - 1), target.CurrentHp);
                Assert.Greater(target.Recovery, 0f);
                Step(1);
                Assert.AreEqual(1600 - 30 * second, target.CurrentHp);
            }
            Assert.AreEqual(0, target.Recovery);
            Step(55);
            Assert.AreEqual(10, hits.Count(e => e.HitKind == HitEffectKind.ScorchTick && e.DamageDealt == 30));
            Assert.AreEqual(1, hits.Count(e => e.HitKind == HitEffectKind.Scorch));
            Detonate(target);
            Assert.AreEqual(1000, target.CurrentHp);
            Assert.AreEqual(120, target.Burn);
        }

        [Test]
        public void ScorchTicksConsumeShieldAndStopAtDeath()
        {
            var target = Put(Right, 1, 20, 430);
            Call("AddBurn", target, fire, 200f);
            typeof(BattleUnitState).GetMethod("SetShield", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(target, new object[] { 30f, 6f });
            Step(50);
            Assert.AreEqual(0, target.CurrentShield);
            Assert.AreEqual(30, target.CurrentHp);
            Step(50);
            Assert.IsFalse(target.IsAlive);
            Step(400);
            Assert.AreEqual(2, hits.Count(e => e.HitKind == HitEffectKind.ScorchTick));
        }

        [TestCase(2, 32f)]
        [TestCase(4, 170f)]
        [TestCase(4, 204f)]
        public void ScorchBonusChecksTheVictimWhenTheProjectileLands(int tier, float damage)
        {
            var target = Put(Right, 3, 20, 2000);
            var caster = Put(Left, tier, 16);
            Call("SpawnUnitProjectile", caster, target.X, 0f, damage, target.UnitId, false);
            Call("AddBurn", target, fire, 200f);
            Call("TickProjectiles", 1f);
            Assert.AreEqual(1600 - damage * 1.2f, target.CurrentHp, .001f);
            Assert.AreEqual(0, target.Burn);
        }

        [TestCase(HitEffectKind.Dominion, 300f)]
        [TestCase(HitEffectKind.Ignition, 45f)]
        public void ScorchBoostsOnlyTheAlreadyBurningVictimOfABlast(HitEffectKind kind, float power)
        {
            var burning = Put(Right, 3, 39, 2000);
            var fresh = Put(Right, 3, 39.5f, 2000);
            Call("AddBurn", burning, fire, 200f);
            Call("AddBurn", fresh, fire, 190f);
            if (kind == HitEffectKind.Dominion) Detonate(burning);
            else Call("Blast", Left, 39f, fire.deathRadius, int.MaxValue, power, fire.deathBurn, kind, burning);
            Assert.AreEqual(1600 - power * 1.2f, burning.CurrentHp, .001f);
            Assert.AreEqual(1600 - power, fresh.CurrentHp);
            float towerDamage = kind == HitEffectKind.Dominion ? power : 0f;
            Assert.AreEqual(sim.RightBase.MaxHp - towerDamage, sim.RightBase.CurrentHp);
        }

        [Test]
        public void ScorchBoostsTheLeadersSpearButNotOrdinaryMelee()
        {
            var target = Put(Right, 3, 20, 2000);
            var soldier = Put(Left, 1, 19);
            var leader = Put(Left, 4, 18.5f);
            Call("AddBurn", target, fire, 200f);
            Call("StrikeSpear", leader, false);
            Assert.AreEqual(leader.Power * 1.2f, hits.Last().DamageDealt, .001f);
            soldier.BeginWindup(target.UnitId);
            Call("ExecuteUnitAttack", soldier, 1f);
            Assert.AreEqual(soldier.Power, hits.Last().DamageDealt);
        }

        [Test]
        public void ScorchTickCanFinishBreakingTheWolfsFear()
        {
            var target = Put(Left, 3, 20, 2000);
            var wolf = Put(Right, 4, 24);
            Call("CastTerror", wolf);
            Call("AddBurn", wolf, fire, fire.bossLimit);
            Hit(wolf, 170);
            Step(49);
            Assert.IsTrue(target.Frightened);
            Step(1);
            Assert.AreEqual(wolf.MaxHp - 600, wolf.CurrentHp);
            Assert.IsFalse(target.Frightened);
        }

        [Test]
        public void ScorchBonusOnBothEmpoweredSpearHitsIsPerTarget()
        {
            var leader = Put(Left, 4, 18);
            var burning = Put(Right, 3, 19.5f, 3000);
            var fresh = Put(Right, 3, 19.7f, 3000);
            Hit(leader, leader.MaxHp * .55f);
            Call("StartTerraSkill", leader);
            Assert.IsTrue(leader.Kindled);
            Call("AddBurn", burning, fire, 200f);
            Call("StrikeSpear", leader, false);
            Call("StrikeSpear", leader, true);
            foreach (var kind in new[] { HitEffectKind.LeaderSweep, HitEffectKind.LeaderThrust })
            {
                Assert.AreEqual(leader.Power * 1.2f, hits.Single(h => h.HitKind == kind && h.UnitId == burning.UnitId).DamageDealt, .001f);
                Assert.AreEqual(leader.Power, hits.Single(h => h.HitKind == kind && h.UnitId == fresh.UnitId).DamageDealt, .001f);
            }
        }

        [Test]
        public void OneLifeAndTwoThresholdsEvenWithNoHpBar()
        {
            var small = Put(Right, 1, 20);
            var boss = Put(Right, 4, 23);
            Call("AddBurn", small, fire, 200f);
            Assert.IsFalse(small.IsAlive);
            Assert.AreEqual(400f, hits.Last().DamageDealt);
            Call("AddBurn", boss, fire, 399f);
            Assert.AreEqual(boss.MaxHp, boss.CurrentHp);
            Call("AddBurn", boss, fire, 1f);
            Assert.AreEqual(boss.MaxHp - 400, boss.CurrentHp);
            Hit(boss);
            var leader = Put(Left, 4, 20);
            Hit(leader);
            Step(400);
            Assert.IsFalse(sim.Units.Any());
        }

        [Test]
        public void OverlappingFireWaitsForCombatAndBreaksAnEliteOnTheSeventhSecond()
        {
            Charge(Left);
            Step(100);
            Assert.AreEqual(0, sim.Fields.Count);
            Put(Left, 1, 20, 5000);
            var target = Put(Right, 3, 20, 5000);
            Call("SmallFire", Left, 20f);
            Step(150);
            Assert.AreEqual(90, target.Burn);
            Step(199);
            Assert.AreEqual(180, target.Burn);
            Assert.AreEqual(5000, target.CurrentHp);
            Step(1);
            Assert.AreEqual(0, target.Burn);
            Assert.AreEqual(4600, target.CurrentHp);
            Assert.IsEmpty(sim.Fields);
            Step(180);
            Assert.AreEqual(4510, target.CurrentHp);
            Assert.AreEqual(1, hits.Count(h => h.HitKind == HitEffectKind.Scorch));
        }

        [Test]
        public void EmberCanBeExtinguishedOrReturnOnceAtHalfHp()
        {
            var soldier = Put(Left, 1, 20);
            Hit(soldier);
            Assert.IsTrue(soldier.IsEmber);
            Assert.AreEqual(5f, soldier.CurrentHp);
            for (int i = 0; i < 4; i++) Hit(soldier);
            Assert.IsTrue(soldier.IsAlive);
            Hit(soldier); Assert.IsFalse(soldier.IsAlive);
            var guard = Put(Left, 3, 20);
            Hit(guard);
            Assert.AreEqual(10f, guard.CurrentHp);
            for (int i = 0; i < 9; i++) Hit(guard);
            Step(249); Assert.IsTrue(guard.IsEmber);
            Assert.AreEqual(0, guard.VisualYOffset);
            Step(1); Assert.IsTrue(guard.Returned);
            Assert.AreEqual(0, guard.VisualYOffset);
            Assert.AreEqual(500f, guard.CurrentHp);
            Hit(guard);
            Assert.IsFalse(guard.IsAlive);
        }

        [Test]
        public void AshLosesStealthOnContactAndRegainsItAfterThreeSeconds()
        {
            var ash = Put(Left, 3, 18);
            Hit(ash);
            Assert.IsTrue(ash.Hidden);
            Assert.IsFalse(ash.Targetable);
            var blocker = Put(Right, 1, 19, 2000);
            float contact = ash.X;
            Step(12);
            Assert.AreEqual(contact, ash.X, .001f);
            Assert.IsTrue(ash.Targetable);
            Hit(blocker);
            Step(149);
            Assert.IsTrue(ash.Targetable);
            Assert.Greater(ash.X, contact);
            Step(1);
            Assert.IsTrue(ash.Hidden);
            Step(100);
            Assert.IsTrue(ash.Returned && ash.Targetable);
            Assert.IsFalse(ash.Hidden);
        }

        [Test]
        public void AFrontlinerLetsTheFamilyCasterHitExposedAsh()
        {
            var ash = Put(Left, 3, 18);
            Hit(ash);
            Put(Right, 2, 24);
            Step(36);
            Assert.IsTrue(ash.Hidden);
            Assert.AreEqual(10, ash.CurrentHp);
            Put(Right, 1, 19, 2000);
            Step(80);
            Assert.IsFalse(ash.Hidden);
            Assert.IsTrue(hits.Any(h => h.UnitId == ash.UnitId &&
                h.SourceDefinitionId == match.rightFaction.roster[1].unitId && h.DamageDealt == 1));
        }

        [Test]
        public void LeaderSacrificesAtMostTwoSoldiersAcrossTheLaneOnce()
        {
            var soldiers = new[] { Put(Left, 1, 1), Put(Left, 1, 30), Put(Left, 1, 6) };
            var boss = Put(Left, 4, 20);
            Hit(boss, boss.MaxHp * (1f - fire.sacrificeAt + .03f));
            Step(1);
            Assert.AreEqual(AttackMode.Sacrifice, boss.Mode);
            var marked = new[] { boss.LockedTargetUnitId, boss.SecondRitualTargetId };
            Step(39);
            Assert.AreEqual(420, boss.CurrentShield);
            CollectionAssert.AreEquivalent(marked, soldiers.Where(u => u.IsEmber).Select(u => u.UnitId));
            Step(310);
            Assert.AreEqual(0, boss.CurrentShield);
            Assert.AreEqual(2, soldiers.Count(u => u.Returned));
        }

        [Test]
        public void SacrificeSkipsEmbersAndOtherTiersAndCanUseJustOneSoldier()
        {
            var ash = Put(Left, 1, 20);
            Hit(ash);
            var guard = Put(Left, 3, 20);
            var boss = Put(Left, 4, 20);
            Hit(boss, boss.MaxHp * .4f);
            Step(5);
            Assert.AreEqual(0, boss.CurrentShield);
            var soldier = Put(Left, 1, 1);
            Step(40);
            Assert.AreEqual(210, boss.CurrentShield);
            Assert.IsTrue(ash.IsEmber && soldier.IsEmber);
            Assert.AreEqual(guard.MaxHp, guard.CurrentHp);
        }

        [Test]
        public void NewLifeTriggersPerIgniterEvenOnTheSameTickAndNeverPerLeader()
        {
            var first = Put(Left, 4, 18);
            var second = Put(Left, 4, 19);
            var a = Put(Left, 2, 15);
            var b = Put(Left, 2, 20);
            var c = Put(Left, 2, 22);
            Hit(a);
            Hit(b);
            Step(25);
            Assert.AreEqual(2, sim.Units.Count(u => u.IsEmber && u.Ability == UnitAbility.FlameSoldier));
            Assert.IsTrue(c.MarkedForNewLife);
            Hit(c);
            Step(25);
            Assert.AreEqual(3, sim.Units.Count(u => u.IsEmber));
            Hit(first);
            Hit(second);
            Hit(Put(Left, 2, 21));
            Step(25);
            Assert.AreEqual(3, sim.Units.Count(u => u.IsEmber));
        }

        [Test]
        public void LeaderSwitchesOnceWithoutHealingAndStrikesOnBothSpearKeys()
        {
            int arsons = 0;
            bus.Subscribe<TerraEvent>(e => { if (e.Cue == TerraCue.Kindle) arsons++; });
            var boss = Put(Left, 4, 18);
            var first = Put(Right, 3, 19.8f, 30000);
            var other = Put(Right, 3, 19.6f, 30000);
            var far = Put(Right, 3, 22.8f, 30000);
            typeof(BattleUnitState).GetField("CastDelay", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(boss, 20f);
            // All three test targets were placed after the boss; cancel any initial chain windup.
            boss.ResetToMoveAfterWhiff();
            Step(1);
            Assert.AreEqual(AttackMode.LeaderMelee, boss.Mode);
            Assert.AreEqual(29f / 30, boss.WindupSeconds, .001f);
            Step(47);
            Assert.IsFalse(hits.Any(e => e.HitKind == HitEffectKind.LeaderSpear));
            Step(3);
            Assert.AreEqual(2, hits.Count(e => e.HitKind == HitEffectKind.LeaderSpear));
            Assert.AreEqual(far.MaxHp, far.CurrentHp);
            Hit(boss, boss.MaxHp * .55f);
            float hp = boss.CurrentHp;
            Step(65);
            Assert.IsTrue(boss.Kindled);
            Assert.AreEqual(AttackMode.Kindle, boss.Mode);
            Step(67);
            Assert.AreEqual(1, arsons);
            Assert.AreEqual(hp, boss.CurrentHp);
            Assert.AreEqual(1, sim.Fields.Count);
            for (int i = 0; i < 100 && !hits.Any(e => e.HitKind == HitEffectKind.LeaderSweep); i++) Step(1);
            Assert.AreEqual(2, hits.Count(e => e.HitKind == HitEffectKind.LeaderSweep));
            Hit(first, 100000);
            Step(40);
            Assert.IsFalse(hits.Any(e => e.HitKind == HitEffectKind.LeaderThrust));
            Step(3);
            Assert.AreEqual(1, hits.Count(e => e.HitKind == HitEffectKind.LeaderThrust));
            Assert.Less(other.CurrentHp, other.MaxHp);
            Step(240);
            Assert.AreEqual(1, arsons);
            Hit(boss, 100000);
            Step(400);
            Assert.IsFalse(boss.IsAlive);
        }

        [Test]
        public void EmpoweredLeaderChainsTwoEnemiesAndSpreadsThreeSeparateProjectiles()
        {
            var boss = Put(Left, 4, 18);
            Hit(boss, boss.MaxHp * .6f);
            for (int i = 0; i < 4; ++i) Put(Right, 1, 21f + i * .35f, 8000);
            Step(155);
            Assert.AreEqual(2, sim.Units.Count(u => u.Sealed));
            Step(93);
            var shots = sim.Projectiles.Where(p => p.SourceUnitId == boss.UnitId).ToArray();
            Assert.AreEqual(3, shots.Length);
            Assert.AreEqual(3, shots.Select(p => p.TargetUnitId).Distinct().Count());
            foreach (var shot in shots) Assert.AreEqual(204f, shot.Damage, .001f);
            Step(15);
            var blasts = hits.Where(h => h.HitKind == HitEffectKind.Dominion).GroupBy(h => h.UnitId).ToArray();
            Assert.AreEqual(4, blasts.Length);
            Assert.IsTrue(blasts.All(group => group.Count() == 2));
        }

        [Test]
        public void EveryLeaderShotUsesCurrentPowerAndChecksScorchOnItsOwnVictim()
        {
            var boss = Put(Left, 4, 17);
            var first = Put(Right, 3, 20, 2000);
            var other = Put(Right, 3, 22, 2000);
            Call("StartWindup", boss, AttackMode.Normal, first.UnitId, false);
            Call("ExecuteUnitAttack", boss, 1f);
            Call("AddBurn", other, fire, fire.normalLimit);
            Call("TickProjectiles", 1f);
            Assert.AreEqual(2000 - 170, first.CurrentHp, .001f);
            Assert.AreEqual(2000 - 400 - 204, other.CurrentHp, .001f);
        }

        [Test]
        public void OnlySkillBallsChargeDebtAndOnlyOneCleanerExecutes()
        {
            Charge(Right, 9); Hit(Put(Right, 1, 30)); Step(150);
            Assert.AreEqual(9, sim.RightSkill.CurrentCharge);
            Charge(Right, 1);
            var first = sim.Units.Single(u => u.IsCleaner);
            Step(230); Assert.IsTrue(first.Hidden && !first.Executing);
            Put(Left, 3, first.X - 4, 8000);
            Step(25);
            Assert.IsTrue(first.Executing);
            Assert.AreEqual(180f, sim.Projectiles.First(p => p.SourceUnitId == first.UnitId).Damage);
            Charge(Right); Charge(Right); Step(120);
            Assert.AreEqual(2, sim.Units.Count(u => u.IsCleaner));
            Assert.AreEqual(1, sim.Units.Count(u => u.Executing));
            Assert.AreEqual(0, sim.RightSkill.CurrentCharge);
        }

        [Test]
        public void TowerDefeatClearsBothEffectTimersWithoutTakingAwayTheNextCharge()
        {
            Put(Left, 3, 21, 5000);
            Charge(Right, 12);
            var cleaner = sim.Units.Single(u => u.IsCleaner);
            cleaner.MoveForward(1, (cleaner.X - 25) / cleaner.Definition.moveSpeed, sim.LaneLength);
            Charge(Left, 13);
            Step(2);
            Assert.IsTrue(sim.LeftSkill.IsActive && sim.RightSkill.IsActive);
            for (int i = 0; i < 2; ++i)
                Call("ApplyHitToBase", sim.LeftBase, 3000f, HitEffectKind.MeleeSlash, null);
            Assert.IsTrue(sim.IsEnded);
            Assert.IsFalse(sim.LeftSkill.IsActive || sim.RightSkill.IsActive || cleaner.Executing);
            Assert.AreEqual(3, sim.LeftSkill.CurrentCharge);
            Assert.AreEqual(2, sim.RightSkill.CurrentCharge);
            Assert.IsEmpty(sim.Fields);
        }

        [Test]
        public void CleanerPicksTheLeaderThroughAFrontRankAndKeepsTheVictimAtImpact()
        {
            var front = Put(Left, 3, 21, 5000);
            var leader = Put(Left, 4, 20.94f);
            Charge(Right);
            var killer = sim.Units.Single(u => u.IsCleaner);
            killer.MoveForward(1, (killer.X - 25) / killer.Definition.moveSpeed, sim.LaneLength);
            Step(2);
            Assert.IsTrue(killer.Executing && killer.Hidden);
            Assert.AreEqual(leader.UnitId, killer.LockedTargetUnitId);
            Step(21);
            var shot = sim.Projectiles.Single(p => p.SourceUnitId == killer.UnitId);
            Assert.IsTrue(shot.IsExecution);
            Assert.AreEqual(leader.UnitId, shot.TargetUnitId);
            Step(12);
            Assert.AreEqual(leader.MaxHp - 180, leader.CurrentHp);
            Assert.AreEqual(front.MaxHp, front.CurrentHp);
            Assert.AreEqual(HitEffectKind.Execution, hits.Last().HitKind);
            Hit(killer, 100);
            Assert.AreEqual(killer.MaxHp - 85, killer.CurrentHp);
            Call("AddBurn", killer, fire, fire.normalLimit);
            Assert.AreEqual(killer.MaxHp - 485, killer.CurrentHp);
        }

        [Test]
        public void BlockingOrActualFlameRevealsCleanerThenStealthRestoresAfterOneSecond()
        {
            Charge(Right);
            var killer = sim.Units.Single(u => u.IsCleaner);
            killer.MoveForward(1, (killer.X - 25) / killer.Definition.moveSpeed, sim.LaneLength);
            var blocker = Put(Left, 3, 23.5f, 5000);
            Step(1);
            Assert.IsFalse(killer.Hidden);
            Hit(blocker, 10000);
            Step(49);
            Assert.IsFalse(killer.Hidden);
            Step(2);
            Assert.IsTrue(killer.Hidden);
            Call("AddBurn", killer, fire, fire.normalLimit);
            Call("SmallFire", Left, killer.X);
            Step(1);
            Assert.IsTrue(killer.InHostileFire && killer.Recovery > 0);
            Assert.IsFalse(killer.Hidden);
            Step(200);
            Assert.IsTrue(killer.Hidden && !killer.InHostileFire);
        }

        [Test]
        public void OnlyOnePaidExecutionAtATimeAndTheSecondWindowWaits()
        {
            Put(Left, 3, 20, 50000);
            Charge(Right);
            var first = sim.Units.Single(u => u.IsCleaner);
            first.MoveForward(1, 7.5f, sim.LaneLength);
            Step(10);
            Charge(Right);
            var second = sim.Units.Last(u => u.IsCleaner);
            second.MoveForward(1, 7.5f, sim.LaneLength);
            Step(45);
            Assert.IsTrue(first.Executing && !second.Executing);
            Assert.IsTrue(sim.RightSkill.IsActive);
            Step(365);
            Assert.IsFalse(first.Executing);
            Step(80);
            Assert.IsTrue(second.Executing);
            Assert.AreEqual(0, sim.RightSkill.CurrentCharge);
        }

        [Test]
        public void CarRequiresCloseContactAndUnloadsThreePassengers()
        {
            Hit(Put(Right, 3, 22)); Step(45);
            Assert.IsEmpty(sim.Units);
            var car = Put(Right, 3, 21);
            Put(Left, 1, 20, 5000); Step(2);
            Assert.IsTrue(car.CarEngaged);
            Hit(car); Step(34);
            Assert.AreEqual(3, sim.Units.Count(u => u.IsAlive && u.Ability == UnitAbility.FamilySoldier));
            Assert.IsTrue(sim.Units.All(u => u.VisualYOffset == 0));
        }

        [TestCase(true, 130)]
        [TestCase(false, 380)]
        public void TerrorAcceleratesAndStopsWhenWolfLosesSixHundred(bool interrupt, int expected)
        {
            int cages = 0;
            bus.Subscribe<TerraEvent>(e => { if (e.Cue == TerraCue.FearCage) cages++; });
            var a = Put(Left, 1, 20, 4000);
            var b = Put(Left, 2, 20, 4000);
            var wolf = Put(Right, 4, 24);
            Step(125);
            Assert.IsTrue(a.Frightened && b.Frightened);
            Assert.AreEqual(1, cages, "Fear uses one impact cue even when two opponents are caught.");
            if (interrupt) Hit(wolf, 600);
            Step(100);
            Assert.AreEqual(1, cages, "Damage ticks and interruptions cannot replay the capture sound.");
            foreach (var t in new[] { a, b })
            {
                Assert.IsFalse(t.Frightened);
                Assert.AreEqual(expected, hits.Where(e => e.UnitId == t.UnitId && e.HitKind == HitEffectKind.Terror).Sum(e => e.DamageDealt));
                var claws = hits.Where(e => e.UnitId == t.UnitId && e.SourceDefinitionId == wolf.Definition.unitId &&
                    e.HitKind != HitEffectKind.Terror).ToArray();
                CollectionAssert.AreEqual(new[] { HitEffectKind.ArtsBurst, HitEffectKind.WolfSecond,
                    HitEffectKind.ArtsBurst, HitEffectKind.WolfSecond }, claws.Select(e => e.HitKind));
                Assert.IsTrue(claws.All(e => e.DamageDealt == wolf.Power));
            }
        }

        [Test]
        public void TerrorTicksExactlyFourTimesEvenAfterOneScorchBurst()
        {
            var target = Put(Left, 3, 20f, 4000);
            var wolf = Put(Right, 4, 24f);
            Call("CastTerror", wolf);
            Call("AddBurn", wolf, fire, fire.bossLimit);
            Assert.AreEqual(wolf.MaxHp - 400f, wolf.CurrentHp);
            float[] Losses() => hits.Where(e => e.HitKind == HitEffectKind.Terror)
                .Select(e => e.DamageDealt).ToArray();
            Step(49);
            Assert.AreEqual(.65f, target.AnimationSpeed, .001f);
            Assert.IsEmpty(Losses());
            Step(150);
            Assert.IsTrue(target.Frightened);
            CollectionAssert.AreEqual(new[] { 50f, 80f, 110f }, Losses());
            Step(1);
            Assert.IsFalse(target.Frightened);
            Assert.AreEqual(1f, target.AnimationSpeed);
            CollectionAssert.AreEqual(new[] { 50f, 80f, 110f, 140f }, Losses());
        }

        [Test]
        public void MenaceOverridesFearAndOneScorchPlusTwoHundredReleasesAllTargets()
        {
            var troops = Enumerable.Range(0, 4).Select(i => Put(Left, 1, 20f - .1f * i, 4000)).ToList();
            var outside = Put(Left, 1, 16, 4000);
            var wolf = Put(Right, 4, 23);
            Hit(wolf, wolf.MaxHp * .45f);
            Step(22);
            Assert.AreEqual(3, troops.Count(t => t.Frightened));
            Assert.IsTrue(troops.All(t => Mathf.Approximately(.6f, t.AnimationSpeed)));
            Assert.AreEqual(1, outside.AnimationSpeed);
            Call("AddBurn", wolf, fire, fire.bossLimit);
            Hit(wolf, 199);
            Step(1);
            Assert.AreEqual(3, troops.Count(t => t.Frightened));
            Hit(wolf, 1);
            Step(1);
            Assert.IsFalse(troops.Any(t => t.Frightened));
            Assert.IsTrue(troops.All(t => Mathf.Approximately(.6f, t.AnimationSpeed)));
            Hit(wolf, 10000);
            Step(1);
            Assert.IsTrue(troops.All(t => t.AnimationSpeed == 1));
        }

        [Test]
        public void OverlappingWolvesDoNotStackAndOnlyTheCasterCanMaintainTerror()
        {
            var target = Put(Left, 3, 20, 4000);
            var caster = Put(Right, 4, 23);
            var other = Put(Right, 4, 23.5f);
            Hit(caster, caster.MaxHp - 500);
            Hit(other, other.MaxHp - 1830);
            Step(22);
            Assert.IsTrue(caster.Menacing && other.Menacing && target.Frightened);
            Assert.AreEqual(.6f, target.AnimationSpeed, .001f);
            Hit(caster, 500);
            Assert.IsFalse(target.Frightened, "Death stops fear even before the 600 HP threshold.");
            Step(1);
            Assert.AreEqual(.6f, target.AnimationSpeed, .001f);
            Hit(other, 2000);
            Step(1);
            Assert.AreEqual(1f, target.AnimationSpeed);
        }

        [TestCase(Left, 1)]
        [TestCase(Left, 3)]
        [TestCase(Right, 1)]
        [TestCase(Right, 3)]
        [TestCase(Left, 4)]
        [TestCase(Right, 4)]
        public void EveryMeleeStrikeCoversTheWholeFrontIncludingItsExactBoundary(FactionSide side, int tier)
        {
            var enemy = side == Left ? Right : Left;
            int sign = side == Left ? 1 : -1;
            bool spear = side == Left && tier == 4;
            var definition = (side == Left ? match.leftFaction : match.rightFaction).roster[tier - 1];
            float reach = spear ? fire.spearReach : definition.attackRange;
            BattleUnitState At(float distance) => Put(enemy, 1, 20f + distance * sign, 1000);
            var crowd = new[] { At(0f), At(.1f), At(.1f), At(.65f), At(reach * .8f), At(reach) };
            var outside = At(reach + .01f);
            var behind = At(-.01f);
            var ally = Put(side, 1, 20 + .25f * sign, 1000);
            var unit = Put(side, tier, 20);
            // The unit which triggered the windup has left. It has no special reach.
            unit.BeginWindup(outside.UnitId);
            if (spear) Call("StrikeSpear", unit, false);
            else Call("ExecuteUnitAttack", unit, 1f);
            var dealt = hits.Where(h => h.SourceDefinitionId == unit.Definition.unitId).ToArray();
            CollectionAssert.AreEquivalent(crowd.Select(u => u.UnitId), dealt.Select(h => h.UnitId));
            foreach (var victim in crowd) Assert.AreEqual(1000f - unit.Power, victim.CurrentHp, .001f);
            foreach (var skipped in new[] { outside, behind, ally }) Assert.AreEqual(1000f, skipped.CurrentHp);
        }

        [Test]
        public void NoMeleeWindupForSomeoneBehindTheAttacker()
        {
            Put(Right, 1, 19.8f, 1000);
            var unit = Put(Left, 1, 20f);
            Step(1);
            Assert.AreEqual(UnitActionPhase.Move, unit.Phase);
            Assert.Greater(unit.X, 20f);
        }

        [Test]
        public void EmpoweredSpearRechecksEveryEnemyWhenThrusting()
        {
            var group = Enumerable.Range(0, 6).Select(i => Put(Right, 1, 21f, 3000)).ToArray();
            var entering = Put(Right, 1, 22.3f, 3000);
            var leader = Put(Left, 4, 20f);
            Hit(leader, leader.MaxHp * .55f);
            Call("StartTerraSkill", leader);
            Assert.IsTrue(leader.Kindled);
            Call("StrikeSpear", leader, false);
            foreach (var target in new[] { entering, group[0] })
            {
                target.Definition.moveSpeed = 1f;
                target.MoveForward(1f, 1.2f, sim.LaneLength);
            }
            Call("StrikeSpear", leader, true);
            CollectionAssert.AreEquivalent(group.Select(u => u.UnitId),
                hits.Where(h => h.HitKind == HitEffectKind.LeaderSweep).Select(h => h.UnitId));
            CollectionAssert.AreEquivalent(group.Skip(1).Append(entering).Select(u => u.UnitId),
                hits.Where(h => h.HitKind == HitEffectKind.LeaderThrust).Select(h => h.UnitId));
        }

        [Test]
        public void BothClawsHitEveryEnemyInTheCrowdOnceAtFullPower()
        {
            var host = Put(Left, 1, 20, 1000);
            var crowd = new List<BattleUnitState> { host };
            for (int i = 0; i < 12; ++i)
                crowd.Add(Put(Left, 1 + i % 3, 18.625f + i * .25f, 1000));
            var ally = Put(Right, 1, 20.1f, 1000);
            var wolf = Put(Right, 4, 23);
            wolf.BeginWindup(host.UnitId);
            Call("StrikeWolf", wolf, false);
            Call("StrikeWolf", wolf, true);

            foreach (var kind in new[] { HitEffectKind.ArtsBurst, HitEffectKind.WolfSecond })
            {
                var contacts = hits.Where(e => e.SourceDefinitionId == wolf.Definition.unitId && e.HitKind == kind).ToList();
                CollectionAssert.AreEquivalent(crowd.Select(u => u.UnitId), contacts.Select(e => e.UnitId));
                Assert.IsTrue(contacts.All(e => e.DamageDealt == 158f));
            }
            foreach (var enemy in crowd) Assert.AreEqual(enemy.MaxHp - 316f, enemy.CurrentHp);
            Assert.AreEqual(ally.MaxHp, ally.CurrentHp);
        }

        [Test]
        public void SecondClawSamplesTheCrowdAgainAtImpact()
        {
            var front = Put(Left, 1, 20, 1000);
            var crossing = Put(Left, 1, 21.75f, 1000);
            var entering = Put(Left, 1, 17.25f, 1000);
            var wolf = Put(Right, 4, 22);
            wolf.BeginWindup(front.UnitId);
            Call("StrikeWolf", wolf, false);
            foreach (var target in new[] { crossing, entering })
            {
                target.Definition.moveSpeed = 1;
                target.MoveForward(.5f, 1, sim.LaneLength);
            }
            Call("StrikeWolf", wolf, true);
            Assert.AreEqual(front.MaxHp - 316, front.CurrentHp);
            Assert.AreEqual(crossing.MaxHp - 158, crossing.CurrentHp);
            Assert.AreEqual(entering.MaxHp - 158, entering.CurrentHp);
            Assert.AreEqual(HitEffectKind.ArtsBurst, hits.Single(h => h.UnitId == crossing.UnitId).HitKind);
            Assert.AreEqual(HitEffectKind.WolfSecond, hits.Single(h => h.UnitId == entering.UnitId).HitKind);
        }

        [Test]
        public void ClawCoversSeparatedRanksWithoutExtendingPastTheWolfReach()
        {
            var front = Put(Left, 1, 21, 1000);
            var edge = Put(Left, 1, 17.5f, 1000);
            var tooFar = Put(Left, 1, 17.45f, 1000);
            var wolf = Put(Right, 4, 22);
            wolf.BeginWindup(front.UnitId);
            Call("StrikeWolf", wolf, false);
            Assert.AreEqual(edge.MaxHp - 158f, edge.CurrentHp);
            Assert.AreEqual(tooFar.MaxHp, tooFar.CurrentHp);

            Assert.AreEqual(front.MaxHp - 158f, front.CurrentHp);
            wolf.BeginWindup(edge.UnitId);
            Call("StrikeWolf", wolf, true);
            Assert.AreEqual(front.MaxHp - 316f, front.CurrentHp);
            Assert.AreEqual(edge.MaxHp - 316f, edge.CurrentHp);
            Assert.AreEqual(tooFar.MaxHp, tooFar.CurrentHp);
        }

        [Test]
        public void WolfAdvancesFasterAndRepeatsBothClawsAtTheOriginalImpactFrames()
        {
            var wolf = Put(Right, 4, 28);
            float start = wolf.X;
            Step(50);
            Assert.AreEqual(2.34f, start - wolf.X, .001f);
            Assert.AreEqual(2.1f / 1.3f, wolf.Definition.attackInterval, .00001f);
            Assert.AreEqual(19f / 30f, wolf.WindupSeconds, .00001f);

            typeof(BattleUnitState).GetField("CastDelay", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(wolf, 20f);
            var target = Put(Left, 1, wolf.X - 4, 4000);
            Step(1);
            Assert.AreEqual(UnitActionPhase.Windup, wolf.Phase);
            var impacts = new List<int>();
            int tick = 0;
            bus.Subscribe<UnitDamagedEvent>(e => { if (e.UnitId == target.UnitId) impacts.Add(tick); });
            for (tick = 1; tick <= 135; tick++) Step(1);
            // 0.02 s simulation rounds the windup and recovery up separately.
            CollectionAssert.AreEqual(new[] { 32, 47, 114, 129 }, impacts);
            Assert.AreEqual(4000f - 4 * 158f, target.CurrentHp);
        }

        [Test]
        public void ClawSkipsHiddenEmbersAndRespectsTheGuardsFireReduction()
        {
            var front = Put(Left, 1, 20, 1000);
            var ember = Put(Left, 1, 19.8f);
            var guard = Put(Left, 3, 19.4f);
            var rear = Put(Left, 1, 19, 1000);
            var wolf = Put(Right, 4, 23);
            Hit(ember);
            Call("SmallFire", Left, guard.X);
            Step(1);
            Assert.IsTrue(ember.IsEmber && ember.Hidden && guard.NearFlame);
            float durability = ember.CurrentHp;
            wolf.BeginWindup(front.UnitId);
            Call("StrikeWolf", wolf, false);
            Assert.AreEqual(durability, ember.CurrentHp);
            Assert.AreEqual(guard.MaxHp - 79f, guard.CurrentHp, .001f);
            Assert.AreEqual(rear.MaxHp - 158f, rear.CurrentHp);
            Call("StrikeWolf", wolf, true);
            Assert.AreEqual(guard.MaxHp - 158f, guard.CurrentHp, .001f);
            Assert.AreEqual(rear.MaxHp - 316f, rear.CurrentHp);
        }

        [Test]
        public void GuardGainsFireReductionBetweenClawsOnlyWithinOneAndAHalfTilesOfTheEdge()
        {
            var guard = Put(Left, 3, 20);
            var wolf = Put(Right, 4, 24);
            Call("SmallFire", Left, guard.X - fire.smallWidth / 2f - 1.6f);
            Step(1);
            Assert.IsFalse(guard.NearFlame);
            Call("StrikeWolf", wolf, false);
            Assert.AreEqual(guard.MaxHp - 158f, guard.CurrentHp);
            Call("SmallFire", Left, guard.X - fire.smallWidth / 2f - 1.4f);
            Step(1);
            Assert.IsTrue(guard.NearFlame);
            Call("StrikeWolf", wolf, true);
            Assert.AreEqual(guard.MaxHp - 158f - 79f, guard.CurrentHp, .001f);
        }

        [Test]
        public void TerrorChoosesTheStrongestThreeAndDrainsLifeThroughShields()
        {
            var troops = Enumerable.Range(0, 4).Select(i => Put(Left, 1, 20f - i * .1f, 1000)).ToArray();
            for (int i = 0; i < troops.Length; ++i) troops[i].Definition.attackDamage = i + 1;
            var strongest = troops.Last();
            typeof(BattleUnitState).GetMethod("SetShield", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(strongest, new object[] { 210f, 6f });
            Put(Right, 4, 23f);
            Step(75);
            Assert.IsFalse(troops[0].Frightened);
            Assert.IsTrue(troops.Skip(1).All(u => u.Frightened));
            Assert.AreEqual(210f, strongest.CurrentShield);
            Assert.AreEqual(strongest.MaxHp - 50f, strongest.CurrentHp);
        }

        [Test]
        public void WolfFollowsThroughOnTheNextInfantrymanWhenFirstHitKills()
        {
            var weak = Put(Left, 1, 20, 110);
            var reserve = Put(Left, 1, 19.4f, 1200);
            var wolf = Put(Right, 4, 23);
            typeof(BattleUnitState).GetField("CastDelay", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(wolf, 20f);
            Step(36);
            Assert.IsFalse(weak.IsAlive);
            Assert.AreEqual(reserve.MaxHp - wolf.Power, reserve.CurrentHp);
            Step(14);
            Assert.AreEqual(reserve.MaxHp - 2 * wolf.Power, reserve.CurrentHp);
            Assert.AreEqual(HitEffectKind.WolfSecond, hits.Last().HitKind);
        }

        [Test]
        public void AClawSweepingDefendersNeverSplashesTheTower()
        {
            var a = Put(Left, 1, 1, 1000);
            var b = Put(Left, 1, .5f, 1000);
            var wolf = Put(Right, 4, 4);
            wolf.BeginWindup(a.UnitId);
            Call("StrikeWolf", wolf, false);
            Call("StrikeWolf", wolf, true);
            Assert.AreEqual(a.MaxHp - 316, a.CurrentHp);
            Assert.AreEqual(b.MaxHp - 316, b.CurrentHp);
            Assert.AreEqual(sim.LeftBase.MaxHp, sim.LeftBase.CurrentHp);
        }

        [TestCase(Left)]
        [TestCase(Right)]
        public void CasterBoltsUseStraightLinesWithoutHoming(FactionSide side)
        {
            var caster = Put(side, 2, side == Left ? 17 : 23);
            var enemy = side == Left ? Right : Left;
            var target = Put(enemy, 1, side == Left ? 23 : 17, 5000);
            Put(enemy, 1, side == Left ? 22 : 18, 5000);
            Call("StartWindup", caster, AttackMode.Normal, target.UnitId, false);
            Call("ExecuteUnitAttack", caster, 1f);
            var shots = sim.Projectiles.Where(p => p.SourceUnitId == caster.UnitId).ToArray();
            Assert.AreEqual(side == Left ? 1 : 2, shots.Length);
            foreach (var p in shots)
            {
                Assert.IsFalse(p.IsHoming);
                Assert.AreEqual(0f, p.ArcHeight);
                Assert.AreEqual(ProjectileState.DirectAimHeight, p.EndYOffset);
                float angle = p.FlightAngleDeg;
                for (int i = 0; i < 8; ++i)
                {
                    Assert.IsFalse(p.Advance(.02f));
                    Assert.AreEqual(Mathf.Lerp(p.StartYOffset, p.EndYOffset, p.FlightProgress), p.VisualYOffset, .0001f);
                    Assert.AreEqual(angle, p.FlightAngleDeg, .0001f);
                }
            }
        }

        [Test]
        public void IgniterAlreadyAimingAtTheTowerDoesNotShootANewArrival()
        {
            var unit = Put(Left, 2, sim.LaneLength - 6f);
            Call("StartWindup", unit, AttackMode.Normal, 0, true);
            Put(Right, 1, sim.LaneLength - 2, 1000);
            Call("ExecuteUnitAttack", unit, 1f);
            var shot = sim.Projectiles.Single(p => p.SourceUnitId == unit.UnitId);
            Assert.IsTrue(shot.TargetsBase);
            Assert.AreEqual(0, shot.ArcHeight);
            Assert.AreEqual(unit.Power, shot.Damage);
        }

        [TestCase(false, 1)]
        [TestCase(true, 1)]
        [TestCase(true, 2)]
        public void TowerCanUseASpareProjectileButNeverAddsAnExtraShot(bool leader, int enemies)
        {
            var side = leader ? Left : Right;
            float x = leader ? sim.LaneLength - 4.8f : 5f;
            var unit = Put(side, leader ? 4 : 2, x);
            for (int i = 0; i < enemies; ++i)
                Put(leader ? Right : Left, 1, leader ? sim.LaneLength - 1.4f : 1.4f, 5000);
            Call("StartWindup", unit, AttackMode.Normal, sim.Units.Last().UnitId, false);
            Call("ExecuteUnitAttack", unit, 1f);
            var shots = sim.Projectiles.Where(p => p.SourceUnitId == unit.UnitId).ToList();
            Assert.AreEqual(2, shots.Count);
            Assert.IsTrue(shots.All(p => leader ? p.ArcHeight > 0 : p.ArcHeight == 0));
            Assert.AreEqual(enemies, shots.Count(p => !p.TargetsBase));
            foreach (var p in shots) Assert.AreEqual(unit.Power, p.Damage, .001f);
        }

        [Test]
        public void AVolleyOutsideTowerRangeUsesOnlyUnitTargets()
        {
            var leader = Put(Left, 4, sim.LaneLength - match.leftFaction.roster[3].attackRange - 1f);
            var target = Put(Right, 1, sim.LaneLength - 4, 1500);
            Call("StartWindup", leader, AttackMode.Normal, target.UnitId, false);
            Call("ExecuteUnitAttack", leader, 1f);
            var shot = sim.Projectiles.Single(p => p.SourceUnitId == leader.UnitId);
            Assert.AreEqual(target.UnitId, shot.TargetUnitId);
            Assert.AreEqual(leader.Power, shot.Damage);
        }

        [Test]
        public void ASecondClawCanStrikeTheTowerWhenTheLastDefenderFalls()
        {
            var target = Put(Left, 1, 2, 85);
            var wolf = Put(Right, 4, 4);
            wolf.BeginWindup(target.UnitId);
            Call("StrikeWolf", wolf, false);
            Assert.IsFalse(target.IsAlive);
            Assert.AreEqual(sim.LeftBase.MaxHp, sim.LeftBase.CurrentHp);
            Call("StrikeWolf", wolf, true);
            Assert.AreEqual(sim.LeftBase.MaxHp - wolf.Power, sim.LeftBase.CurrentHp);
        }

        [Test]
        public void DominionHitsTheTowerOnceAtTwoTilesEvenWithACrowdedFrontLine()
        {
            var outside = Put(Right, 3, sim.RightBase.X - 2.01f, 4000);
            var edge = Put(Right, 3, sim.RightBase.X - 2, 4000);
            for (int i = 0; i < 4; i++) Put(Right, 3, edge.X, 4000);
            Detonate(outside);
            Assert.AreEqual(sim.RightBase.MaxHp, sim.RightBase.CurrentHp);
            Detonate(edge);
            Assert.AreEqual(sim.RightBase.MaxHp - 300, sim.RightBase.CurrentHp);
            Assert.AreEqual(12, hits.Count(e => e.HitKind == HitEffectKind.Dominion && e.DamageDealt == 300));
        }

        [Test]
        public void TwoProjectilesCannotDoubleHitOneOfTwoStackedTargets()
        {
            var first = Put(Left, 1, 20, 800);
            var second = Put(Left, 1, 20, 800);
            Put(Right, 2, 24);
            Step(45);
            Assert.AreEqual(776, first.CurrentHp);
            Assert.AreEqual(776, second.CurrentHp);
        }

        [Test]
        public void DeathOfTheHostDetonatesAtItsLastLocationOnlyOnce()
        {
            Put(Left, 4, 18);
            var host = Put(Right, 3, 22, 1000);
            var neighbor = Put(Right, 3, 22, 1000);
            Step(50);
            Assert.IsTrue(host.Sealed);
            Hit(host);
            Step(2);
            Assert.AreEqual(700, neighbor.CurrentHp);
            Assert.AreEqual(120, neighbor.Burn);
            Step(115);
            Assert.AreEqual(1, hits.Count(e => e.HitKind == HitEffectKind.Dominion));
        }

        [Test]
        public void NaturalDominionAndIgniterShotsResolveInActualCombat()
        {
            var target = Put(Right, 4, 22, 5000);
            Put(Left, 4, 18);
            Put(Left, 2, 18);
            Step(54);
            Assert.IsTrue(target.Sealed);
            Step(100);
            Assert.IsFalse(target.Sealed);
            Assert.AreEqual(1, hits.Count(e => e.HitKind == HitEffectKind.Dominion && e.DamageDealt == 300));
            Assert.GreaterOrEqual(target.Burn, 170f);
            Assert.IsNotEmpty(sim.Fields);
        }
    }
}
