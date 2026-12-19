using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using ArknightsPlinko.Battle;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;
using ArknightsPlinko.Editor;
using ArknightsPlinko.Visual;

namespace ArknightsPlinko.Tests.EditMode
{
    public class VisualAdapterTests
    {
        private sealed class FakeSpineVisual : IUnitVisual
        {
            public GameObject RootObject { get; }
            public bool Initialized { get; private set; }
            public FactionSide Side { get; private set; }
            public float ImpactOffset { get; }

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
            public void PlayDie() { }
            public void SetBuffHighlight(bool active) { }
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
