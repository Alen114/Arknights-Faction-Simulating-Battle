using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using ArknightsPlinko.Battle;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Tests.EditMode
{
    public class BattleSimulationTests
    {
        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _created.Count; i++)
            {
                if (_created[i] != null) Object.DestroyImmediate(_created[i]);
            }
            _created.Clear();
        }

        [Test]
        public void ShieldTank_DamageAbsorbedByShieldFirstThenOverflowsToHp()
        {
            UnitDefinitionSO tankDef = CreateUnit("tank", UnitArchetype.ShieldTank, 500f, 100f, 10f, 2f, 1.5f, 1, 1f, 0f, 0.5f, 0f);
            BattleUnitState tank = new BattleUnitState(1, FactionSide.Left, tankDef, 5f, 0f, 0.8f);

            DamageResult first = tank.ApplyDamage(60f);
            Assert.AreEqual(60f, first.ShieldAbsorbed, 0.001f);
            Assert.AreEqual(0f, first.HpDamage, 0.001f);
            Assert.AreEqual(40f, tank.CurrentShield, 0.001f);
            Assert.AreEqual(500f, tank.CurrentHp, 0.001f);

            DamageResult second = tank.ApplyDamage(70f);
            Assert.AreEqual(40f, second.ShieldAbsorbed, 0.001f);
            Assert.AreEqual(30f, second.HpDamage, 0.001f);
            Assert.AreEqual(0f, tank.CurrentShield, 0.001f);
            Assert.AreEqual(470f, tank.CurrentHp, 0.001f);
        }

        [Test]
        public void MeleeMultiTargetAndKnockback_HitsNearestNAndClampsWithinLane()
        {
            MatchSetupSO setup = CreateMatchSetup(20f, 2500f);
            MatchEventBus bus = new MatchEventBus();
            BattleSimulation sim = new BattleSimulation(setup, bus, new DeterministicRng(7));

            UnitDefinitionSO boss = CreateUnit("boss", UnitArchetype.Boss, 2000f, 0f, 100f, 1f, 4f, 2, 10f, 5f, 0f, 0f);
            UnitDefinitionSO grunt = CreateUnit("grunt", UnitArchetype.Melee, 500f, 0f, 1f, 5f, 1f, 1, 0f, 0f, 0.5f, 0f);

            sim.EnqueueSpawn(FactionSide.Left, boss);
            sim.EnqueueSpawn(FactionSide.Right, grunt);
            sim.EnqueueSpawn(FactionSide.Right, grunt);
            sim.EnqueueSpawn(FactionSide.Right, grunt);

            // Step until boss reaches right side (x=20) and lands one attack
            bool landedAttack = false;
            bus.Subscribe<UnitDamagedEvent>(e =>
            {
                if (e.VictimSide == FactionSide.Right) landedAttack = true;
            });
            for (int i = 0; i < 150 && !landedAttack; i++)
            {
                sim.Tick(0.02f);
            }

            Assert.IsTrue(landedAttack, "Boss must reach right targets and land one attack.");

            int damagedCount = 0;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                BattleUnitState u = sim.Units[i];
                if (u.Side == FactionSide.Right)
                {
                    Assert.LessOrEqual(u.X, 20f, "Knockback must clamp within laneLength.");
                    Assert.GreaterOrEqual(u.X, 0f);
                    if (u.CurrentHp < 500f) damagedCount++;
                }
            }

            Assert.AreEqual(2, damagedCount, "maxTargets=2 must damage only 2 of the 3 stacked targets.");
            sim.Dispose();
        }

        [Test]
        public void RangedUnit_SpawnsProjectileThatTravelsAndDamagesOnArrival()
        {
            MatchSetupSO setup = CreateMatchSetup(15f, 2500f);
            MatchEventBus bus = new MatchEventBus();
            BattleSimulation sim = new BattleSimulation(setup, bus, new DeterministicRng(11));

            UnitDefinitionSO sniper = CreateUnit("sniper", UnitArchetype.Ranged, 200f, 0f, 50f, 1f, 20f, 1, 0f, 0f, 0f, 10f);
            UnitDefinitionSO dummy = CreateUnit("dummy", UnitArchetype.Melee, 300f, 0f, 0f, 5f, 1f, 1, 0f, 0f, 0f, 0f);

            sim.EnqueueSpawn(FactionSide.Left, sniper);
            sim.EnqueueSpawn(FactionSide.Right, dummy);

            // Advance just past windup (0.4s) so projectile spawns but hasn't crossed 15 units yet (needs 1.5s flight)
            for (int i = 0; i < 25; i++) sim.Tick(0.02f);
            Assert.GreaterOrEqual(sim.Projectiles.Count, 1, "Projectile should be in flight.");
            Assert.AreEqual(300f, sim.Units[1].CurrentHp, 0.001f, "Target must not take instant damage before projectile arrives.");

            // Advance 1.6s more so projectile hits
            for (int i = 0; i < 80; i++) sim.Tick(0.02f);
            Assert.Less(sim.Units[1].CurrentHp, 300f, "Target must take damage upon projectile impact.");
            sim.Dispose();
        }

        [Test]
        public void FactionSkill_TenSkillBallsStackAndActivateBuffThenExpire()
        {
            MatchEventBus bus = new MatchEventBus();
            StatBuffFactionSkillSO skill = Track(ScriptableObject.CreateInstance<StatBuffFactionSkillSO>());
            skill.ballsRequired = 10;
            skill.stackPercentPerBall = 2f;
            skill.baseDurationSeconds = 5f;
            skill.baseAttackBonusPercent = 20f;
            skill.stackToAttackRatio = 0.5f;
            skill.stackToDurationRatio = 1.0f;
            skill.moveSpeedBonusPercent = 15f;

            FactionSkillController ctrl = new FactionSkillController(FactionSide.Left, skill, bus);

            for (int i = 0; i < 9; i++)
            {
                ctrl.AddSkillBall();
                Assert.IsFalse(ctrl.IsActive);
            }

            ctrl.AddSkillBall();
            Assert.IsTrue(ctrl.IsActive);
            Assert.AreEqual(0, ctrl.CurrentCharge);
            Assert.AreEqual(20f, ctrl.StackPercent, 0.001f);
            // Attack mult = 1 + (20 + 20 * 0.5)/100 = 1.30; Duration = 5 * (1 + 0.2) = 6.0s
            Assert.AreEqual(1.30f, ctrl.AttackMultiplier, 0.001f);
            Assert.AreEqual(1.15f, ctrl.MoveSpeedMultiplier, 0.001f);
            Assert.AreEqual(6.0f, ctrl.RemainingSeconds, 0.001f);

            ctrl.Tick(6.1f);
            Assert.IsFalse(ctrl.IsActive);
            Assert.AreEqual(1f, ctrl.AttackMultiplier, 0.001f);
            Assert.AreEqual(1f, ctrl.MoveSpeedMultiplier, 0.001f);
        }

        [Test]
        public void BaseTowerDefeat_EmitsMatchEndedAndFreezesFurtherDamage()
        {
            MatchSetupSO setup = CreateMatchSetup(6f, 100f);
            MatchEventBus bus = new MatchEventBus();
            bool ended = false;
            FactionSide winner = FactionSide.Right;
            bus.Subscribe<MatchEndedEvent>(e => { ended = true; winner = e.Winner; });

            BattleSimulation sim = new BattleSimulation(setup, bus, new DeterministicRng(3));
            UnitDefinitionSO siege = CreateUnit("siege", UnitArchetype.Boss, 500f, 0f, 120f, 1f, 3f, 1, 5f, 0f, 0f, 0f);
            sim.EnqueueSpawn(FactionSide.Left, siege);

            for (int i = 0; i < 200; i++)
            {
                sim.Tick(0.02f);
            }

            Assert.IsTrue(ended);
            Assert.IsTrue(sim.IsEnded);
            Assert.AreEqual(FactionSide.Left, winner);
            Assert.AreEqual(0f, sim.RightBase.CurrentHp, 0.001f);
            sim.Dispose();
        }

        [Test]
        public void BaseTower_GramophoneArtsAttack_PrioritizesHighestMaxHpEnemyInRangeAndHealsAlly()
        {
            MatchSetupSO setup = CreateMatchSetup(16f, 2500f);
            MatchEventBus bus = new MatchEventBus();
            int towerShots = 0;
            int healEvents = 0;
            bus.Subscribe<TowerAttackedEvent>(e => { if (e.Side == FactionSide.Right) towerShots++; });
            bus.Subscribe<UnitHealedEvent>(e => { if (e.Side == FactionSide.Right) healEvents++; });

            BattleSimulation sim = new BattleSimulation(setup, bus, new DeterministicRng(17));

            // Spawn a fast low-HP grunt and a fast high-HP tank advancing toward RightBase (x=16)
            UnitDefinitionSO grunt = CreateUnit("grunt_low", UnitArchetype.Melee, 200f, 0f, 20f, 5f, 1.2f, 1, 8f, 0f, 0f, 0f);
            UnitDefinitionSO tank = CreateUnit("tank_high", UnitArchetype.Boss, 2000f, 0f, 10f, 5f, 1.2f, 1, 8f, 0f, 0f, 0f);
            UnitDefinitionSO rightAlly = CreateUnit("right_ally", UnitArchetype.Melee, 500f, 0f, 0f, 5f, 1.0f, 1, 0f, 0f, 0f, 0f);

            sim.EnqueueSpawn(FactionSide.Left, grunt);
            sim.EnqueueSpawn(FactionSide.Left, tank);
            sim.EnqueueSpawn(FactionSide.Right, rightAlly);

            // Pre-damage the right ally so the Gramophone has an injured ally to heal once both enter range
            sim.Tick(0.02f);
            sim.Units[2].ApplyDamage(150f);

            // Advance until both left units enter RightBase range (8.5f) and RightBase fires its Arts shot
            for (int i = 0; i < 160; i++)
            {
                sim.Tick(0.02f);
            }

            Assert.GreaterOrEqual(towerShots, 1, "Right L-44 Gramophone tower must fire Arts shot when enemy enters range.");
            Assert.GreaterOrEqual(healEvents, 1, "Right L-44 Gramophone tower must heal injured nearby ally.");
            Assert.Less(sim.Units[1].CurrentHp, 2000f, "Gramophone must prioritize and damage the highest MaxHp enemy (tank).");
            Assert.AreEqual(200f, sim.Units[0].CurrentHp, 0.001f, "Low-MaxHp grunt must not be prioritized over high-MaxHp tank.");
            sim.Dispose();
        }

        [Test]
        public void BothTowers_FireFourTimesAndHealOncePerSecond()
        {
            var bus = new MatchEventBus();
            var sim = new BattleSimulation(CreateMatchSetup(8f, 2500f), bus, new DeterministicRng(17));
            int leftShots = 0, rightShots = 0, heals = 0;
            bus.Subscribe<TowerAttackedEvent>(e =>
            {
                if (e.Fired)
                {
                    if (e.Side == FactionSide.Left) leftShots++;
                    else rightShots++;
                }
                if (e.HealedAlly) heals++;
            });
            var tank = CreateUnit("dummy", UnitArchetype.Melee, 4000f, 0f, 0f, 5f, 1f, 1, 0f, 0f, 0f, 0f);
            sim.EnqueueSpawn(FactionSide.Left, tank);
            sim.EnqueueSpawn(FactionSide.Right, tank);
            sim.Tick(.02f);
            foreach (var unit in sim.Units) unit.ApplyDamage(500f);
            for (int i = 1; i < 200; ++i) sim.Tick(.02f);
            Assert.AreEqual(16, leftShots);
            Assert.AreEqual(16, rightShots);
            Assert.AreEqual(8, heals, "Each tower should heal four times in four seconds.");
            sim.Dispose();
        }

        [Test]
        public void BaseTower_EmergencyPurgeAt500Hp_TriggersOnceWipesOnlyEnemiesAndPreservesAllies()
        {
            MatchSetupSO setup = CreateMatchSetup(10f, 2500f);
            MatchEventBus bus = new MatchEventBus();
            int purgeCount = 0;
            BaseEmergencyPurgeEvent lastPurge = default(BaseEmergencyPurgeEvent);
            bus.Subscribe<BaseEmergencyPurgeEvent>(e =>
            {
                if (e.DefendingSide == FactionSide.Right)
                {
                    purgeCount++;
                    lastPurge = e;
                }
            });

            BattleSimulation sim = new BattleSimulation(setup, bus, new DeterministicRng(29));
            UnitDefinitionSO siege = CreateUnit("siege_ranged", UnitArchetype.Ranged, 5000f, 0f, 2100f, 1.2f, 12f, 1, 0f, 0f, 0f, 15f);
            UnitDefinitionSO grunt = CreateUnit("left_grunt", UnitArchetype.Melee, 300f, 0f, 10f, 5f, 1f, 1, 5f, 0f, 0f, 0f);
            UnitDefinitionSO rightAlly = CreateUnit("right_defender", UnitArchetype.Melee, 800f, 0f, 0f, 5f, 1f, 1, 0f, 0f, 0f, 0f);

            // Spawn Left attackers: siege stays at x=0.25 while grunt advances toward RightBase (x=10)
            sim.EnqueueSpawn(FactionSide.Left, siege);
            sim.EnqueueSpawn(FactionSide.Left, grunt);

            // Step past windup (0.48s) so siege launches its projectile targeting RightBase
            for (int i = 0; i < 30; i++) sim.Tick(0.02f);
            Assert.GreaterOrEqual(sim.Projectiles.Count, 1, "Siege must have launched a base-targeted projectile.");

            // Spawn defending Right ally before projectile lands
            sim.EnqueueSpawn(FactionSide.Right, rightAlly);

            for (int i = 0; i < 100 && purgeCount == 0; i++)
            {
                sim.Tick(0.02f);
            }

            Assert.AreEqual(1, purgeCount, "Right base crossing 500 HP must trigger emergency purge once.");
            Assert.AreEqual(10f, lastPurge.OriginX, 0.001f, "Purge wave must radiate from defending base X.");
            Assert.Greater(lastPurge.WaveSpeed, 0f, "Purge wave must carry positive expansion speed.");
            Assert.Greater(lastPurge.MaxRadius, setup.laneLength, "Purge wave must span across the entire lane.");
            Assert.AreEqual(500f, sim.RightBase.CurrentHp, 0.001f, "First breach past 500 HP must clamp base HP to 500.");
            Assert.IsFalse(sim.IsEnded, "Match must continue after emergency purge.");

            // Immediately upon trigger, far-away siege (x=0.25, distance 9.75u) has NOT been reached by the shockwave yet
            BattleUnitState siegeState = sim.Units[0];
            BattleUnitState gruntState = sim.Units[1];
            Assert.IsTrue(siegeState.IsAlive, "Far-away enemy must stay alive until the expanding shockwave ring physically reaches it.");

            // Advance 0.22s (wave radius ~ 6.1u): closer grunt has been touched and killed while far siege is still untouched
            for (int i = 0; i < 11; i++) sim.Tick(0.02f);
            Assert.IsFalse(gruntState.IsAlive, "Closer enemy must trigger death as soon as the expanding shockwave ring reaches it.");
            Assert.IsTrue(siegeState.IsAlive, "Farther enemy must still wait until the shockwave reaches its X coordinate.");

            // Advance another 0.30s (wave radius ~ 13.9u > 10u): wave reaches far siege and sweeps full lane
            for (int i = 0; i < 15; i++) sim.Tick(0.02f);
            Assert.IsFalse(siegeState.IsAlive, "Farther enemy must die once the expanding shockwave ring sweeps across it.");

            // Verify all Left hostile units are dead while Right ally survived intact
            int aliveLeft = 0;
            int aliveRight = 0;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                if (!sim.Units[i].IsAlive) continue;
                if (sim.Units[i].Side == FactionSide.Left) aliveLeft++;
                else aliveRight++;
            }
            Assert.AreEqual(0, aliveLeft, "All enemy units must be wiped once the emergency shockwave finishes sweeping.");
            Assert.AreEqual(1, aliveRight, "Allied units of the defending base must survive emergency purge.");

            // Let shockwave finish completely, clear rightAlly, then send a second attacker: purge must NOT trigger a second time
            for (int i = 0; i < 15; i++) sim.Tick(0.02f);
            for (int i = 0; i < sim.Units.Count; i++)
            {
                if (sim.Units[i].Side == FactionSide.Right && sim.Units[i].IsAlive)
                {
                    sim.Units[i].ApplyDamage(9999f);
                }
            }
            sim.EnqueueSpawn(FactionSide.Left, siege);
            for (int i = 0; i < 180 && !sim.IsEnded; i++)
            {
                sim.Tick(0.02f);
            }

            Assert.AreEqual(1, purgeCount, "Emergency purge must never trigger a second time for the same base.");
            Assert.IsTrue(sim.IsEnded, "Second lethal push after purge must finish the match cleanly.");
            Assert.AreEqual(FactionSide.Left, sim.Winner);
            sim.Dispose();
        }

        [Test]
        public void AttackHit_DoesNotKnockBackVictim()
        {
            MatchSetupSO setup = CreateMatchSetup(30f, 2500f);
            MatchEventBus bus = new MatchEventBus();
            int rightDamagedCount = 0;
            bus.Subscribe<UnitDamagedEvent>(e =>
            {
                if (e.VictimSide == FactionSide.Right) rightDamagedCount++;
            });

            BattleSimulation sim = new BattleSimulation(setup, bus, new DeterministicRng(41));

            // Even with high knockbackForce configured on definition, combat hits must NOT knock back victims
            UnitDefinitionSO heavyBoss = CreateUnit("heavy_boss", UnitArchetype.Boss, 2000f, 0f, 120f, 2.0f, 3.0f, 2, 10.0f, 2.5f, 0f, 0f);
            UnitDefinitionSO stationaryTarget = CreateUnit("target_dummy", UnitArchetype.Melee, 500f, 0f, 0f, 5.0f, 1.0f, 1, 0f, 0f, 0f, 0f);

            sim.EnqueueSpawn(FactionSide.Left, heavyBoss, 0.30f);
            sim.EnqueueSpawn(FactionSide.Right, stationaryTarget, 0.50f);

            sim.Tick(0.02f);
            float initialTargetX = sim.Units[1].X;

            for (int i = 0; i < 300 && rightDamagedCount == 0; i++)
            {
                sim.Tick(0.02f);
            }

            Assert.GreaterOrEqual(rightDamagedCount, 1, "Boss must reach and damage stationary target.");
            Assert.Less(sim.Units[1].CurrentHp, 500f, "Target must take damage.");
            Assert.AreEqual(initialTargetX, sim.Units[1].X, 0.0001f, "Taking attack damage must NOT knock back the victim's position.");
            sim.Dispose();
        }

        [Test]
        public void MeleeDuel_SlowerWindupUnit_StillConnectsFirstSwingDamage()
        {
            // Wide 30u lane so both 9u Gramophone towers cannot interfere with the pure 1v1 melee clash at center (x=15)
            MatchSetupSO setup = CreateMatchSetup(30f, 2500f);
            MatchEventBus bus = new MatchEventBus();
            int leftDamagedCount = 0;
            int rightDamagedCount = 0;
            bus.Subscribe<UnitDamagedEvent>(e =>
            {
                if (e.VictimSide == FactionSide.Left) leftDamagedCount++;
                else rightDamagedCount++;
            });

            BattleSimulation sim = new BattleSimulation(setup, bus, new DeterministicRng(41));

            UnitDefinitionSO leftSoldier = CreateUnit("left_nsabr", UnitArchetype.Melee, 300f, 0f, 30f, 2.0f, 1.5f, 2, 5.0f, 0.40f, 0.1f, 0f);
            UnitDefinitionSO rightKnight = CreateUnit("right_nbkght", UnitArchetype.Melee, 300f, 0f, 32f, 2.05f, 1.5f, 2, 5.0f, 0.40f, 0.1f, 0f);

            sim.EnqueueSpawn(FactionSide.Left, leftSoldier, 0.40f);
            sim.EnqueueSpawn(FactionSide.Right, rightKnight, 0.44f);

            for (int i = 0; i < 300 && rightDamagedCount == 0; i++)
            {
                sim.Tick(0.02f);
            }

            Assert.AreEqual(1, rightDamagedCount, "Left melee unit must land its first strike.");
            Assert.AreEqual(1, sim.Units[1].AttackCycleId, "Right melee unit must already have started its first swing.");
            Assert.AreEqual(UnitActionPhase.Windup, sim.Units[1].Phase, "Right melee unit must still be in Windup.");

            // Advance 0.10s (past Right's 0.44s windup, nowhere near a 2nd attack cycle)
            for (int i = 0; i < 5; i++)
            {
                sim.Tick(0.02f);
            }

            Assert.AreEqual(1, sim.Units[1].AttackCycleId, "Right melee unit must land damage on its VERY FIRST swing.");
            Assert.GreaterOrEqual(leftDamagedCount, 1, "Slower melee attacker must connect damage cleanly on its first swing.");
            Assert.Less(sim.Units[0].CurrentHp, 300f, "Left unit must lose HP from Right melee unit's first swing.");
            Assert.Less(sim.Units[1].CurrentHp, 300f, "Right unit must lose HP from Left melee unit's first swing.");
            sim.Dispose();
        }

        [Test]
        public void MeleeUnit_TargetDiesMidWindupWithNoOtherEnemies_SkipsIdleCooldownAndResumesMoving()
        {
            MatchSetupSO setup = CreateMatchSetup(20f, 2500f);
            MatchEventBus bus = new MatchEventBus();
            BattleSimulation sim = new BattleSimulation(setup, bus, new DeterministicRng(43));

            UnitDefinitionSO attackerDef = CreateUnit("melee_atk", UnitArchetype.Melee, 300f, 0f, 35f, 2.5f, 1.5f, 1, 5f, 0.2f, 0f, 0f);
            UnitDefinitionSO fragileDef = CreateUnit("fragile_enemy", UnitArchetype.Melee, 50f, 0f, 0f, 5f, 1.0f, 1, 5f, 0f, 0f, 0f);

            sim.EnqueueSpawn(FactionSide.Left, attackerDef, 0.60f);
            sim.EnqueueSpawn(FactionSide.Right, fragileDef, 0.60f);

            // Step until Left melee enters Windup
            for (int i = 0; i < 150 && sim.Units.Count < 2; i++) sim.Tick(0.02f);
            BattleUnitState attacker = sim.Units[0];
            BattleUnitState fragile = sim.Units[1];
            for (int i = 0; i < 150 && attacker.Phase != UnitActionPhase.Windup; i++)
            {
                sim.Tick(0.02f);
            }
            Assert.AreEqual(UnitActionPhase.Windup, attacker.Phase, "Melee unit must enter Windup upon reaching target.");

            // Kill target mid-windup (simulating allied sniper / tower kill-steal)
            fragile.ApplyDamage(999f);
            float xAtCancel = attacker.X;

            // Advance just past the 0.60s windup (nowhere near the 1.90s cooldown!)
            for (int i = 0; i < 36; i++) sim.Tick(0.02f);

            Assert.AreEqual(UnitActionPhase.Move, attacker.Phase, "Whiffing on an already-dead target must skip Cooldown and resume Move immediately.");
            Assert.Greater(attacker.X, xAtCancel + 0.1f, "Melee unit must resume advancing forward right after empty-target windup ends.");
            sim.Dispose();
        }

        [Test]
        public void ParabolicArrow_ArcsInFlightAndCanBeDodgedByMovingTarget()
        {
            MatchSetupSO setup = CreateMatchSetup(30f, 2500f);
            MatchEventBus bus = new MatchEventBus();
            int detonations = 0;
            bool lastHitTarget = true;
            bus.Subscribe<ProjectileDetonatedEvent>(e =>
            {
                if (!e.IsTowerArtsShot)
                {
                    detonations++;
                    lastHitTarget = e.HitTarget;
                }
            });

            BattleSimulation sim = new BattleSimulation(setup, bus, new DeterministicRng(51));

            UnitDefinitionSO archer = CreateUnit("enemy_1182_flasrt_3", UnitArchetype.Ranged, 200f, 0f, 45f, 4.0f, 35f, 1, 0f, 0f, 0f, 10f);
            archer.projectileKind = ProjectileVisualKind.Arrow;
            // Fast runner moves away from launch snapshot X during the ~2.9s flight across 29.5u
            UnitDefinitionSO runner = CreateUnit("fast_runner", UnitArchetype.Melee, 300f, 0f, 0f, 5f, 1.0f, 1, 2.6f, 0f, 0f, 0f);

            sim.EnqueueSpawn(FactionSide.Right, runner, 0.50f);
            // Let runner step cleanly away from RightBase into open lane before archer opens fire
            for (int i = 0; i < 40; i++) sim.Tick(0.02f);
            sim.EnqueueSpawn(FactionSide.Left, archer, 0.20f);

            // Step until arrow spawns
            for (int i = 0; i < 20 && sim.Projectiles.Count == 0; i++) sim.Tick(0.02f);
            Assert.AreEqual(1, sim.Projectiles.Count, "Archer must spawn a parabolic arrow.");
            ProjectileState arrow = sim.Projectiles[0];
            Assert.IsFalse(arrow.IsHoming, "Unit arrows must be non-homing.");
            Assert.Greater(arrow.ArcHeight, 0.5f, "Unit arrows must fly along a parabolic arc.");
            Assert.AreEqual(ProjectileVisualKind.Arrow, arrow.VisualKind);

            float launchAngle = arrow.FlightAngleDeg;
            float launchY = arrow.VisualYOffset;
            float peakY = launchY;
            float endAngle = launchAngle;

            for (int i = 0; i < 220 && detonations == 0; i++)
            {
                sim.Tick(0.02f);
                if (sim.Projectiles.Count > 0)
                {
                    if (sim.Projectiles[0].VisualYOffset > peakY) peakY = sim.Projectiles[0].VisualYOffset;
                    endAngle = sim.Projectiles[0].FlightAngleDeg;
                }
            }

            Assert.Greater(peakY, launchY + 0.5f, "Parabolic arrow must climb visibly above launch height mid-flight.");
            Assert.Greater(launchAngle, 5f, "Arrow must launch angled upward.");
            Assert.Less(endAngle, -5f, "Arrow must plunge downward near landing.");
            Assert.AreEqual(1, detonations, "Arrow must land and publish ProjectileDetonatedEvent.");
            Assert.IsFalse(lastHitTarget, "Moving runner must dodge the non-homing parabolic arrow!");
            Assert.AreEqual(300f, sim.Units[0].CurrentHp, 0.001f, "Dodged arrow must deal zero damage.");
            sim.Dispose();
        }

        [Test]
        public void ParabolicArtilleryShell_HighArcNonHomingSplashDamagesClusterInBlastRadius()
        {
            MatchSetupSO setup = CreateMatchSetup(24f, 2500f);
            MatchEventBus bus = new MatchEventBus();
            int blastCount = 0;
            bus.Subscribe<ProjectileDetonatedEvent>(e =>
            {
                if (e.VisualKind == ProjectileVisualKind.ArtilleryShell) blastCount++;
            });

            BattleSimulation sim = new BattleSimulation(setup, bus, new DeterministicRng(57));

            UnitDefinitionSO mortar = CreateUnit("enemy_1024_mortar", UnitArchetype.Ranged, 200f, 0f, 60f, 4.0f, 25f, 1, 0f, 0.2f, 0f, 9.5f);
            mortar.projectileKind = ProjectileVisualKind.ArtilleryShell;
            mortar.projectileSplashRadius = 1.45f;

            // Two stationary enemies stacked near right spawn (inside 1.45u blast) + one far-running enemy who moves outside 1.45u
            UnitDefinitionSO clusterA = CreateUnit("cluster_a", UnitArchetype.Melee, 300f, 0f, 0f, 5f, 1.0f, 1, 0f, 0f, 0f, 0f);
            UnitDefinitionSO clusterB = CreateUnit("cluster_b", UnitArchetype.Melee, 300f, 0f, 0f, 5f, 1.0f, 1, 0f, 0f, 0f, 0f);
            UnitDefinitionSO escaper = CreateUnit("escaper", UnitArchetype.Melee, 300f, 0f, 0f, 5f, 1.0f, 1, 3.0f, 0f, 0f, 0f);

            sim.EnqueueSpawn(FactionSide.Left, mortar, 0.20f);
            sim.EnqueueSpawn(FactionSide.Right, clusterA);
            sim.EnqueueSpawn(FactionSide.Right, clusterB);
            sim.EnqueueSpawn(FactionSide.Right, escaper);

            for (int i = 0; i < 20 && sim.Projectiles.Count == 0; i++) sim.Tick(0.02f);
            Assert.AreEqual(1, sim.Projectiles.Count);
            Assert.AreEqual(ProjectileVisualKind.ArtilleryShell, sim.Projectiles[0].VisualKind);
            Assert.GreaterOrEqual(sim.Projectiles[0].ArcHeight, 1.35f, "Mortar shell must use a high lob arc.");
            Assert.AreEqual(1.45f, sim.Projectiles[0].SplashRadius, 0.001f);

            for (int i = 0; i < 200 && blastCount == 0; i++) sim.Tick(0.02f);

            Assert.AreEqual(1, blastCount, "Artillery shell must detonate on landing.");
            Assert.Less(sim.Units[1].CurrentHp, 300f, "Clustered enemy A inside 1.45u splash must take blast damage.");
            Assert.Less(sim.Units[2].CurrentHp, 300f, "Clustered enemy B inside 1.45u splash must also take splash damage.");
            Assert.AreEqual(300f, sim.Units[3].CurrentHp, 0.001f, "Escaping enemy who moved outside 1.45u splash must dodge the shell.");
            sim.Dispose();
        }

        [Test]
        public void GramophoneTower_StraightHomingFastPrecisionAttack_TracksMovingTargetWithoutArc()
        {
            Assert.AreEqual(.25f, BaseTowerState.DefaultAttackInterval);
            Assert.AreEqual(70f, BaseTowerState.DefaultAttackDamage);

            MatchSetupSO setup = CreateMatchSetup(16f, 2500f);
            MatchEventBus bus = new MatchEventBus();
            BattleSimulation sim = new BattleSimulation(setup, bus, new DeterministicRng(61));

            UnitDefinitionSO fastEnemy = CreateUnit("fast_enemy", UnitArchetype.Melee, 500f, 0f, 0f, 5f, 1.0f, 1, 5.5f, 0f, 0f, 0f);
            sim.EnqueueSpawn(FactionSide.Left, fastEnemy);

            // Advance until Left fastEnemy enters RightBase 9u range and RightBase fires its straight homing orb
            ProjectileState towerOrb = null;
            for (int i = 0; i < 160; i++)
            {
                sim.Tick(0.02f);
                if (sim.Projectiles.Count > 0 && sim.Projectiles[0].IsTowerArtsShot)
                {
                    towerOrb = sim.Projectiles[0];
                    break;
                }
            }

            Assert.IsNotNull(towerOrb, "Right L-44 Gramophone tower must fire an Arts shot.");
            Assert.IsTrue(towerOrb.IsHoming, "Gramophone tower shot must be precision lock-on homing.");
            Assert.AreEqual(0f, towerOrb.ArcHeight, 0.001f, "Gramophone tower shot must fly straight without parabolic arc.");

            // Advance until orb lands on the fast-moving enemy
            for (int i = 0; i < 60 && sim.Units[0].CurrentHp >= 500f; i++) sim.Tick(0.02f);
            Assert.Less(sim.Units[0].CurrentHp, 500f, "Precision homing Gramophone tower shot must reliably hit moving enemy.");
            sim.Dispose();
        }

        [Test]
        public void UnitDefinitionSO_ResolveProjectileKind_AutoMapsCrossbowArrowMortarAndArts()
        {
            UnitDefinitionSO ncbow = CreateUnit("enemy_1003_ncbow", UnitArchetype.Ranged, 150f, 0f, 30f, 2f, 7f, 1, 1f, 0f, 0f, 13f);
            ncbow.displayName = "弩手";
            UnitDefinitionSO archer = CreateUnit("enemy_1182_flasrt_3", UnitArchetype.Ranged, 150f, 0f, 30f, 2f, 9f, 1, 1f, 0f, 0f, 13f);
            archer.displayName = "青金，莫妮克";
            UnitDefinitionSO mortar = CreateUnit("enemy_1024_mortar", UnitArchetype.Ranged, 150f, 0f, 40f, 3f, 9f, 1, 1f, 0f, 0f, 9.5f);
            mortar.displayName = "炮手";
            UnitDefinitionSO wizard = CreateUnit("enemy_1011_wizard", UnitArchetype.Ranged, 150f, 0f, 30f, 3f, 6f, 1, 1f, 0f, 0f, 13f);
            wizard.displayName = "术师";

            Assert.AreEqual(ProjectileVisualKind.CrossbowBolt, UnitDefinitionSO.ResolveProjectileKind(ncbow));
            Assert.AreEqual(ProjectileVisualKind.Arrow, UnitDefinitionSO.ResolveProjectileKind(archer));
            Assert.AreEqual(ProjectileVisualKind.ArtilleryShell, UnitDefinitionSO.ResolveProjectileKind(mortar));
            Assert.AreEqual(ProjectileVisualKind.ArtsOrb, UnitDefinitionSO.ResolveProjectileKind(wizard));
        }

        private MatchSetupSO CreateMatchSetup(float laneLength, float baseHp)
        {
            MatchSetupSO setup = Track(ScriptableObject.CreateInstance<MatchSetupSO>());
            setup.laneLength = laneLength;
            setup.maxUnitsPerSide = 120;
            setup.leftFaction = CreateMinimalFaction("L", baseHp);
            setup.rightFaction = CreateMinimalFaction("R", baseHp);
            setup.plinkoConfig = Track(ScriptableObject.CreateInstance<PlinkoBoardConfigSO>());
            return setup;
        }

        private FactionDefinitionSO CreateMinimalFaction(string id, float baseHp)
        {
            FactionDefinitionSO f = Track(ScriptableObject.CreateInstance<FactionDefinitionSO>());
            f.factionId = id;
            f.factionName = id;
            f.baseMaxHp = baseHp;
            f.factionSkill = Track(ScriptableObject.CreateInstance<StatBuffFactionSkillSO>());
            f.roster = new UnitDefinitionSO[4];
            for (int i = 0; i < 4; i++)
            {
                f.roster[i] = CreateUnit(id + i, (UnitArchetype)i, 100f, 0f, 10f, 2f, 1.5f, 1, 1f, 0f, 0f, 0f);
            }
            return f;
        }

        private UnitDefinitionSO CreateUnit(string id, UnitArchetype arch, float hp, float shield, float atk, float interval, float range, int targets, float speed, float kb, float kbRes, float projSpeed)
        {
            UnitDefinitionSO u = Track(ScriptableObject.CreateInstance<UnitDefinitionSO>());
            u.unitId = id;
            u.displayName = id;
            u.archetype = arch;
            u.maxHp = hp;
            u.initialShield = shield;
            u.attackDamage = atk;
            u.attackInterval = interval;
            u.attackWindupRatio = 0.4f;
            u.attackRange = range;
            u.maxTargets = targets;
            u.moveSpeed = speed;
            u.knockbackForce = kb;
            u.knockbackResist = kbRes;
            u.projectileSpeed = projSpeed;
            u.visualScale = 1f;
            return u;
        }

        private T Track<T>(T obj) where T : Object
        {
            _created.Add(obj);
            return obj;
        }
    }
}
