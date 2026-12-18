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
        public IEnumerator UpperSlots_RouteSkillSplitAndUnitBallsCorrectly()
        {
            MatchEventBus bus = new MatchEventBus();
            int skillScored = 0;
            bus.Subscribe<SkillBallScoredEvent>(_ => skillScored++);

            FactionPlinkoRig rig = CreateTestRig(bus, out PlinkoBoardConfigSO cfg, out FactionDefinitionSO _);
            rig.SetRunning(true);

            // Drop directly into left-side SKILL slot (x = -2.2), SPLIT (x = 0), UNIT (x = +2.2) in upper board
            int initialUpperQueue = rig.UpperQueuedCount;
            rig.ForceSpawnUpperBall(new Vector2(-2.2f, 1.3f), Vector2.down * 4f);
            rig.ForceSpawnUpperBall(new Vector2(0.0f, 1.3f), Vector2.down * 4f);
            rig.ForceSpawnUpperBall(new Vector2(2.2f, 1.3f), Vector2.down * 4f);

            // Wait only until the 3 dropped balls resolve, before the 0.35s upper cannon timer fires
            float waited = 0f;
            while (waited < 0.32f && rig.ActiveBallCount > 0)
            {
                waited += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
            }

            Assert.AreEqual(0, rig.ActiveBallCount, "Dropped upper test balls must resolve into slots within 0.32s.");
            Assert.GreaterOrEqual(skillScored, 1, "Ball dropped into SKILL slot must emit SkillBallScoredEvent.");
            Assert.AreEqual(initialUpperQueue + cfg.splitMultiplier, rig.UpperQueuedCount, "SPLIT slot must add exact splitMultiplier to upper queue.");
            Assert.GreaterOrEqual(rig.LowerQueuedCount, 1, "UNIT slot must feed lower CargoUnits queue.");
        }

        [UnityTest]
        public IEnumerator LowerUnitSlot_LockedGateBlocksUntilUnlockThenSpawnsAtCost()
        {
            MatchEventBus bus = new MatchEventBus();
            List<UnitSpawnRequestedEvent> spawns = new List<UnitSpawnRequestedEvent>();
            bus.Subscribe<UnitSpawnRequestedEvent>(e => spawns.Add(e));
            int tier4Charge = 0;
            bus.Subscribe<UnitChargeChangedEvent>(e =>
            {
                if (e.SlotIndex == 3) tier4Charge = e.CurrentBalls;
            });

            FactionPlinkoRig rig = CreateTestRig(bus, out PlinkoBoardConfigSO _, out FactionDefinitionSO faction);
            // Tier 4 (slot 3) locked until 0.4s with cost=2; other slots retain cost=2
            faction.roster[3].unlockAtSeconds = 0.4f;
            faction.roster[3].plinkoBallCost = 2;
            rig.ResetBoard();
            rig.SetRunning(true);

            Assert.IsTrue(rig.GetUnitGate(3).IsLocked, "Tier 4 gate must start locked.");

            // First drop a ball directly above locked Tier 4 gate (x = -2.475, above ramp y = -1.92)
            rig.ForceSpawnLowerBall(new Vector2(-2.475f, -1.65f), Vector2.down * 5f);

            float t = 0f;
            while (t < 0.30f)
            {
                t += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
            }

            Assert.IsTrue(rig.GetUnitGate(3).IsLocked, "Tier 4 gate must remain locked at 0.30s.");
            Assert.AreEqual(0, tier4Charge, "Locked Tier 4 gate must prevent Tier 4 from charging.");
            Assert.AreEqual(0, spawns.Count, "No unit may spawn while Tier 4 gate blocks the single dropped ball.");

            // Wait past 0.45s unlock time
            while (t < 0.48f)
            {
                t += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
            }

            Assert.IsFalse(rig.GetUnitGate(3).IsLocked, "Tier 4 gate must unlock after unlockAtSeconds.");

            // Drop 2 balls side-by-side above unlocked Tier 4 slot (cost = 2)
            rig.ForceSpawnLowerBall(new Vector2(-2.70f, -1.65f), Vector2.down * 5f);
            rig.ForceSpawnLowerBall(new Vector2(-2.25f, -1.65f), Vector2.down * 5f);

            float waitSpawn = 0f;
            int tier4Spawns = 0;
            while (waitSpawn < 1.0f)
            {
                tier4Spawns = 0;
                for (int i = 0; i < spawns.Count; i++)
                {
                    if (spawns[i].Definition == faction.roster[3]) tier4Spawns++;
                }
                if (tier4Spawns >= 1) break;
                waitSpawn += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
            }

            Assert.GreaterOrEqual(tier4Spawns, 1, "Unlocked Tier 4 slot reaching cost=2 must emit UnitSpawnRequestedEvent for Tier 4.");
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
            // Create a flat ledge in an unobstructed upper zone to hold the ball stationary until watchdog nudges it
            GameObject shelf = Track(new GameObject("TempShelf"));
            shelf.layer = 8;
            shelf.transform.position = rig.transform.position + new Vector3(0f, 1.44f, 0f);
            BoxCollider2D col = shelf.AddComponent<BoxCollider2D>();
            col.size = new Vector2(0.40f, 0.06f);

            Vector2 startLocalPos = new Vector2(0f, 1.595f);
            Vector2 startWorldPos = rig.transform.TransformPoint(startLocalPos);
            rig.ForceSpawnUpperBall(startLocalPos, Vector2.zero);
            PlinkoBallAgent trackedBall = rig.GetComponentInChildren<PlinkoBallAgent>();
            Assert.IsNotNull(trackedBall, "Spawned ball must be active on the shelf.");

            bool escaped = false;
            float t = 0f;
            while (t < 1.0f)
            {
                t += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
                if (!trackedBall.IsActive || rig.ActiveBallCount == 0 || Vector2.Distance((Vector2)trackedBall.transform.position, startWorldPos) > 0.35f)
                {
                    escaped = true;
                    break;
                }
            }

            Assert.IsTrue(escaped, "Anti-stuck watchdog must nudge stationary ball off shelf within 1.0s (well before 2.5s expiry).");

            // Destroy shelf and recycle 50 balls in batches of 5 (exceeding 20 prewarmed pool capacity)
            shelf.SetActive(false);
            Object.Destroy(shelf);
            yield return null;
            rig.ResetBoard();

            float[] dropXs = { -2.6f, -2.2f, -1.8f, 1.9f, 2.5f };
            for (int batch = 0; batch < 10; batch++)
            {
                for (int b = 0; b < dropXs.Length; b++)
                {
                    rig.ForceSpawnUpperBall(new Vector2(dropXs[b], 1.35f), Vector2.down * 6f);
                }

                float batchWait = 0f;
                while (batchWait < 0.5f && rig.ActiveBallCount > 0)
                {
                    batchWait += Time.fixedDeltaTime;
                    yield return new WaitForFixedUpdate();
                }

                Assert.AreEqual(0, rig.ActiveBallCount, "All balls in recycle batch " + batch + " must return to pool.");
            }

            Assert.AreEqual(createdBefore, rig.TotalPooledBalls, "Pool must reuse prewarmed balls across 50 drops without allocating new GameObjects.");
        }

        private FactionPlinkoRig CreateTestRig(MatchEventBus bus, out PlinkoBoardConfigSO cfg, out FactionDefinitionSO faction)
        {
            cfg = Track(ScriptableObject.CreateInstance<PlinkoBoardConfigSO>());
            cfg.upperSupplyInterval = 99f; // disable auto-supply noise in deterministic slot tests
            cfg.upperInitialSupply = 0;
            cfg.lowerLaunchInterval = 99f;
            cfg.maxActiveBallsPerSide = 20;

            faction = Track(ScriptableObject.CreateInstance<FactionDefinitionSO>());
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
                u.plinkoBallCost = 2;
                u.unlockAtSeconds = i < 2 ? 0f : 5f;
                faction.roster[i] = u;
            }

            GameObject go = Track(new GameObject("LeftPlinkoRig"));
            FactionPlinkoRig rig = go.AddComponent<FactionPlinkoRig>();
            rig.Initialize(FactionSide.Left, faction, cfg, bus, new DeterministicRng(42));
            return rig;
        }

        private T Track<T>(T obj) where T : Object
        {
            _cleanup.Add(obj);
            return obj;
        }
    }
}
