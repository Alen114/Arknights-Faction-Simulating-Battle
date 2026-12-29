using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using ArknightsPlinko.Battle;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;
using ArknightsPlinko.Editor;
using ArknightsPlinko.Plinko;
using ArknightsPlinko.Visual;

namespace ArknightsPlinko.Tests.EditMode
{
    public class VisualAdapterTests
    {
        private sealed class FakeSpineVisual : IUnitVisual
        {
            public GameObject RootObject { get; }
            public float DieClipDuration => 0.45f;
            public bool Initialized { get; private set; }
            public FactionSide Side { get; private set; }
            public float ImpactOffset { get; }
            public bool DiePlayed { get; private set; }
            public int HitReactCount { get; private set; }
            public float MaxDarkenSeen { get; private set; }
            public float MaxDissolveSeen { get; private set; }

            public FakeSpineVisual(GameObject root, float impactOffset)
            {
                RootObject = root;
                ImpactOffset = impactOffset;
            }

            public void Initialize(UnitDefinitionSO def, FactionSide side)
            {
                Initialized = true;
                Side = side;
            }

            public void SetFacing(int direction) { }
            public void PlayMove() { }
            public void PlayIdle() { }
            public void PlayAttack(float attackDuration) { }
            public void PlayDie() { DiePlayed = true; }
            public void SetDeathVisualProgress(float darken, float dissolve, float fadeAlpha)
            {
                if (darken > MaxDarkenSeen) MaxDarkenSeen = darken;
                if (dissolve > MaxDissolveSeen) MaxDissolveSeen = dissolve;
            }
            public void SetBuffHighlight(bool active) { }
            public void TriggerHitReact(int hitDirection, bool isHeavyHit) { HitReactCount++; }
            public void SetWorldPosition(float x, float yOffset) { }

            public bool TryGetImpactTimeOffset(out float seconds)
            {
                seconds = ImpactOffset;
                return true;
            }
        }

        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            UnitVisualFactory.RegisterSpineProvider(null, null);
            for (int i = 0; i < _created.Count; i++)
            {
                if (_created[i] != null) Object.DestroyImmediate(_created[i]);
            }
            _created.Clear();
        }

        [Test]
        public void UnitVisualFactory_FallsBackToPlaceholderWhenNoSpineAssetAssigned()
        {
            GameObject root = Track(new GameObject("VisualTestRoot"));
            UnitDefinitionSO def = Track(ScriptableObject.CreateInstance<UnitDefinitionSO>());
            def.archetype = UnitArchetype.ShieldTank;
            def.placeholderColor = Color.cyan;
            def.visualScale = 1.2f;

            IUnitVisual visual = UnitVisualFactory.CreateVisual(root.transform, def, FactionSide.Left);

            Assert.IsNotNull(visual);
            Assert.IsInstanceOf<PlaceholderUnitVisual>(visual);
            Assert.IsFalse(visual.TryGetImpactTimeOffset(out float _));
            Assert.IsNull(UnitVisualFactory.ResolveWindupSeconds(def));
        }

        [Test]
        public void UnitVisualFactory_UsesRegisteredSpineProviderWhenSkeletonAssetAssigned()
        {
            GameObject root = Track(new GameObject("SpineVisualTestRoot"));
            UnitDefinitionSO def = Track(ScriptableObject.CreateInstance<UnitDefinitionSO>());
            SpineAnimationMapSO map = Track(ScriptableObject.CreateInstance<SpineAnimationMapSO>());
            Object fakeSkeletonAsset = Track(ScriptableObject.CreateInstance<SpineAnimationMapSO>());
            map.skeletonDataAsset = fakeSkeletonAsset;
            def.spineAnimationMap = map;

            UnitVisualFactory.RegisterSpineProvider(
                (parent, d) =>
                {
                    GameObject go = new GameObject("FakeSpine");
                    go.transform.SetParent(parent, false);
                    return new FakeSpineVisual(go, 0.33f);
                },
                d => 0.33f);

            IUnitVisual visual = UnitVisualFactory.CreateVisual(root.transform, def, FactionSide.Right);
            float? resolvedWindup = UnitVisualFactory.ResolveWindupSeconds(def);

            Assert.IsInstanceOf<FakeSpineVisual>(visual);
            FakeSpineVisual fake = (FakeSpineVisual)visual;
            Assert.IsTrue(fake.Initialized);
            Assert.AreEqual(FactionSide.Right, fake.Side);
            Assert.IsTrue(visual.TryGetImpactTimeOffset(out float offset));
            Assert.AreEqual(0.33f, offset, 0.001f);
            Assert.IsTrue(resolvedWindup.HasValue);
            Assert.AreEqual(0.33f, resolvedWindup.Value, 0.001f);
        }

        [Test]
        public void BattleSimulation_UsesCustomWindupResolverWithPerSpawnOverridePrecedence()
        {
            MatchSetupSO setup = CreateMinimalMatchSetup();
            MatchEventBus bus = new MatchEventBus();
            BattleSimulation sim = new BattleSimulation(setup, bus, new DeterministicRng(19));

            UnitDefinitionSO unitA = Track(ScriptableObject.CreateInstance<UnitDefinitionSO>());
            unitA.unitId = "unit_a";
            unitA.attackInterval = 2.0f;
            unitA.attackWindupRatio = 0.4f; // default = 0.8s

            UnitDefinitionSO unitB = Track(ScriptableObject.CreateInstance<UnitDefinitionSO>());
            unitB.unitId = "unit_b";
            unitB.attackInterval = 2.0f;
            unitB.attackWindupRatio = 0.4f; // default = 0.8s

            sim.CustomWindupResolver = def => def == unitA ? (float?)0.35f : null;

            sim.EnqueueSpawn(FactionSide.Left, unitA);         // uses CustomWindupResolver => 0.35f
            sim.EnqueueSpawn(FactionSide.Left, unitA, 0.55f);  // per-spawn override wins => 0.55f
            sim.EnqueueSpawn(FactionSide.Right, unitB);        // resolver returns null => fallback 0.8f

            sim.Tick(0.02f);

            Assert.AreEqual(3, sim.Units.Count);
            Assert.AreEqual(0.35f, sim.Units[0].WindupSeconds, 0.001f);
            Assert.AreEqual(0.55f, sim.Units[1].WindupSeconds, 0.001f);
            Assert.AreEqual(0.80f, sim.Units[2].WindupSeconds, 0.001f);

            sim.Dispose();
        }

        [Test]
        public void BattleScenePresenter_SyncsUnitsProjectilesAndClearsCleanly()
        {
            MatchSetupSO setup = CreateMinimalMatchSetup();
            MatchEventBus bus = new MatchEventBus();
            BattleSimulation sim = new BattleSimulation(setup, bus, new DeterministicRng(29));

            UnitDefinitionSO sniper = Track(ScriptableObject.CreateInstance<UnitDefinitionSO>());
            sniper.unitId = "sniper";
            sniper.archetype = UnitArchetype.Ranged;
            sniper.maxHp = 200f;
            sniper.attackDamage = 30f;
            sniper.attackInterval = 1.0f;
            sniper.attackWindupRatio = 0.2f;
            sniper.attackRange = 20f;
            sniper.projectileSpeed = 5f;

            UnitDefinitionSO target = Track(ScriptableObject.CreateInstance<UnitDefinitionSO>());
            target.unitId = "target";
            target.archetype = UnitArchetype.ShieldTank;
            target.maxHp = 500f;
            target.initialShield = 100f;
            target.moveSpeed = 0f;

            sim.EnqueueSpawn(FactionSide.Left, sniper);
            sim.EnqueueSpawn(FactionSide.Right, target);

            GameObject presenterGo = Track(new GameObject("PresenterRoot"));
            BattleScenePresenter presenter = presenterGo.AddComponent<BattleScenePresenter>();
            presenter.Initialize(sim, bus, Color.green, Color.yellow, 0f, -10f);

            for (int i = 0; i < 15; i++) sim.Tick(0.02f);
            presenter.SyncFromSimulation();

            Assert.AreEqual(2, presenter.ActiveUnitViewCount);
            Assert.GreaterOrEqual(presenter.ActiveProjectileViewCount, 1);

            presenter.ClearAll();
            Assert.AreEqual(0, presenter.ActiveUnitViewCount);
            Assert.AreEqual(0, presenter.ActiveProjectileViewCount);

            sim.Dispose();
        }

        [Test]
        public void SpineAssetNormalizer_ComputesAtlasTxtTargetPathCorrectly()
        {
            string renamed = SpineAssetNormalizer.GetNormalizedAtlasPath("Assets/_Project/Art/SpineEnemies/enemy_1001/enemy_1001.atlas");
            string unchanged = SpineAssetNormalizer.GetNormalizedAtlasPath("Assets/_Project/Art/SpineEnemies/enemy_1001/enemy_1001.atlas.txt");

            Assert.AreEqual("Assets/_Project/Art/SpineEnemies/enemy_1001/enemy_1001.atlas.txt", renamed);
            Assert.AreEqual("Assets/_Project/Art/SpineEnemies/enemy_1001/enemy_1001.atlas.txt", unchanged);
        }

        [Test]
        public void SpineAssetNormalizer_ComputesSkelBytesTargetPathCorrectly()
        {
            string renamed = SpineAssetNormalizer.GetNormalizedSkelPath("Assets/_Project/Art/SpineEnemies/enemy_1001/enemy_1001.skel");
            string unchanged = SpineAssetNormalizer.GetNormalizedSkelPath("Assets/_Project/Art/SpineEnemies/enemy_1001/enemy_1001.skel.bytes");

            Assert.AreEqual("Assets/_Project/Art/SpineEnemies/enemy_1001/enemy_1001.skel.bytes", renamed);
            Assert.AreEqual("Assets/_Project/Art/SpineEnemies/enemy_1001/enemy_1001.skel.bytes", unchanged);
        }

        [Test]
        public void BattleScenePresenter_DeathSequence_DarkensDissolvesAndCleansUpGhostAfterSimRemoval()
        {
            MatchSetupSO setup = CreateMinimalMatchSetup();
            MatchEventBus bus = new MatchEventBus();
            BattleSimulation sim = new BattleSimulation(setup, bus, new DeterministicRng(31));

            SpineAnimationMapSO map = Track(ScriptableObject.CreateInstance<SpineAnimationMapSO>());
            map.skeletonDataAsset = Track(ScriptableObject.CreateInstance<SpineAnimationMapSO>());

            UnitDefinitionSO victimDef = Track(ScriptableObject.CreateInstance<UnitDefinitionSO>());
            victimDef.unitId = "victim_spine";
            victimDef.maxHp = 50f;
            victimDef.attackInterval = 2f;
            victimDef.visualScale = 0.55f;
            victimDef.spineAnimationMap = map;

            FakeSpineVisual capturedVisual = null;
            UnitVisualFactory.RegisterSpineProvider(
                (parent, d) =>
                {
                    GameObject go = new GameObject("DyingFakeSpine");
                    go.transform.SetParent(parent, false);
                    capturedVisual = new FakeSpineVisual(go, 0.2f);
                    return capturedVisual;
                },
                d => 0.2f);

            GameObject presenterGo = Track(new GameObject("DeathPresenterRoot"));
            BattleScenePresenter presenter = presenterGo.AddComponent<BattleScenePresenter>();
            presenter.Initialize(sim, bus, Color.blue, Color.red, 0f, -12f);

            sim.EnqueueSpawn(FactionSide.Left, victimDef);
            sim.Tick(0.02f);
            presenter.SyncFromSimulation();
            Assert.IsNotNull(capturedVisual);
            Assert.AreEqual(1, presenter.ActiveUnitViewCount);

            // Kill unit and advance past BattleSimulation.DeadUnitCleanupDelay (0.75s)
            sim.Units[0].ApplyDamage(999f);
            for (int i = 0; i < 45; i++)
            {
                sim.Tick(0.02f);
                presenter.SyncFromSimulation(0.02f);
            }

            Assert.IsTrue(capturedVisual.DiePlayed, "Unit death must trigger Spine Die clip.");
            Assert.AreEqual(0, sim.Units.Count, "Simulation should clean up expired dead unit after 0.75s.");
            Assert.GreaterOrEqual(presenter.ActiveDyingGhostCount, 1, "Presenter must keep dying ghost alive to complete Darken -> Dissolve -> Shards.");
            Assert.Greater(capturedVisual.MaxDarkenSeen, 0.9f, "Corpse must darken toward black silhouette after Die clip.");

            // Advance remaining dissolve duration (~0.68s) until ghost finishes and self-cleans
            for (int i = 0; i < 40; i++)
            {
                presenter.SyncFromSimulation(0.02f);
            }

            Assert.Greater(capturedVisual.MaxDissolveSeen, 0.9f, "Darkened corpse must finish full dissolve sweep.");
            Assert.AreEqual(0, presenter.ActiveDyingGhostCount, "Completed dying ghost must destroy itself cleanly.");
            presenter.ClearAll();
            sim.Dispose();
        }

        [TestCase(1f)]
        [TestCase(-1f)]
        public void PlinkoConveyorPegTrack_RisesFromCannonThenRunsLevelWithClearGaps(float mirrorX)
        {
            GameObject root = Track(new GameObject("ConveyorTestRoot"));
            PlinkoBoardConfigSO cfg = Track(ScriptableObject.CreateInstance<PlinkoBoardConfigSO>());
            cfg.upperPegCols = 10;
            cfg.lowerPegCols = 9;
            FactionDefinitionSO faction = CreateMinimalFaction("L");
            PhysicsMaterial2D mat = Track(new PhysicsMaterial2D("TestMat"));

            PlinkoBoardBuildResult build = PlinkoBoardGenerator.Build(
                root.transform, mirrorX, 8, cfg, faction, mat, null);

            Assert.IsNotNull(build.UpperPegTrack);
            Assert.IsNotNull(build.LowerPegTrack);
            Assert.AreEqual(10, build.UpperPegTrack.PegCount);
            Assert.AreEqual(9, build.LowerPegTrack.PegCount);
            var peg = build.UpperPegTrack.transform.Find("UpperPeg_5");
            Assert.AreEqual(.19f * 1.2f, Mathf.Abs(peg.localScale.x), .0001f);
            Assert.AreEqual(.095f, peg.GetComponent<CircleCollider2D>().radius * peg.localScale.y, .0001f);

            AssertPegProfile(build.UpperPegTrack, build.UpperLauncherLocalPos, mirrorX, 0.42f, PlinkoBoardGenerator.UpperCenterY, 1.00f);
            AssertPegProfile(build.LowerPegTrack, build.LowerLauncherLocalPos, -mirrorX, 0.45f, PlinkoBoardGenerator.LowerCenterY, 0.74f);
        }

        private static void AssertPegProfile(
            PlinkoConveyorPegTrack track, Vector2 cannon, float direction, float minGap, float centerY, float rise)
        {
            Vector2 start = track.EvaluateLocalPosition(0f);
            Vector2 end = track.EvaluateLocalPosition(1f);
            Assert.Greater((start.x - cannon.x) * direction, 0f);
            Assert.Greater((end.x - start.x) * direction, 0f);

            float first = track.EvaluateLocalPosition(0.1f).y;
            float second = track.EvaluateLocalPosition(0.2f).y;
            float level = track.EvaluateLocalPosition(0.3f).y;
            Assert.AreEqual(centerY, level, 0.001f);
            Assert.AreEqual(rise, level - start.y, 0.001f);
            Assert.Greater(first - start.y, 0.30f);
            Assert.Greater(first - start.y, second - first);
            Assert.Greater(second - first, level - second);
            Assert.Greater(level, second);

            float step = 1f / track.PegCount;
            for (int i = 0; i <= 100; i++)
            {
                float phase = i / 100f;
                Vector2 pos = track.EvaluateLocalPosition(phase);
                if (phase >= 0.3f)
                    Assert.AreEqual(level, pos.y, 0.001f, "The far end must stay level.");
                if (phase + step <= 1f)
                {
                    Vector2 next = track.EvaluateLocalPosition(phase + step);
                    Assert.GreaterOrEqual(Vector2.Distance(pos, next) - 0.19f, minGap);
                }
            }
        }

        [TestCase(1f)]
        [TestCase(-1f)]
        public void LockCountdownMatchesExistingBallClearance(float mirror)
        {
            var root = Track(new GameObject("CountdownBoard"));
            var cfg = Track(ScriptableObject.CreateInstance<PlinkoBoardConfigSO>());
            var faction = CreateMinimalFaction("Countdown");
            for (int i = 0; i < 4; i++) faction.roster[i].unlockAtSeconds = i * 60f;
            var mat = Track(new PhysicsMaterial2D("CountdownMat"));
            var wall = PlinkoBoardGenerator.Build(root.transform, mirror, 8, cfg, faction, mat, null).LowerLockWall;
            for (int slot = 1; slot <= 3; ++slot)
            {
                wall.ResetWall(180f);
                float oldMargin = slot == 3 ? .36f : .30f;
                float opensAt = 60f * (slot - 1 + oldMargin / 1.90f);
                Assert.AreEqual(opensAt, wall.SecondsUntilOpening(slot), .001f);
                wall.UpdateWall(opensAt - .02f);
                Assert.IsTrue(wall.IsSlotLocked(slot));
                Assert.AreEqual(.02f, wall.SecondsUntilOpening(slot), .001f);
                wall.UpdateWall(opensAt + .02f);
                Assert.IsFalse(wall.IsSlotLocked(slot));
                Assert.AreEqual(0, wall.SecondsUntilOpening(slot));
            }
        }

        [TestCase(1f)]
        [TestCase(-1f)]
        public void TunedWallAndCountdownUseTheSameThreeClearanceTimes(float mirror)
        {
            var root = Track(new GameObject("TunedWall"));
            var config = Track(ScriptableObject.CreateInstance<PlinkoBoardConfigSO>());
            var mat = Track(new PhysicsMaterial2D("TunedWallMat"));
            var wall = PlinkoBoardGenerator.Build(root.transform, mirror, 8, config,
                CreateMinimalFaction("Tuned"), mat, null).LowerLockWall;
            var body = wall.transform.Find("LockBounceWall").GetComponent<Rigidbody2D>();
            var times = new[] { 0f, 30f, 70f, 190f };
            for (int slot = 1; slot <= 3; ++slot)
            {
                float from = times[slot - 1];
                float span = times[slot] - from;
                float opening = from + span * (slot == 3 ? .36f : .30f) / 1.9f;
                wall.ApplyUnlockSchedule(30f, 70f, 190f, from);
                Assert.AreEqual((slot - 1) / 3f, wall.UnlockProgress, .0001f);
                Assert.AreEqual(opening - from, wall.SecondsUntilOpening(slot), .001f);
                Assert.AreEqual(wall.CurrentWallLocalX - mirror * .07f, body.position.x, .001f);
                wall.UpdateWall(opening - .02f);
                Assert.IsTrue(wall.IsSlotLocked(slot));
                Assert.AreEqual(.02f, wall.SecondsUntilOpening(slot), .001f);
                wall.UpdateWall(opening + .02f);
                Assert.IsFalse(wall.IsSlotLocked(slot));
                Assert.AreEqual(0f, wall.SecondsUntilOpening(slot));
            }
            wall.ApplyUnlockSchedule(0f, 60f, 60f, 0f);
            Assert.IsFalse(wall.IsSlotLocked(1));
            Assert.IsTrue(wall.IsSlotLocked(2));
            Assert.AreEqual(60f, wall.SecondsUntilOpening(3), .001f);
            wall.UpdateWall(60f);
            Assert.IsTrue(wall.IsFullyUnlocked);
            wall.ApplyUnlockSchedule(0, 0, 0, 0);
            Assert.IsTrue(wall.IsFullyUnlocked);
            Assert.IsFalse(body.GetComponent<BoxCollider2D>().enabled);
            wall.ApplyUnlockSchedule(60, 120, 180, 45f);
            Assert.AreEqual(.25f, wall.UnlockProgress, .0001f);
            Assert.AreEqual(15f + 60f * .30f / 1.90f, wall.SecondsUntilOpening(2), .001f);
            Assert.IsTrue(body.GetComponent<BoxCollider2D>().enabled);
        }

        [Test]
        public void PlinkoSlidingLockWall_LocksThreeOuterSlotsAtStartAndSlidesUniformlyToUnlockAll()
        {
            GameObject root = Track(new GameObject("SlidingWallTestRoot"));
            PlinkoBoardConfigSO cfg = Track(ScriptableObject.CreateInstance<PlinkoBoardConfigSO>());
            FactionDefinitionSO faction = CreateMinimalFaction("L");
            faction.roster[0].unlockAtSeconds = 0f;
            faction.roster[1].unlockAtSeconds = 60f;
            faction.roster[2].unlockAtSeconds = 120f;
            faction.roster[3].unlockAtSeconds = 180f;
            PhysicsMaterial2D mat = Track(new PhysicsMaterial2D("WallMat"));

            PlinkoBoardBuildResult build = PlinkoBoardGenerator.Build(
                root.transform, 1f, 8, cfg, faction, mat, null);

            PlinkoSlidingLockWall wall = build.LowerLockWall;
            Assert.IsNotNull(wall, "Lower board must create a vertical PlinkoSlidingLockWall.");
            Assert.AreEqual(180f, wall.TotalUnlockDuration, 0.001f);

            // At t = 0: ONLY Tier 1 (slot 0) is open; T2, T3, T4 are all locked behind wall at +1.90
            Assert.AreEqual(1.90f, wall.CurrentWallLocalX, 0.01f);
            Assert.IsFalse(wall.IsSlotLocked(0), "Tier 1 must start unlocked.");
            Assert.IsTrue(wall.IsSlotLocked(1), "Tier 2 must start locked.");
            Assert.IsTrue(wall.IsSlotLocked(2), "Tier 3 must start locked.");
            Assert.IsTrue(wall.IsSlotLocked(3), "Tier 4 must start locked.");
            Assert.IsTrue(wall.IsLocalXLocked(0.5f), "Positions behind the sliding wall must report locked.");
            Assert.IsFalse(wall.IsLocalXLocked(2.5f), "Positions in T1 open area must report unlocked.");

            // Uniform motion: at t = 60s (1/3), wall reaches 0.00 -> Tier 2 is 100% cleared & unlocked, T3/T4 still locked
            wall.UpdateWall(60f);
            Assert.AreEqual(0.00f, wall.CurrentWallLocalX, 0.01f, "Wall must clear T2 completely at 60s (x=0.00).");
            Assert.IsFalse(wall.IsSlotLocked(1), "Tier 2 must be completely unlocked at 60s.");
            Assert.IsTrue(wall.IsSlotLocked(2), "Tier 3 must still be locked at 60s.");
            Assert.IsTrue(wall.IsSlotLocked(3), "Tier 4 must still be locked at 60s.");

            // At t = 120s (2/3), wall reaches -1.90 -> Tier 3 is 100% cleared & unlocked, T4 still locked
            wall.UpdateWall(120f);
            Assert.AreEqual(-1.90f, wall.CurrentWallLocalX, 0.01f, "Wall must clear T3 completely at 120s (x=-1.90).");
            Assert.IsFalse(wall.IsSlotLocked(2), "Tier 3 must be completely unlocked at 120s.");
            Assert.IsTrue(wall.IsSlotLocked(3), "Tier 4 must still be locked at 120s.");

            // At t = 180s (100%): wall reaches outer edge (-3.80) and unlocks all 4 tiers cleanly
            wall.UpdateWall(180f);
            Assert.AreEqual(-3.80f, wall.CurrentWallLocalX, 0.01f, "Wall must clear T4 completely at 180s (x=-3.80).");
            Assert.IsTrue(wall.IsFullyUnlocked);
            Assert.IsFalse(wall.IsSlotLocked(3), "Tier 4 must be fully unlocked at 180s.");
            Assert.IsFalse(wall.TryGetOverlayState(out Vector3 _, out float _, out float _), "LOCKED overlay must hide once fully unlocked.");
        }

        [TestCase(1f)]
        [TestCase(-1f)]
        public void PlinkoBoardGenerator_UpperSlots_RestoreSplitAndShareFreedWidthEqually(float mirrorX)
        {
            GameObject root = Track(new GameObject("UpperSlotsTest"));
            PlinkoBoardConfigSO cfg = Track(ScriptableObject.CreateInstance<PlinkoBoardConfigSO>());
            FactionDefinitionSO faction = CreateMinimalFaction("L");
            PhysicsMaterial2D mat = Track(new PhysicsMaterial2D("SlotMat"));
            PlinkoBoardBuildResult build = PlinkoBoardGenerator.Build(
                root.transform, mirrorX, 8, cfg, faction, mat, null);

            float width = PlinkoBoardGenerator.BoardWidth;
            float split = width / 5f;
            float extra = (width * 31f / 120f - split) / 2f;
            float[] expected = { width * 47f / 120f + extra, split, width * 42f / 120f + extra };
            string[] slots = { "Skill", "Split", "Unit" };
            float edge = -width / 2f;
            for (int i = 0; i < slots.Length; i++)
            {
                Assert.AreEqual(expected[i], PlinkoBoardGenerator.GetUpperSlotWidth(i), 0.001f);
                float center = (edge + expected[i] / 2f) * mirrorX;
                Transform slot = root.transform.Find("UpperSlot_" + slots[i]);
                Assert.AreEqual(center, slot.localPosition.x, 0.001f);
                Assert.AreEqual(center, build.UpperSlotLabelLocalPositions[i].x, 0.001f);
                Assert.AreEqual(expected[i] - 0.10f, slot.localScale.x, 0.001f);
                edge += expected[i];
                if (i < 2)
                    Assert.AreEqual(edge * mirrorX, root.transform.Find("UpperDivider_" + i).localPosition.x, 0.001f);
            }
            Assert.AreEqual(width / 2f, edge, 0.001f);
        }

        [TestCase(true, 17f, 49f)]
        [TestCase(false, 15f, 45f)]
        public void DefaultCannons_SwingAndScatterStayWithinLimits(bool upper, float min, float max)
        {
            var cfg = UnityEditor.AssetDatabase.LoadAssetAtPath<PlinkoBoardConfigSO>(
                "Assets/_Project/ScriptableObjects/Plinko/PlinkoConfig_Default.asset");
            Assert.IsNotNull(cfg);
            float phase = upper ? 0f : 1.7f;
            float lowTime = (1.5f * Mathf.PI - phase) / cfg.launcherSwingSpeed;
            float highTime = (2.5f * Mathf.PI - phase) / cfg.launcherSwingSpeed;
            Assert.AreEqual(min, cfg.EvaluateLaunchAngleDeg(upper, lowTime), 0.001f);
            Assert.AreEqual(max, cfg.EvaluateLaunchAngleDeg(upper, highTime), 0.001f);
            Assert.GreaterOrEqual(cfg.EvaluateLaunchAngleDeg(upper, lowTime, -4f), 15f);
            Assert.LessOrEqual(cfg.EvaluateLaunchAngleDeg(upper, highTime, 4f), 50f);
        }

        [TestCase("Reunion")]
        [TestCase("Kazimierz")]
        public void FactionRoster_UsesTieredDeploymentCosts(string faction)
        {
            var definition = UnityEditor.AssetDatabase.LoadAssetAtPath<FactionDefinitionSO>(
                $"Assets/_Project/ScriptableObjects/Factions/Faction_{faction}_Spine.asset");
            var costs = new[] { 1, 4, 9, 18 };
            for (int i = 0; i < costs.Length; i++)
            {
                Assert.AreEqual(i + 1, definition.roster[i].tier);
                Assert.AreEqual(costs[i], definition.roster[i].plinkoBallCost);
            }
        }

        [Test]
        public void BattleScenePresenter_Tier3HasCompactHealthAndBossKeepsFullBar()
        {
            MatchSetupSO setup = CreateMinimalMatchSetup();
            MatchEventBus bus = new MatchEventBus();
            BattleSimulation sim = new BattleSimulation(setup, bus, new DeterministicRng(71));

            UnitDefinitionSO t1 = Track(ScriptableObject.CreateInstance<UnitDefinitionSO>());
            t1.unitId = "u_t1"; t1.tier = 1; t1.archetype = UnitArchetype.Melee; t1.maxHp = 200f;
            UnitDefinitionSO t2 = Track(ScriptableObject.CreateInstance<UnitDefinitionSO>());
            t2.unitId = "u_t2"; t2.tier = 2; t2.archetype = UnitArchetype.Ranged; t2.maxHp = 160f;
            UnitDefinitionSO t3 = Track(ScriptableObject.CreateInstance<UnitDefinitionSO>());
            t3.unitId = "u_t3"; t3.tier = 3; t3.archetype = UnitArchetype.ShieldTank; t3.maxHp = 1200f; t3.initialShield = 250f;
            UnitDefinitionSO t4 = Track(ScriptableObject.CreateInstance<UnitDefinitionSO>());
            t4.unitId = "u_t4"; t4.tier = 4; t4.archetype = UnitArchetype.Boss; t4.maxHp = 2500f; t4.initialShield = 180f;

            sim.EnqueueSpawn(FactionSide.Left, t1);
            sim.EnqueueSpawn(FactionSide.Left, t2);
            sim.EnqueueSpawn(FactionSide.Left, t3);
            sim.EnqueueSpawn(FactionSide.Left, t4);

            GameObject presenterGo = Track(new GameObject("HpBarFilterPresenter"));
            BattleScenePresenter presenter = presenterGo.AddComponent<BattleScenePresenter>();
            presenter.Initialize(sim, bus, Color.red, Color.yellow, 0f, -12f);

            sim.Tick(0.02f);
            presenter.SyncFromSimulation();

            Transform v1 = presenterGo.transform.Find("UnitVisual_u_t1");
            Transform v2 = presenterGo.transform.Find("UnitVisual_u_t2");
            Transform v3 = presenterGo.transform.Find("UnitVisual_u_t3");
            Transform v4 = presenterGo.transform.Find("UnitVisual_u_t4");
            Assert.IsNotNull(v1);
            Assert.IsNotNull(v2);
            Assert.IsNotNull(v3);
            Assert.IsNotNull(v4);

            Assert.IsNull(v1.Find("HpBar"), "T1 unit must NOT display a health bar.");
            Assert.IsNull(v2.Find("HpBar"), "T2 unit must NOT display a health bar.");
            Assert.IsNotNull(v3.Find("HpBar"));
            Assert.IsNull(v3.Find("HpCrest"));
            Assert.IsNull(v4.Find("HpCrest"));
            Assert.Less(v3.Find("HpFrame").GetComponent<SpriteRenderer>().color.a, .5f);
            Assert.Less(v4.Find("HpFrame").GetComponent<SpriteRenderer>().color.a, .5f);
            Assert.Greater(v3.Find("HpBar").localScale.y, .08f);
            Assert.Greater(v4.Find("HpBar").localScale.y, .13f);
            Assert.Greater(presenter.CombatTextHeight(sim.Units[2].UnitId), v3.Find("HpBar").localPosition.y);
            Assert.Greater(presenter.CombatTextHeight(sim.Units[3].UnitId), v4.Find("HpBar").localPosition.y);
            Assert.Less(v3.Find("HpBar").localScale.x, v4.Find("HpBar").localScale.x);
            Assert.IsNull(v3.Find("ShieldBar"), "T3 unit must NOT display a shield bar.");
            Assert.IsNotNull(v4.Find("HpBar"), "T4 unit MUST display its health bar.");
            Assert.IsNotNull(v4.Find("HpFrame"), "T4 unit MUST display its health bar frame.");
            Assert.IsNotNull(v4.Find("ShieldBar"), "T4 unit MUST display its shield bar.");
            float full = v3.Find("HpBar").localScale.x;
            sim.Units[2].ApplyDamage(850f); // 250 shield and half of the 1200 HP.
            presenter.SyncFromSimulation();
            Assert.AreEqual(full * .5f, v3.Find("HpBar").localScale.x, .001f);

            presenter.ClearAll();
            sim.Dispose();
        }

        [Test]
        public void FactionPlinkoRig_UpperFireInterval_FollowsExactTimeSchedule()
        {
            Assert.AreEqual(5.0f, FactionPlinkoRig.GetUpperFireIntervalSeconds(0f), 0.001f);
            Assert.AreEqual(5.0f, FactionPlinkoRig.GetUpperFireIntervalSeconds(59.99f), 0.001f);
            Assert.AreEqual(4.0f, FactionPlinkoRig.GetUpperFireIntervalSeconds(60f), 0.001f);
            Assert.AreEqual(4.0f, FactionPlinkoRig.GetUpperFireIntervalSeconds(119.99f), 0.001f);
            Assert.AreEqual(3.0f, FactionPlinkoRig.GetUpperFireIntervalSeconds(120f), 0.001f);
            Assert.AreEqual(3.0f, FactionPlinkoRig.GetUpperFireIntervalSeconds(179.99f), 0.001f);
            Assert.AreEqual(2.0f, FactionPlinkoRig.GetUpperFireIntervalSeconds(180f), 0.001f);
            Assert.AreEqual(2.0f, FactionPlinkoRig.GetUpperFireIntervalSeconds(239.99f), 0.001f);
            Assert.AreEqual(1.0f, FactionPlinkoRig.GetUpperFireIntervalSeconds(240f), 0.001f);
            Assert.AreEqual(1.0f, FactionPlinkoRig.GetUpperFireIntervalSeconds(600f), 0.001f);
        }

        private MatchSetupSO CreateMinimalMatchSetup()
        {
            MatchSetupSO setup = Track(ScriptableObject.CreateInstance<MatchSetupSO>());
            setup.laneLength = 15f;
            setup.maxUnitsPerSide = 60;
            setup.leftFaction = CreateMinimalFaction("L");
            setup.rightFaction = CreateMinimalFaction("R");
            setup.plinkoConfig = Track(ScriptableObject.CreateInstance<PlinkoBoardConfigSO>());
            return setup;
        }

        private FactionDefinitionSO CreateMinimalFaction(string id)
        {
            FactionDefinitionSO f = Track(ScriptableObject.CreateInstance<FactionDefinitionSO>());
            f.factionId = id;
            f.factionName = id;
            f.baseMaxHp = 1000f;
            f.factionSkill = Track(ScriptableObject.CreateInstance<StatBuffFactionSkillSO>());
            f.roster = new UnitDefinitionSO[4];
            for (int i = 0; i < 4; i++)
            {
                UnitDefinitionSO u = Track(ScriptableObject.CreateInstance<UnitDefinitionSO>());
                u.unitId = id + "_" + i;
                f.roster[i] = u;
            }
            return f;
        }

        private T Track<T>(T obj) where T : Object
        {
            _created.Add(obj);
            return obj;
        }
    }
}
