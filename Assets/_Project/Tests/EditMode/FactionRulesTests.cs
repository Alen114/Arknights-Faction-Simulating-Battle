using ArknightsPlinko.Battle;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ArknightsPlinko.Tests.EditMode
{
    public class FactionRulesTests
    {
        private MatchSetupSO setup;
        private BattleSimulation sim;
        private MatchEventBus bus;
        private UnitDefinitionSO dummy, stationaryKnight;

        [SetUp]
        public void Create()
        {
            setup = Object.Instantiate(AssetDatabase.LoadAssetAtPath<MatchSetupSO>(
                "Assets/_Project/ScriptableObjects/Matches/MatchSetup_Default.asset"));
            dummy = ScriptableObject.CreateInstance<UnitDefinitionSO>();
            dummy.maxHp = 20000;
            dummy.attackDamage = 0;
            dummy.moveSpeed = 0;
            bus = new MatchEventBus();
            sim = new BattleSimulation(setup, bus, new DeterministicRng(22));
        }

        [TearDown]
        public void Cleanup()
        {
            sim.Dispose();
            if (stationaryKnight != null) Object.DestroyImmediate(stationaryKnight);
            Object.DestroyImmediate(dummy);
            Object.DestroyImmediate(setup);
        }

        private void Step(int ticks)
        {
            for (int i = 0; i < ticks; ++i) sim.Tick(0.02f);
        }

        private void Activate(FactionSide side)
        {
            for (int i = 0; i < 10; ++i) bus.Publish(new SkillBallScoredEvent(side));
        }

        [Test]
        public void TowerLossEndsRevivalAndSummonsBeforeDeclaringWinner()
        {
            dummy.moveSpeed = 1;
            dummy.attackDamage = 10;
            sim.EnqueueSpawn(FactionSide.Left, dummy, .05f);
            sim.EnqueueSpawn(FactionSide.Right, setup.rightFaction.roster[3]);
            Step(1);
            sim.Units[0].MoveForward(1, sim.LaneLength, sim.LaneLength);
            var knight = sim.Units[1];
            knight.MoveForward(1, 9, sim.LaneLength);
            knight.ApplyDamage(knight.MaxHp);
            Activate(FactionSide.Right);
            sim.RightBase.ApplyDamage(sim.RightBase.MaxHp - 1);
            int deaths = 0;
            bus.Subscribe<UnitDiedEvent>(e => { Assert.AreEqual(FactionSide.Right, e.Side); deaths++; });
            bus.Subscribe<MatchEndedEvent>(e => Assert.AreEqual(5, deaths));
            Step(1);
            Assert.IsTrue(knight.Reviving);
            Assert.AreEqual(6, sim.Units.Count); // Attacker, knight, sponsor drone, three blades.
            Step(10);
            Assert.AreEqual(FactionSide.Left, sim.Winner);
            Assert.IsTrue(sim.Units[0].IsAlive);
            foreach (var unit in sim.Units)
                if (unit.Side == FactionSide.Right) Assert.AreEqual(UnitActionPhase.Dead, unit.Phase);
            Step(300);
            Assert.AreEqual(5, deaths);
            Assert.IsFalse(knight.SecondForm);
        }

        [Test]
        public void GrenadeHitsThenAmplifiesNextShotOnce()
        {
            dummy.moveSpeed = 1;
            sim.EnqueueSpawn(FactionSide.Left, setup.leftFaction.roster[3], 0.2f);
            sim.EnqueueSpawn(FactionSide.Right, dummy);
            Step(1);
            sim.Units[0].MoveForward(1, 10, 40);
            sim.Units[1].MoveForward(1, 15.5f, 40);
            dummy.moveSpeed = 0;
            Step(60);
            Assert.AreEqual(19885f, sim.Units[1].CurrentHp, 0.01f);
            Step(150);
            Assert.AreEqual(19747f, sim.Units[1].CurrentHp, 0.01f);
        }

        [Test]
        public void StealthDeniesTowerUntilExpiry()
        {
            sim.Dispose();
            setup.laneLength = 8;
            sim = new BattleSimulation(setup, bus, new DeterministicRng(22));
            sim.EnqueueSpawn(FactionSide.Left, dummy);
            Activate(FactionSide.Left);
            Step(390);
            Assert.AreEqual(20000f, sim.Units[0].CurrentHp);
            Step(45);
            Assert.Less(sim.Units[0].CurrentHp, 20000f);
        }

        [Test]
        public void SponsorWaitsForMeleeAndDoesNotActivateOnCharge()
        {
            Activate(FactionSide.Right);
            Step(80);
            Assert.IsFalse(sim.RightSkill.IsActive);
            dummy.moveSpeed = 30f;
            sim.EnqueueSpawn(FactionSide.Left, dummy);
            sim.EnqueueSpawn(FactionSide.Right, setup.rightFaction.roster[0], 0.1f);
            Step(200);
            Assert.IsTrue(sim.RightSkill.IsActive);
        }

        [Test]
        public void CloseSlamCleaveAndRageApplyToThreeTargetsOnly()
        {
            sim.EnqueueSpawn(FactionSide.Left, setup.leftFaction.roster[3]);
            dummy.moveSpeed = 1;
            for (int i = 0; i < 4; ++i) sim.EnqueueSpawn(FactionSide.Right, dummy);
            Step(1);
            var boss = sim.Units[0];
            boss.MoveForward(1, 10, 40);
            boss.ApplyDamage(1100);
            for (int i = 1; i <= 4; ++i) sim.Units[i].MoveForward(1, 21.5f, 40);
            dummy.moveSpeed = 0;
            Step(62);
            Assert.AreEqual(AttackMode.Slam, boss.Mode);
            Assert.IsTrue(boss.Enraged);
            Assert.AreEqual(1.25f, boss.AnimationSpeed);
            Assert.AreEqual(20000f - 286, sim.Units[1].CurrentHp, 0.01f);
            Assert.AreEqual(20000f - 214.5f, sim.Units[3].CurrentHp, 0.01f);
            Assert.AreEqual(20000f, sim.Units[4].CurrentHp);
        }

        [Test]
        public void HiddenArcherCanFireAndIsRevealedByNearbyEnemies()
        {
            dummy.moveSpeed = 1;
            sim.EnqueueSpawn(FactionSide.Left, setup.leftFaction.roster[1], 0.1f);
            sim.EnqueueSpawn(FactionSide.Right, dummy);
            Activate(FactionSide.Left);
            Step(1);
            var archer = sim.Units[0];
            var enemy = sim.Units[1];
            archer.MoveForward(1, 12, 40);
            enemy.MoveForward(1, 17, 40);
            dummy.moveSpeed = 0;
            Step(40);
            Assert.IsTrue(archer.Hidden);
            Assert.Less(enemy.CurrentHp, enemy.MaxHp);
            dummy.moveSpeed = 1;
            enemy.MoveForward(1, 5, 40);
            Step(1);
            Assert.IsFalse(archer.Hidden);
            enemy.MoveForward(1, -5, 40);
            Step(30);
            Assert.IsFalse(archer.Hidden);
            Step(25);
            Assert.IsTrue(archer.Hidden);
        }

        [Test]
        public void ArcherFiresOneRealArcAtStationaryDroneAndBuffExpires()
        {
            sim.EnqueueSpawn(FactionSide.Right, setup.rightFaction.roster[1], 0.1f);
            Step(1);
            var archer = sim.Units[0];
            archer.MoveForward(1, 14, 40);
            dummy.moveSpeed = 1;
            sim.EnqueueSpawn(FactionSide.Left, dummy);
            Step(1);
            sim.Units[1].MoveForward(1, 14, 40);
            dummy.moveSpeed = 0;
            Activate(FactionSide.Right);
            var drone = sim.Units[2];
            bool seen = false;
            for (int i = 0; i < 500 && !sim.RightSkill.IsActive; ++i)
            {
                Step(1);
                foreach (var shot in sim.Projectiles)
                {
                    if (!shot.IsSponsorShot) continue;
                    seen = true;
                    Assert.AreEqual(drone.X, shot.TargetX);
                    Assert.IsTrue(drone.Hovering);
                    Assert.IsFalse(shot.IsHoming);
                    Assert.Greater(shot.ArcHeight, 0);
                    Assert.IsFalse(sim.RightSkill.IsActive);
                }
            }
            Assert.IsTrue(seen);
            Assert.IsTrue(sim.RightSkill.IsActive);
            Assert.AreEqual(2f, sim.RightSkill.AttackSpeed);
            Assert.AreEqual(5f, sim.RightSkill.RemainingSeconds, 0.03f);
            Step(1);
            Assert.AreEqual(2f, archer.AnimationSpeed);
            Step(250);
            Assert.AreEqual(1f, sim.RightSkill.AttackSpeed);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void BloodKnightSweepsFrontOrDetonatesOneShotAtRange(bool second)
        {
            sim.EnqueueSpawn(FactionSide.Right, setup.rightFaction.roster[3], 0.1f);
            Step(1);
            var knight = sim.Units[0];
            knight.MoveForward(1, 13, 40);
            Assert.AreEqual(1800, knight.MaxHp);
            if (second)
            {
                knight.ApplyDamage(9999);
                Step(251);
                Assert.IsTrue(knight.SecondForm);
            }
            dummy.moveSpeed = 1;
            for (int i = 0; i < 5; i++) sim.EnqueueSpawn(FactionSide.Left, dummy);
            Step(1);
            dummy.moveSpeed = 1;
            int index = 0;
            foreach (var unit in sim.Units)
            {
                if (unit.Side != FactionSide.Left) continue;
                float distance = second ? 3.02f : 1.05f;
                float offset = index < 4 ? 0.28f * index : 2.6f;
                unit.MoveForward(1, knight.X - distance - offset - unit.X, 40);
                ++index;
            }
            dummy.moveSpeed = 0;
            if (second)
            {
                Assert.AreEqual(3f, knight.Reach);
                Step(1); // At 3.02 cells the knight must advance before attacking.
                Assert.AreEqual(UnitActionPhase.Move, knight.Phase);
                Step(1);
                Assert.AreEqual(UnitActionPhase.Windup, knight.Phase);
                Assert.AreEqual(AttackMode.BloodShot, knight.Mode);
            }
            int peak = 0;
            for (int i = 0; i < (second ? 92 : 15); ++i)
            {
                Step(1);
                peak = Mathf.Max(peak, sim.Projectiles.Count);
            }
            Assert.AreEqual(second ? 1 : 0, peak);
            index = 0;
            foreach (var unit in sim.Units)
            {
                if (unit.Side != FactionSide.Left) continue;
                float damage = index++ < 4 ? (second ? 280f : 230f) : 0;
                Assert.AreEqual(dummy.maxHp - damage, unit.CurrentHp, 0.01f);
            }
            Assert.AreEqual(5, index);
        }

        [Test]
        public void InterceptedBladesReduceRevivalAndSecondFormCanHeal()
        {
            sim.EnqueueSpawn(FactionSide.Right, setup.rightFaction.roster[3]);
            Step(1);
            BattleUnitState boss = sim.Units[0];
            boss.MoveForward(1, 7, 40);
            boss.ApplyDamage(9999);
            Step(2);
            Assert.AreEqual(4, sim.Units.Count);
            for (int i = 1; i < 4; i++) Assert.IsTrue(sim.Units[i].ApplyDamage(120).Killed);
            Step(250);
            Assert.AreEqual(630f, boss.CurrentHp, 0.01f);
            Step(600);
            Assert.AreEqual(730f, boss.CurrentHp, 0.01f);
        }

        // Keep targets inside skill range but outside melee range to isolate each cast.
        private void ArrangeBloodBind(int tier, int knights = 1, int targets = 1)
        {
            stationaryKnight = Object.Instantiate(setup.rightFaction.roster[3]);
            dummy.tier = tier;
            dummy.archetype = tier == 4 ? UnitArchetype.Boss : UnitArchetype.ShieldTank;
            dummy.moveSpeed = 1;
            for (int i = 0; i < targets; ++i) sim.EnqueueSpawn(FactionSide.Left, dummy);
            for (int i = 0; i < knights; ++i) sim.EnqueueSpawn(FactionSide.Right, stationaryKnight);
            Step(1);
            foreach (var u in sim.Units)
            {
                float x = u.Side == FactionSide.Left ? 17f : 22f;
                u.MoveForward(1, Mathf.Abs(x - u.X) / u.Definition.moveSpeed, sim.LaneLength);
            }
            dummy.moveSpeed = stationaryKnight.moveSpeed = 0;
        }

        [TestCase(3)]
        [TestCase(4)]
        public void BloodBindStartsImmediatelyAndHitsOncePerSecondForFiveSeconds(int tier)
        {
            ArrangeBloodBind(tier);
            var victim = sim.Units[0];
            Step(1);
            Assert.AreEqual(UnitActionPhase.Windup, sim.Units[1].Phase);
            Assert.AreEqual(AttackMode.BloodBind, sim.Units[1].Mode);
            Assert.AreEqual(0f, victim.Stun, "The cast still has a windup.");
            for (int i = 0; i < 100 && victim.Stun <= 0f; ++i) Step(1);
            Assert.AreEqual(5f, victim.Stun);
            Assert.AreEqual(5f, victim.Bleed);
            for (int tick = 1; tick <= 5; ++tick)
            {
                Step(49);
                Assert.Greater(victim.Stun, 0f);
                Assert.AreEqual(victim.MaxHp - (tick - 1) * 150f, victim.CurrentHp);
                Step(1);
                Assert.AreEqual(victim.MaxHp - tick * 150f, victim.CurrentHp);
            }
            Assert.AreEqual(0f, victim.Stun);
            Assert.AreEqual(0f, victim.Bleed);
            Step(349); // 11.98 seconds since impact, just before the 12-second cooldown ends.
            Assert.AreEqual(victim.MaxHp - 750f, victim.CurrentHp);
            Assert.AreEqual(UnitActionPhase.Move, sim.Units[1].Phase);
            Step(2);
            Assert.AreEqual(UnitActionPhase.Windup, sim.Units[1].Phase);
        }

        [TestCase(1)]
        [TestCase(2)]
        public void BloodBindSkipsLowTiersWithoutConsumingCooldown(int tier)
        {
            ArrangeBloodBind(tier);
            Step(500);
            Assert.AreEqual(0, sim.Units[1].AttackCycleId);
            dummy.tier = 3;
            Step(1);
            Assert.AreEqual(AttackMode.BloodBind, sim.Units[1].Mode);
            Assert.AreEqual(sim.Units[0].UnitId, sim.Units[1].LockedTargetUnitId);
        }

        [Test]
        public void BloodBindSkipsPendingAndRecentlyHitTargetsAcrossKnights()
        {
            ArrangeBloodBind(4, knights: 2);
            var victim = sim.Units[0];
            var waitingKnight = sim.Units[2];
            for (int i = 0; i < 360 && victim.Stun <= 0f; ++i) Step(1);
            Assert.AreEqual(5f, victim.Stun);
            Assert.AreEqual(0, waitingKnight.AttackCycleId);
            Step(499);
            Assert.AreEqual(0, waitingKnight.AttackCycleId);
            Assert.AreEqual(victim.MaxHp - 750f, victim.CurrentHp);
            Step(1);
            Assert.AreEqual(UnitActionPhase.Windup, waitingKnight.Phase);
            Assert.AreEqual(victim.UnitId, waitingKnight.LockedTargetUnitId);
        }

        [Test]
        public void SimultaneousBloodBindsChooseDifferentUnitsOfSameType()
        {
            ArrangeBloodBind(3, knights: 2, targets: 2);
            Step(1);
            Assert.AreEqual(sim.Units[0].UnitId, sim.Units[2].LockedTargetUnitId);
            Assert.AreEqual(sim.Units[1].UnitId, sim.Units[3].LockedTargetUnitId);
            Step(100);
            Assert.Greater(sim.Units[0].Stun, 0f);
            Assert.Greater(sim.Units[1].Stun, 0f);
        }

        [Test]
        public void SecondFormCanStartBloodBindAsSoonAsItRevives()
        {
            dummy.tier = 3;
            dummy.moveSpeed = 1f;
            sim.EnqueueSpawn(FactionSide.Left, dummy);
            sim.EnqueueSpawn(FactionSide.Right, setup.rightFaction.roster[3]);
            Step(1);
            var knight = sim.Units[1];
            knight.MoveForward(1, 12, sim.LaneLength);
            sim.Units[0].MoveForward(1, knight.X - 5f - sim.Units[0].X, sim.LaneLength);
            dummy.moveSpeed = 0f;
            knight.ApplyDamage(knight.MaxHp);
            Step(250);
            Assert.IsTrue(knight.SecondForm);
            Assert.AreEqual(UnitActionPhase.Windup, knight.Phase);
            Assert.AreEqual(AttackMode.BloodBind, knight.Mode);
            Assert.AreEqual(sim.Units[0].UnitId, knight.LockedTargetUnitId);
        }

        [Test]
        public void RevivedKnightIgnoresTowerShotsButDiesToEmergencyPurge()
        {
            sim.EnqueueSpawn(FactionSide.Right, setup.rightFaction.roster[3]);
            Step(1);
            var knight = sim.Units[0];
            knight.MoveForward(1, (knight.X - 4.5f) / knight.Definition.moveSpeed, sim.LaneLength);
            knight.ApplyDamage(knight.MaxHp);
            sim.LeftBase.ApplyDamage(sim.LeftBase.MaxHp - 600f);
            Step(250);
            float hp = knight.CurrentHp;
            int hits = 0, deaths = 0;
            bus.Subscribe<UnitDamagedEvent>(e => { if (e.UnitId == knight.UnitId) hits++; });
            bus.Subscribe<UnitDiedEvent>(e => { if (e.UnitId == knight.UnitId) deaths++; });
            int ticks = 0;
            while (!sim.LeftBase.HasTriggeredEmergencyPurge && ticks < 199)
            {
                Step(1);
                ticks++;
            }
            Assert.IsTrue(sim.LeftBase.HasTriggeredEmergencyPurge);
            Assert.IsTrue(knight.IsInvincible);
            Assert.AreEqual(0, hits);
            Assert.AreEqual(hp, knight.CurrentHp);
            Step(199 - ticks);
            Assert.IsFalse(knight.IsAlive);
            Assert.IsFalse(knight.IsInvincible);
            Assert.AreEqual(1, hits);
            Assert.AreEqual(1, deaths);
        }

        [Test]
        public void FirstDefeatRevivesOnceAfterFiveSeconds()
        {
            sim.EnqueueSpawn(FactionSide.Right, setup.rightFaction.roster[3]);
            Step(1);
            BattleUnitState boss = sim.Units[0];
            boss.MoveForward(1, 10, 40);
            Assert.IsFalse(boss.ApplyDamage(9999).Killed);
            Step(249);
            Assert.IsTrue(boss.Reviving);
            Assert.IsFalse(boss.IsInvincible);
            Step(1);
            Assert.IsTrue(boss.SecondForm && boss.IsInvincible && boss.Targetable);
            Assert.AreEqual(1170f, boss.CurrentHp, 0.1f);
            float x = boss.X;
            Step(199);
            Assert.Less(boss.X, x);
            Assert.IsTrue(boss.IsInvincible);
            Assert.AreEqual(0f, boss.ApplyDamage(9999).HpDamage);
            Assert.AreEqual(1170f, boss.CurrentHp, .1f);
            Step(1);
            Assert.IsFalse(boss.IsInvincible);
            Assert.IsTrue(boss.ApplyDamage(9999).Killed);
        }
    }
}
