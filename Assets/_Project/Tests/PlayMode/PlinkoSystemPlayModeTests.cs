using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;
using ArknightsPlinko.Plinko;

namespace ArknightsPlinko.Tests.PlayMode
{
    public class PlinkoSystemPlayModeTests
    {
        private readonly List<Object> _cleanup = new List<Object>();

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            TimeScaleController.ResetGlobalTime();
            for (int i = 0; i < _cleanup.Count; i++)
            {
                if (_cleanup[i] != null) Object.Destroy(_cleanup[i]);
            }
            _cleanup.Clear();
            yield return null;
        }

        [UnityTest]
        public IEnumerator PegExit_ContinuesToTheRimThenFadesWithoutAddingColliders()
        {
            var rig = CreateTestRig(new MatchEventBus(), out _, out _);
            rig.SetRunning(true);
            var tracks = rig.GetComponentsInChildren<PlinkoConveyorPegTrack>();
            Assert.AreEqual(2, tracks.Length);
            foreach (var track in tracks)
            {
                var exit = track.transform.Find("PegExit").GetComponent<SpriteRenderer>();
                Assert.IsNull(exit.GetComponent<Collider2D>());
                Assert.AreEqual(track.PegCount, track.GetComponentsInChildren<CircleCollider2D>().Length);
                track.ResetTrack();
                Assert.IsFalse(exit.enabled);
                bool reachedEdge = false, faded = false;
                float previous = Mathf.Abs(track.EvaluateLocalPosition(1f).x);
                for (float time = 0f; time < 3f; time += Time.fixedDeltaTime)
                {
                    yield return new WaitForFixedUpdate();
                    if (!exit.enabled)
                    {
                        if (reachedEdge) break;
                        continue;
                    }
                    float x = Mathf.Abs(exit.transform.localPosition.x);
                    Assert.GreaterOrEqual(x, previous);
                    Assert.LessOrEqual(x, PlinkoBoardGenerator.BoardWidth * .5f);
                    previous = x;
                    if (x < 3.65f) Assert.AreEqual(1f, exit.color.a, .001f);
                    if (x > 3.70f) reachedEdge = true;
                    if (exit.color.a > 0f && exit.color.a < .95f) faded = true;
                }
                Assert.IsTrue(reachedEdge && faded);
                Assert.IsFalse(exit.enabled);
            }
        }

        [UnityTest]
        public IEnumerator UpperSlots_ClosedLoopRoutesSkillSplitAndUnitBallsCorrectly()
        {
            MatchEventBus bus = new MatchEventBus();
            int skillScored = 0;
            bus.Subscribe<SkillBallScoredEvent>(_ => skillScored++);

            FactionPlinkoRig rig = CreateTestRig(bus, out PlinkoBoardConfigSO cfg, out FactionDefinitionSO _);
            rig.SetRunning(true);

            for (int i = 0; i < 3; i++)
            {
                float x = PlinkoBoardGenerator.GetUpperSlotCenterLocalX(i);
                rig.ForceSpawnUpperBall(new Vector2(x, 0.85f), Vector2.down * 4.5f);
            }

            // Wait for SKILL, SPLIT, and UNIT hits to trigger (SPLIT sends 2 balls visibly along bottom rail back into upper cannon!)
            float waited = 0f;
            while (waited < 0.25f && (skillScored == 0 || rig.LowerQueuedCount == 0 || rig.ActiveSplitReturnCount < 2))
            {
                waited += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
            }

            Assert.GreaterOrEqual(skillScored, 1, "Ball dropped into SKILL slot must emit SkillBallScoredEvent.");
            Assert.GreaterOrEqual(rig.LowerQueuedCount, 1, "UNIT slot must transfer ball to lower CargoUnits queue.");
            Assert.GreaterOrEqual(rig.ActiveSplitReturnCount, 2, "SPLIT hit must send 2 return orbs gliding along the bottom rail back to the upper cannon.");

            // Wait for both slower return orbs (~0.88s + 0.14s stagger) to reach upper cannon and immediately burst-fire 2 balls
            float transitWait = 0f;
            while (transitWait < 1.35f && (rig.ActiveSplitReturnCount > 0 || rig.PendingSplitBurstCount > 0))
            {
                transitWait += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
            }
            Assert.AreEqual(0, rig.ActiveSplitReturnCount, "Both split return orbs must finish arriving at the upper cannon.");
            Assert.AreEqual(0, rig.PendingSplitBurstCount, "Upper cannon must immediately burst-fire both returned split balls.");
            Assert.GreaterOrEqual(rig.ActiveBallCount, 2, "Burst-fired split twin balls must be actively flying in the board.");
        }

        [UnityTest]
        public IEnumerator LowerCannon_UnlockingAllTiersPreservesConfiguredShotSpeed()
        {
            var rig = CreateTestRig(new MatchEventBus(), out var cfg, out var faction);
            cfg.lowerLaunchSpeed = 5f;
            cfg.lowerLaunchSpeedVariance = 0f;
            cfg.lowerLaunchInterval = .2f;
            faction.roster[2].unlockAtSeconds = .05f;
            faction.roster[3].unlockAtSeconds = .1f;
            rig.ResetBoard();
            rig.SetRunning(true);

            float x = PlinkoBoardGenerator.GetUpperSlotCenterLocalX(2);
            rig.ForceSpawnUpperBall(new Vector2(x, .85f), Vector2.down * 4.5f);
            while (rig.ElapsedSeconds < .65f)
            {
                yield return new WaitForFixedUpdate();
                var ball = rig.GetComponentInChildren<PlinkoBallAgent>();
                if (ball == null || ball.IsUpperBoard) continue;
                Assert.IsFalse(rig.GetUnitGate(3).IsLocked);
                // One physics step of gravity can slightly change the speed at the muzzle.
                Assert.AreEqual(cfg.lowerLaunchSpeed, ball.GetComponent<Rigidbody2D>().velocity.magnitude, .4f);
                yield break;
            }
            Assert.Fail("The unit slot did not produce a lower cannon shot.");
        }

        [UnityTest]
        public IEnumerator HigherSlots_ShareReinforcementWithoutSpendingTheirOwnCharge()
        {
            var bus = new MatchEventBus();
            var spawns = new List<UnitDefinitionSO>();
            var charges = new int[4];
            int progress = -1;
            bus.Subscribe<UnitSpawnRequestedEvent>(e => spawns.Add(e.Definition));
            bus.Subscribe<UnitChargeChangedEvent>(e => charges[e.SlotIndex] = e.CurrentBalls);
            bus.Subscribe<ReinforcementChargeChangedEvent>(e => progress = e.CurrentBalls);
            var rig = CreateTestRig(bus, out _, out var faction);
            faction.roster[2].unlockAtSeconds = .05f;
            faction.roster[3].unlockAtSeconds = .1f;
            var costs = new[] { 1, 4, 9, 18 };
            for (int i = 0; i < costs.Length; i++) faction.roster[i].plinkoBallCost = costs[i];
            rig.ResetBoard();
            rig.SetRunning(true);
            while (rig.ElapsedSeconds < .15f) yield return new WaitForFixedUpdate();

            // Drop into the trigger, clear of the moving pegs and the ramp beneath the muzzle.
            var step = new WaitForFixedUpdate();
            foreach (float x in new[] { .95f, .95f, .95f, -.95f, -.95f, -.95f, -.95f, -2.85f, -2.85f, -2.85f, -2.85f })
            {
                rig.ForceSpawnLowerBall(new Vector2(x, -2.18f), Vector2.down);
                yield return step;
            }
            Assert.AreEqual(11, progress);
            Assert.IsEmpty(spawns);
            rig.ForceSpawnLowerBall(new Vector2(2.25f, -2.18f), Vector2.down);
            yield return step;
            Assert.AreEqual(11, progress);
            CollectionAssert.AreEqual(new[] { faction.roster[0] }, spawns);

            rig.ForceSpawnLowerBall(new Vector2(.95f, -2.18f), Vector2.down);
            yield return step;
            CollectionAssert.AreEqual(new[] { faction.roster[0], faction.roster[1], faction.roster[0] }, spawns);
            CollectionAssert.AreEqual(new[] { 0, 0, 4, 4 }, charges);
            Assert.AreEqual(0, progress);

            rig.ForceSpawnLowerBall(new Vector2(-.95f, -2.18f), Vector2.down);
            yield return step;
            Assert.AreEqual(1, progress);
            rig.ResetBoard();
            Assert.AreEqual(0, progress);
        }

        [UnityTest]
        public IEnumerator FreshBoardUsesSavedUnlockTimesWithoutAPreviousRoster()
        {
            var faction = CreateTestFaction();
            faction.roster[1].unlockAtSeconds = 30f;
            faction.roster[2].unlockAtSeconds = 75f;
            faction.roster[3].unlockAtSeconds = 180f;
            var cfg = Track(ScriptableObject.CreateInstance<PlinkoBoardConfigSO>());
            var rig = Track(new GameObject("SavedEpisodeRig")).AddComponent<FactionPlinkoRig>();
            rig.Initialize(FactionSide.Left, faction, cfg, new MatchEventBus(), new DeterministicRng(19));
            var wall = rig.GetLowerLockWall();
            wall.UpdateWall(30f);
            Assert.AreEqual(1f / 3f, wall.UnlockProgress, .0001f);
            wall.UpdateWall(75f);
            Assert.AreEqual(2f / 3f, wall.UnlockProgress, .0001f);
            foreach (var unit in faction.roster) unit.unlockAtSeconds = 0;
            rig.Initialize(FactionSide.Left, faction, cfg, new MatchEventBus(), new DeterministicRng(19));
            Assert.IsTrue(rig.GetLowerLockWall().IsFullyUnlocked);
            for (int i = 0; i < 4; i++) Assert.IsFalse(rig.GetUnitGate(i).IsLocked);
            yield return null;
        }

        [UnityTest]
        public IEnumerator TuningPreservesLiveBallsAndChargesUntilTheNextRealGateHit()
        {
            var bus = new MatchEventBus();
            var spawns = new List<UnitDefinitionSO>();
            var charges = new UnitChargeChangedEvent[4];
            int progress = -1;
            bus.Subscribe<UnitSpawnRequestedEvent>(e => spawns.Add(e.Definition));
            bus.Subscribe<UnitChargeChangedEvent>(e => charges[e.SlotIndex] = e);
            bus.Subscribe<ReinforcementChargeChangedEvent>(e => progress = e.CurrentBalls);
            var rig = CreateTestRig(bus, out _, out var live);
            var previous = CreateTestFaction();
            var gate = rig.GetUnitGate(1);
            var wall = rig.GetLowerLockWall();
            live.roster[1].plinkoBallCost = 4;
            live.roster[2].unlockAtSeconds = 0;
            live.roster[3].unlockAtSeconds = 0;
            rig.ApplyLiveTuning(previous);
            Assert.IsTrue(wall.IsFullyUnlocked);
            Assert.IsFalse(gate.IsLocked);
            rig.SetRunning(true);
            for (int i = 0; i < 3; ++i)
            {
                rig.ForceSpawnLowerBall(new Vector2(.95f, -2.18f), Vector2.down);
                yield return new WaitForFixedUpdate();
            }
            Assert.AreEqual(3, charges[1].CurrentBalls);
            Assert.AreEqual(3, progress);
            rig.ForceSpawnUpperBall(new Vector2(0f, 1.95f), Vector2.up);
            int flying = rig.ActiveBallCount;
            float elapsed = rig.ElapsedSeconds;
            for (int i = 0; i < 4; ++i)
            {
                previous.roster[i].unlockAtSeconds = live.roster[i].unlockAtSeconds;
                previous.roster[i].plinkoBallCost = live.roster[i].plinkoBallCost;
                live.roster[i].unlockAtSeconds = i * 60f;
            }
            live.roster[1].plinkoBallCost = 6;
            rig.ApplyLiveTuning(previous);
            Assert.AreSame(gate, rig.GetUnitGate(1));
            Assert.AreSame(wall, rig.GetLowerLockWall());
            Assert.IsTrue(gate.IsLocked && charges[1].IsLocked);
            Assert.AreEqual(60f, gate.UnlockAtSeconds);
            Assert.AreEqual(elapsed / 180f, wall.UnlockProgress, .0001f);
            Assert.AreEqual(3, charges[1].CurrentBalls);
            Assert.AreEqual(6, charges[1].CostBalls);
            for (int i = 0; i < 4; ++i)
            {
                previous.roster[i].unlockAtSeconds = live.roster[i].unlockAtSeconds;
                previous.roster[i].plinkoBallCost = live.roster[i].plinkoBallCost;
            }
            live.roster[1].unlockAtSeconds = 0;
            live.roster[1].plinkoBallCost = 2;
            rig.ApplyLiveTuning(previous);
            Assert.IsFalse(gate.IsLocked || charges[1].IsLocked);
            Assert.AreEqual(1, charges[1].CurrentBalls);
            Assert.AreEqual(2, charges[1].CostBalls);
            Assert.AreEqual(flying, rig.ActiveBallCount);
            Assert.AreEqual(elapsed, rig.ElapsedSeconds);
            Assert.AreEqual(3, progress);
            Assert.IsEmpty(spawns);
            rig.ForceSpawnLowerBall(new Vector2(.95f, -2.18f), Vector2.down);
            yield return new WaitForFixedUpdate();
            CollectionAssert.AreEqual(new[] { live.roster[1] }, spawns);
            Assert.AreEqual(4, progress);
            Assert.AreEqual(0, charges[1].CurrentBalls);
            rig.ResetBoard();
            Assert.IsFalse(gate.IsLocked);
            Assert.AreEqual(1f / 3f, wall.UnlockProgress, .0001f);
            Assert.AreEqual(0, progress);
        }

        [UnityTest]
        public IEnumerator LowerUnitSlot_LockedGateBlocksUntilUnlockThenSpawnsUnit()
        {
            MatchEventBus bus = new MatchEventBus();
            List<UnitSpawnRequestedEvent> spawns = new List<UnitSpawnRequestedEvent>();
            int tier4Charge = 0;
            bus.Subscribe<UnitSpawnRequestedEvent>(e => spawns.Add(e));
            bus.Subscribe<UnitChargeChangedEvent>(e =>
            {
                if (e.SlotIndex == 3) tier4Charge = e.CurrentBalls;
            });

            FactionPlinkoRig rig = CreateTestRig(bus, out PlinkoBoardConfigSO _, out FactionDefinitionSO faction);
            faction.roster[0].unlockAtSeconds = 0f;
            faction.roster[0].plinkoBallCost = 1;
            // The sliding wall takes the largest unlock time across all four tiers.
            faction.roster[2].unlockAtSeconds = 0.26f;
            faction.roster[3].unlockAtSeconds = 0.4f;
            faction.roster[3].plinkoBallCost = 2;
            rig.ResetBoard();
            rig.SetRunning(true);

            Assert.IsTrue(rig.GetUnitGate(3).IsLocked, "Tier 4 gate must start locked.");

            // Tier 4 center is -2.85 (behind sliding lock wall while t < 0.4s)
            rig.ForceSpawnLowerBall(new Vector2(-2.85f, -1.65f), Vector2.down * 4f);

            float t = 0f;
            while (t < 0.22f)
            {
                t += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
            }

            Assert.IsTrue(rig.GetUnitGate(3).IsLocked, "Tier 4 gate must remain locked before unlockAtSeconds.");
            Assert.AreEqual(0, tier4Charge, "Locked gate must prevent Tier 4 slot charge accumulation.");
            Assert.AreEqual(0, spawns.Count, "Locked Tier 4 slot must not emit UnitSpawnRequestedEvent.");

            while (t < 0.48f)
            {
                t += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
            }

            Assert.IsFalse(rig.GetUnitGate(3).IsLocked, "Tier 4 gate must unlock after unlockAtSeconds.");

            rig.ForceSpawnLowerBall(new Vector2(-3.05f, -1.65f), Vector2.down * 5f);
            rig.ForceSpawnLowerBall(new Vector2(-2.65f, -1.65f), Vector2.down * 5f);

            float spawnWait = 0f;
            while (spawnWait < 1.0f && spawns.Count == 0)
            {
                spawnWait += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
            }

            Assert.GreaterOrEqual(spawns.Count, 1, "Unlocked Tier 4 slot reaching cost=2 must emit UnitSpawnRequestedEvent.");
            Assert.AreEqual(faction.roster[3], spawns[0].Definition);
        }

        [UnityTest]
        public IEnumerator AntiStuckWatchdog_NudgesStationaryBallAndPoolReusesWithoutGrowth()
        {
            MatchEventBus bus = new MatchEventBus();
            FactionPlinkoRig rig = CreateTestRig(bus, out PlinkoBoardConfigSO cfg, out FactionDefinitionSO _);
            cfg.stuckDurationSeconds = 0.25f;
            cfg.stuckVelocityThreshold = 0.2f;
            cfg.ballMaxLifetimeSeconds = 2.5f;
            rig.ResetBoard();
            rig.SetRunning(true);

            int createdBefore = rig.TotalPooledBalls;

            // Place unobstructed shelf in top-cropped upper open flight corridor (y = 2.02, between the level pegs at 1.30 and ceiling at 2.49)
            GameObject shelf = Track(new GameObject("TempShelf"));
            shelf.layer = 8;
            shelf.transform.position = rig.transform.position + new Vector3(0f, 2.02f, 0f);
            BoxCollider2D col = shelf.AddComponent<BoxCollider2D>();
            col.size = new Vector2(0.45f, 0.06f);

            Vector2 startLocalPos = new Vector2(0f, 2.20f);
            Vector3 startWorldPos = rig.transform.TransformPoint(startLocalPos);
            rig.ForceSpawnUpperBall(startLocalPos, Vector2.zero);

            PlinkoBallAgent trackedBall = rig.GetComponentInChildren<PlinkoBallAgent>(false);
            Assert.IsNotNull(trackedBall, "Spawned ball should be active in rig hierarchy.");

            // Isolate the watchdog from the ball's normal bouncy surface and gravity.
            var body = trackedBall.GetComponent<Rigidbody2D>();
            float originalGravity = body.gravityScale;
            body.gravityScale = 0f;
            bool escaped = false;
            float t = 0f;
            while (t < 1.0f)
            {
                t += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();

                if (!trackedBall.IsActive || rig.ActiveBallCount == 0 || Vector2.Distance(trackedBall.transform.position, startWorldPos) > 0.35f)
                {
                    escaped = true;
                    break;
                }
            }

            body.gravityScale = originalGravity;
            Assert.IsTrue(escaped, "Anti-stuck watchdog must nudge stationary ball off shelf within 1.0s.");

            shelf.SetActive(false);
            Object.Destroy(shelf);
            rig.ResetBoard();
            rig.SetRunning(true);

            // Stop automatic cannon timers while the 50 forced balls exercise the same pool.
            rig.enabled = false;
            // Recycle 50 balls in batches of 5 (exceeding prewarm count) with zero extra pool allocations
            for (int batch = 0; batch < 10; batch++)
            {
                rig.ForceSpawnUpperBall(new Vector2(-2.90f, 0.85f), Vector2.down * 5.5f);
                rig.ForceSpawnUpperBall(new Vector2(-2.15f, 0.85f), Vector2.down * 5.5f);
                rig.ForceSpawnUpperBall(new Vector2(2.15f, 0.85f), Vector2.down * 5.5f);
                rig.ForceSpawnUpperBall(new Vector2(2.55f, 0.85f), Vector2.down * 5.5f);
                rig.ForceSpawnUpperBall(new Vector2(2.95f, 0.85f), Vector2.down * 5.5f);

                float wait = 0f;
                while (wait < 0.30f && rig.ActiveBallCount > 0)
                {
                    wait += Time.fixedDeltaTime;
                    yield return new WaitForFixedUpdate();
                }
                Assert.AreEqual(0, rig.ActiveBallCount, "Batch " + batch + " balls should recycle cleanly.");
            }

            Assert.AreEqual(createdBefore, rig.TotalPooledBalls, "Recycling 50 balls must reuse pooled GameObjects without new allocations.");
        }

        [UnityTest]
        public IEnumerator ParabolicClosedLoop_SpawnsUnitsAndSnowballsBallsWithinCap()
        {
            MatchEventBus bus = new MatchEventBus();
            int skillCount = 0;
            int unitSpawnCount = 0;
            bus.Subscribe<SkillBallScoredEvent>(_ => skillCount++);
            bus.Subscribe<UnitSpawnRequestedEvent>(_ => unitSpawnCount++);

            PlinkoBoardConfigSO cfg = Track(ScriptableObject.CreateInstance<PlinkoBoardConfigSO>());
            cfg.upperInitialSupply = 2;
            cfg.maxTotalBallsPerSide = 14;

            FactionDefinitionSO faction = CreateTestFaction();
            GameObject go = Track(new GameObject("ParabolicLoopRig"));
            FactionPlinkoRig rig = go.AddComponent<FactionPlinkoRig>();
            rig.Initialize(FactionSide.Left, faction, cfg, bus, new DeterministicRng(101));
            rig.SetRunning(true);

            Time.timeScale = 4f;
            float simTime = 0f;
            int peakOwned = 0;
            // One split returns two balls. A third concurrent ball requires overlapping shots.
            bool sawTwinReturn = false;
            while (simTime < 28f || (simTime < 60f && (unitSpawnCount == 0 || skillCount == 0 || !sawTwinReturn)))
            {
                simTime += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
                sawTwinReturn |= rig.ActiveSplitReturnCount >= 2;
                peakOwned = Mathf.Max(peakOwned, rig.TotalOwnedBalls);
            }

            Assert.IsTrue(sawTwinReturn, "A natural SPLIT must return both balls within the first minute.");
            Assert.Greater(unitSpawnCount, 0, "Parabolic cannon must deliver balls to UNIT slot and spawn troops.");
            Assert.Greater(skillCount, 0, "Parabolic cannon must also charge SKILL slot.");

            // Include the faster 4s cadence when checking for overlapping shots.
            while (simTime < 90f && peakOwned <= cfg.upperInitialSupply)
            {
                simTime += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
                peakOwned = Mathf.Max(peakOwned, rig.TotalOwnedBalls);
            }
            Assert.Greater(peakOwned, cfg.upperInitialSupply, "Paced closed-loop SPLIT must grow ball pool above initial supply.");
            Assert.LessOrEqual(peakOwned, cfg.maxTotalBallsPerSide, "Ball pool must never exceed maxTotalBallsPerSide.");
        }

        private FactionPlinkoRig CreateTestRig(MatchEventBus bus, out PlinkoBoardConfigSO cfg, out FactionDefinitionSO faction)
        {
            cfg = Track(ScriptableObject.CreateInstance<PlinkoBoardConfigSO>());
            cfg.upperSupplyInterval = 99f;
            cfg.upperInitialSupply = 0;
            cfg.minBaselineBalls = 0;
            cfg.maxTotalBallsPerSide = 28;
            cfg.lowerLaunchInterval = 99f;
            cfg.maxActiveBallsPerSide = 24;

            faction = CreateTestFaction();

            GameObject go = Track(new GameObject("LeftPlinkoRig"));
            FactionPlinkoRig rig = go.AddComponent<FactionPlinkoRig>();
            rig.Initialize(FactionSide.Left, faction, cfg, bus, new DeterministicRng(42));
            return rig;
        }

        private FactionDefinitionSO CreateTestFaction()
        {
            FactionDefinitionSO faction = Track(ScriptableObject.CreateInstance<FactionDefinitionSO>());
            faction.factionId = "test_left";
            faction.factionName = "Test";
            faction.themeColor = Color.green;
            faction.factionSkill = Track(ScriptableObject.CreateInstance<StatBuffFactionSkillSO>());
            faction.roster = new UnitDefinitionSO[4];
            for (int i = 0; i < 4; i++)
            {
                UnitDefinitionSO u = Track(ScriptableObject.CreateInstance<UnitDefinitionSO>());
                u.unitId = "u" + i;
                u.displayName = "U" + i;
                u.tier = i + 1;
                u.plinkoBallCost = i < 2 ? 1 : 4;
                u.unlockAtSeconds = i < 2 ? 0f : 5f;
                faction.roster[i] = u;
            }
            return faction;
        }

        private T Track<T>(T obj) where T : Object
        {
            _cleanup.Add(obj);
            return obj;
        }
    }
}
