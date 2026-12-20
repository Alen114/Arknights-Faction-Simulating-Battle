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
        public IEnumerator UpperSlots_ClosedLoopRoutesSkillSplitAndUnitBallsCorrectly()
        {
            MatchEventBus bus = new MatchEventBus();
            int skillScored = 0;
            bus.Subscribe<SkillBallScoredEvent>(_ => skillScored++);

            FactionPlinkoRig rig = CreateTestRig(bus, out PlinkoBoardConfigSO cfg, out FactionDefinitionSO _);
            rig.SetRunning(true);

            // BoardWidth = 7.6, UpperSlot centers at -2.533 (SKILL 5/15), -0.507 (SPLIT 3/15), +2.027 (UNIT 7/15)
            rig.ForceSpawnUpperBall(new Vector2(-2.53f, 0.85f), Vector2.down * 4.5f);
            rig.ForceSpawnUpperBall(new Vector2(-0.51f, 0.85f), Vector2.down * 4.5f);
            rig.ForceSpawnUpperBall(new Vector2(2.03f, 0.85f), Vector2.down * 4.5f);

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
            faction.roster[3].unlockAtSeconds = 0.4f;
            faction.roster[3].plinkoBallCost = 2;
            rig.ResetBoard();
            rig.SetRunning(true);

            Assert.IsTrue(rig.GetUnitGate(3).IsLocked, "Tier 4 gate must start locked.");

            // Tier 4 center is -2.85 (behind sliding lock wall while t < 0.4s)
            rig.ForceSpawnLowerBall(new Vector2(-2.85f, -1.65f), Vector2.down * 4f);

            float t = 0f;
            while (t < 0.28f)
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

            // Place unobstructed shelf in top-cropped upper open flight corridor (y = 2.02, between pegs at 1.76 and ceiling at 2.49)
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

            Assert.IsTrue(escaped, "Anti-stuck watchdog must nudge stationary ball off shelf within 1.0s.");

            shelf.SetActive(false);
            Object.Destroy(shelf);
            rig.ResetBoard();
            rig.SetRunning(true);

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
            while (simTime < 28f)
            {
                simTime += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
            }

            Assert.Greater(rig.TotalOwnedBalls, cfg.upperInitialSupply, "Paced closed-loop SPLIT must grow ball pool above initial supply.");
            Assert.LessOrEqual(rig.TotalOwnedBalls, cfg.maxTotalBallsPerSide, "Ball pool must never exceed maxTotalBallsPerSide.");
            Assert.Greater(unitSpawnCount, 0, "Parabolic cannon must deliver balls to UNIT slot and spawn troops.");
            Assert.Greater(skillCount, 0, "Parabolic cannon must also charge SKILL slot.");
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
