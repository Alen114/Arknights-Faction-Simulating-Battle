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
                presenter.SyncFromSimulation();
            }

            Assert.IsTrue(capturedVisual.DiePlayed, "Unit death must trigger Spine Die clip.");
            Assert.AreEqual(0, sim.Units.Count, "Simulation should clean up expired dead unit after 0.75s.");
            Assert.GreaterOrEqual(presenter.ActiveDyingGhostCount, 1, "Presenter must keep dying ghost alive to complete Darken -> Dissolve -> Shards.");
            Assert.Greater(capturedVisual.MaxDarkenSeen, 0.9f, "Corpse must darken toward black silhouette after Die clip.");

            // Advance remaining dissolve duration (~0.68s) until ghost finishes and self-cleans
            for (int i = 0; i < 40; i++)
            {
                presenter.SyncFromSimulation();
            }

            Assert.Greater(capturedVisual.MaxDissolveSeen, 0.9f, "Darkened corpse must finish full dissolve sweep.");
            Assert.AreEqual(0, presenter.ActiveDyingGhostCount, "Completed dying ghost must destroy itself cleanly.");
            presenter.ClearAll();
            sim.Dispose();
        }

        [Test]
        public void PlinkoConveyorPegTrack_CurvedArcSpacingIsSafeForBallPassageAndSymmetric()
        {
            GameObject root = Track(new GameObject("ConveyorTestRoot"));
            PlinkoBoardConfigSO cfg = Track(ScriptableObject.CreateInstance<PlinkoBoardConfigSO>());
            cfg.upperPegCols = 10;
            cfg.lowerPegCols = 9;
            FactionDefinitionSO faction = CreateMinimalFaction("L");
            PhysicsMaterial2D mat = Track(new PhysicsMaterial2D("TestMat"));

            PlinkoBoardBuildResult build = PlinkoBoardGenerator.Build(
                root.transform, 1f, 8, cfg, faction, mat, null);

            Assert.IsNotNull(build.UpperPegTrack);
            Assert.IsNotNull(build.LowerPegTrack);
            Assert.AreEqual(10, build.UpperPegTrack.PegCount);
            Assert.AreEqual(9, build.LowerPegTrack.PegCount);

            // Verify convex parabolic arc curvature (center strictly higher than both endpoints!)
            Vector2 uStart = build.UpperPegTrack.EvaluateLocalPosition(0f);
            Vector2 uMid = build.UpperPegTrack.EvaluateLocalPosition(0.5f);
            Vector2 uEnd = build.UpperPegTrack.EvaluateLocalPosition(1f);
            Assert.Greater(uMid.y, uStart.y + 0.30f, "Upper conveyor pegs must curve in a visible convex arc.");
            Assert.AreEqual(uStart.y, uEnd.y, 0.001f, "Upper arc endpoints must be horizontally symmetric.");

            Vector2 lStart = build.LowerPegTrack.EvaluateLocalPosition(0f);
            Vector2 lMid = build.LowerPegTrack.EvaluateLocalPosition(0.5f);
            Vector2 lEnd = build.LowerPegTrack.EvaluateLocalPosition(1f);
            Assert.Greater(lMid.y, lStart.y + 0.25f, "Lower conveyor pegs must curve in a visible convex arc.");
            Assert.AreEqual(lStart.y, lEnd.y, 0.001f, "Lower arc endpoints must be horizontally symmetric.");

            // Verify adjacent peg center-to-center spacing leaves >= 1.7x ball diameter (0.25u) clear gap so balls NEVER jam
            float minUpperSpacing = Vector2.Distance(
                build.UpperPegTrack.EvaluateLocalPosition(0f),
                build.UpperPegTrack.EvaluateLocalPosition(1f / build.UpperPegTrack.PegCount));
            float minLowerSpacing = Vector2.Distance(
                build.LowerPegTrack.EvaluateLocalPosition(0f),
                build.LowerPegTrack.EvaluateLocalPosition(1f / build.LowerPegTrack.PegCount));

            Assert.GreaterOrEqual(minUpperSpacing - 0.19f, 0.42f, "Upper peg clear gap must comfortably exceed ball diameter (0.25u).");
            Assert.GreaterOrEqual(minLowerSpacing - 0.19f, 0.45f, "Lower peg clear gap must comfortably exceed ball diameter (0.25u).");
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

        [Test]
        public void PlinkoBoardGenerator_UpperSlots_ShrinksSplitByTwoFifthsAndGivesWidthToUnit()
        {
            GameObject leftRoot = Track(new GameObject("LeftUpperSlotsTest"));
            PlinkoBoardConfigSO cfg = Track(ScriptableObject.CreateInstance<PlinkoBoardConfigSO>());
            FactionDefinitionSO faction = CreateMinimalFaction("L");
            PhysicsMaterial2D mat = Track(new PhysicsMaterial2D("SlotMat"));

            PlinkoBoardBuildResult build = PlinkoBoardGenerator.Build(
                leftRoot.transform, 1f, 8, cfg, faction, mat, null);

            float originalThird = PlinkoBoardGenerator.BoardWidth / 3f;
            float skillW = PlinkoBoardGenerator.GetUpperSlotWidth(0);
            float splitW = PlinkoBoardGenerator.GetUpperSlotWidth(1);
            float unitW = PlinkoBoardGenerator.GetUpperSlotWidth(2);

            Assert.AreEqual(originalThird, skillW, 0.001f, "SKILL slot width must stay unchanged (1/3).");
            Assert.AreEqual(originalThird * 0.6f, splitW, 0.001f, "SPLIT slot width must shrink by exactly 2/5 (to 3/5 of 1/3 = 1/5).");
            Assert.AreEqual(originalThird * 1.4f, unitW, 0.001f, "UNIT slot must receive the exact 2/5 removed from SPLIT.");
            Assert.AreEqual(PlinkoBoardGenerator.BoardWidth, skillW + splitW + unitW, 0.001f, "Three upper slots must sum exactly to BoardWidth.");

            Assert.AreEqual(-2.5333f, build.UpperSlotLabelLocalPositions[0].x, 0.01f, "SKILL label X must stay unchanged.");
            Assert.AreEqual(-0.5067f, build.UpperSlotLabelLocalPositions[1].x, 0.01f, "SPLIT label X must shift to narrowed center.");
            Assert.AreEqual(2.0267f, build.UpperSlotLabelLocalPositions[2].x, 0.01f, "UNIT label X must shift to enlarged center.");

            // Check physical trigger widths & divider placements in hierarchy
            Transform skillObj = leftRoot.transform.Find("UpperSlot_Skill");
            Transform splitObj = leftRoot.transform.Find("UpperSlot_Split");
            Transform unitObj = leftRoot.transform.Find("UpperSlot_Unit");
            Transform div0 = leftRoot.transform.Find("UpperDivider_0");
            Transform div1 = leftRoot.transform.Find("UpperDivider_1");
            Assert.IsNotNull(skillObj);
            Assert.IsNotNull(splitObj);
            Assert.IsNotNull(unitObj);
            Assert.AreEqual(skillW - 0.10f, skillObj.localScale.x, 0.01f);
            Assert.AreEqual(splitW - 0.10f, splitObj.localScale.x, 0.01f);
            Assert.AreEqual(unitW - 0.10f, unitObj.localScale.x, 0.01f);
            Assert.AreEqual(-PlinkoBoardGenerator.BoardWidth / 6f, div0.localPosition.x, 0.01f, "Divider between SKILL and SPLIT stays fixed.");
            Assert.AreEqual(PlinkoBoardGenerator.BoardWidth / 30f, div1.localPosition.x, 0.01f, "Divider between SPLIT and UNIT shifts toward SKILL.");
        }

        [Test]
        public void BattleScenePresenter_OnlyTier4UnitsShowHealthBars()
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
            Assert.IsNull(v3.Find("HpBar"), "T3 unit must NOT display a health bar.");
            Assert.IsNull(v3.Find("ShieldBar"), "T3 unit must NOT display a shield bar.");
            Assert.IsNotNull(v4.Find("HpBar"), "T4 unit MUST display its health bar.");
            Assert.IsNotNull(v4.Find("HpFrame"), "T4 unit MUST display its health bar frame.");
            Assert.IsNotNull(v4.Find("ShieldBar"), "T4 unit MUST display its shield bar.");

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
