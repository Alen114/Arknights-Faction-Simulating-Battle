using System.Linq;
using System.Reflection;
using ArknightsPlinko.Battle;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;
using ArknightsPlinko.UI;
using ArknightsPlinko.Visual;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace ArknightsPlinko.Tests.EditMode
{
    public class EpisodeThreePresentationTests
    {
        private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
        private static readonly System.Type SpineAdapter = System.Type.GetType(
            "ArknightsPlinko.Visual.Spine38.Spine38UnitVisual, ArknightsPlinko.Visual.Spine38");

        private static MatchSetupSO Match()
        {
            var setup = Resources.Load<MatchSetupSO>("Episodes/EP03/MatchSetup_EP03");
            if (setup == null) Assert.Ignore("Needs the local EP03 assets.");
            return setup;
        }

        private static BattleUnitState Place(BattleSimulation sim, FactionSide side, UnitDefinitionSO def) =>
            (BattleUnitState)typeof(BattleSimulation).GetMethod("AddAt", Hidden)
                .Invoke(sim, new object[] { side, def, 20f, 0f });

        [TestCase(0, "enemy_1433_dsbasi", 15)]
        [TestCase(1, "enemy_1436_dsdivi", 8)]
        [TestCase(2, "enemy_1437_dsfull", 13)]
        public void BlueModelAndPortraitKeepTheOriginalHitFrame(int slot, string blue, int hitFrame)
        {
            var def = Match().rightFaction.roster[slot];
            Assert.AreEqual(blue + "_2", def.unitId);
            var folder = "Assets/_Project/Art/SpineEnemies/" + blue + "/";
            Assert.AreEqual(folder + "icon.png", AssetDatabase.GetAssetPath(def.iconSprite));
            Assert.AreEqual(folder + blue + "_SkeletonData.asset",
                AssetDatabase.GetAssetPath(def.spineAnimationMap.skeletonDataAsset));
            Assert.NotNull(SpineAdapter);
            var root = new GameObject("Blue appearance");
            try
            {
                var view = (IUnitVisual)root.AddComponent(SpineAdapter);
                view.Initialize(def, FactionSide.Right);
                Assert.IsTrue(view.TryGetImpactTimeOffset(out var impact));
                Assert.AreEqual(hitFrame / 30f, impact, .0001f);
                var idle = SpineAdapter.GetMethod("CreateSpineIdleStandee", BindingFlags.NonPublic | BindingFlags.Static);
                Assert.NotNull(idle.Invoke(null, new object[] { root.transform, def, 13, 1f, 1, true }));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void InfantrySpreadsOnlyAlongXWithoutChangingCombatCoordinates()
        {
            var setup = Match();
            var bus = new MatchEventBus();
            var sim = new BattleSimulation(setup, bus, new DeterministicRng(238));
            var root = new GameObject("Horizontal formation");
            try
            {
                var presenter = root.AddComponent<BattleScenePresenter>();
                presenter.Initialize(sim, bus, Color.red, Color.blue, 3, -2);
                foreach (var def in setup.leftFaction.roster)
                {
                    Place(sim, FactionSide.Left, def);
                    Place(sim, FactionSide.Left, def.summon);
                }
                foreach (var def in setup.rightFaction.roster) Place(sim, FactionSide.Right, def);
                var more = Enumerable.Range(0, 6).Select(_ => Place(sim, FactionSide.Right, setup.rightFaction.roster[0])).ToArray();
                var firstHits = sim.Units.ToDictionary(u => u.UnitId, u => presenter.DamageTextOffset(u.UnitId));
                presenter.SyncFromSimulation(.02f);
                var shifts = sim.Units.ToDictionary(u => u.UnitId, u => presenter.UnitDisplayShift(u.UnitId));
                Assert.AreEqual(more.Length, more.Select(u => shifts[u.UnitId]).Distinct().Count());
                Assert.Greater(more.Max(u => shifts[u.UnitId]) - more.Min(u => shifts[u.UnitId]), .21f);
                presenter.SyncFromSimulation(.14f);
                foreach (var unit in sim.Units)
                {
                    var shift = shifts[unit.UnitId];
                    Assert.AreEqual(shift, firstHits[unit.UnitId].x);
                    Assert.AreEqual(firstHits[unit.UnitId], presenter.DamageTextOffset(unit.UnitId));
                    Assert.AreEqual(20f, unit.X);
                    Assert.AreEqual(0f, unit.VisualYOffset);
                    Assert.AreEqual(shift, presenter.DisplayOffset(unit.UnitId), .0001f);
                    Assert.LessOrEqual(Mathf.Abs(shift), .18f);
                    if (unit.IsRelic || unit.Definition.tier == 4) Assert.AreEqual(0f, shift);
                    else Assert.AreNotEqual(0f, shift);
                }
                var shadows = root.GetComponentsInChildren<Transform>().Where(t => t.name == "UnitGroundShadow").ToArray();
                Assert.AreEqual(sim.Units.Count, shadows.Length);
                foreach (var shadow in shadows) Assert.AreEqual(-2f, shadow.parent.position.y, .0001f);
            }
            finally { sim.Dispose(); Object.DestroyImmediate(root); }
        }

        [Test]
        public void StackedElitesKeepIndependentHealthAndDamageTrailsOnTheirOwnHeads()
        {
            var setup = Match();
            var bus = new MatchEventBus();
            var sim = new BattleSimulation(setup, bus, new DeterministicRng(239));
            var root = new GameObject("Stacked elite meters");
            try
            {
                var presenter = root.AddComponent<BattleScenePresenter>();
                presenter.Initialize(sim, bus, Color.red, Color.blue, 0, -2);
                var a = Place(sim, FactionSide.Right, setup.rightFaction.roster[2]);
                var b = Place(sim, FactionSide.Right, setup.rightFaction.roster[2]);
                presenter.SyncFromSimulation(.02f);
                var meters = root.GetComponentsInChildren<SpriteRenderer>().Where(t => t.name == "HpBar").ToArray();
                Assert.AreEqual(2, meters.Length);
                SpriteRenderer Meter(BattleUnitState u) => meters.Single(m =>
                    Mathf.Abs(m.transform.position.x - u.X - presenter.UnitDisplayShift(u.UnitId)) < .0001f);
                var first = Meter(a);
                var second = Meter(b);
                Assert.AreNotSame(first, second);
                Assert.AreEqual(first.transform.localPosition, second.transform.localPosition);
                Assert.AreEqual(0, first.transform.localPosition.x, .0001f);
                Assert.IsTrue(first.bounds.Intersects(second.bounds));
                var offset = first.transform.localPosition;
                if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
                Assert.AreSame(first.sharedMaterial, second.sharedMaterial);
                Assert.AreEqual("ArknightsPlinko/CombatMeter", first.sharedMaterial.shader.name);
                Assert.IsFalse(ShaderUtil.ShaderHasError(first.sharedMaterial.shader));
                var block = new MaterialPropertyBlock();
                Vector4 Read(SpriteRenderer bar)
                {
                    bar.GetPropertyBlock(block);
                    return block.GetVector("_Meter");
                }
                a.ApplyDamage(a.MaxHp * .5f);
                a.MoveForward(1, 1, sim.LaneLength);
                presenter.SyncFromSimulation(.02f);
                Assert.AreSame(first, Meter(a));
                Assert.AreEqual(offset, first.transform.localPosition);
                Assert.AreEqual(.5f, Read(first).x, .0001f);
                Assert.AreEqual(1f, Read(first).y, .0001f);
                Assert.AreEqual(1f, Read(second).x, .0001f);
                presenter.SyncFromSimulation(.2f);
                presenter.SyncFromSimulation(.8f);
                Assert.AreEqual(.5f, Read(first).y, .0001f);
            }
            finally { sim.Dispose(); Object.DestroyImmediate(root); }
        }

        [Test]
        public void NeuralWaveHasRoomForTheFullOuterEchoWithoutChangingItsRadius()
        {
            var root = new GameObject("Neural wave clearance");
            try
            {
                var presenter = root.AddComponent<BattleScenePresenter>();
                var centre = new Vector3(1, 2, 0);
                typeof(BattleScenePresenter).GetMethod("ShowNeuralWave", Hidden).Invoke(presenter, new object[] { centre });
                var ring = root.transform.Find("NeuralWave").GetComponent<SpriteRenderer>();
                Assert.AreEqual(centre, ring.bounds.center);
                Assert.IsFalse(ShaderUtil.ShaderHasError(ring.sharedMaterial.shader));
                var block = new MaterialPropertyBlock();
                ring.GetPropertyBlock(block);
                var wave = block.GetVector("_Wave");
                Assert.AreEqual(1f, wave.x);
                // At the end: radius 1, crest noise up to .018, echo .075, soft fade .12.
                Assert.Greater(wave.w, 1f + .018f + .075f + .12f);
                Assert.AreEqual(13.5f, ring.bounds.size.x / wave.w, .001f);
                Assert.AreEqual(6.5f, ring.bounds.size.y / wave.w, .001f);
                presenter.ClearAll();
                Assert.IsNull(root.transform.Find("NeuralWave"));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [TestCase(0, true, "enemy_msfyin_idle_02")]
        [TestCase(1, true, "enemy_msfzhi_idle_02")]
        [TestCase(2, true, "enemy_msfden_idle_02")]
        [TestCase(3, true, "enemy_msfji_idle_02")]
        [TestCase(2, false, "enemy_sfden_02_buff_01")]
        [TestCase(3, false, "enemy_sfji_02_buff_01")]
        [TestCase(6, false, "passenger")]
        [TestCase(7, false, "enemy_dsbish_c1_buff_01")]
        public void LiveResizePreservesSpineTrackAndResizesExistingAttachments(int slot, bool relic, string effect)
        {
            var setup = Match();
            var side = slot >= 4 ? FactionSide.Right : FactionSide.Left;
            var source = (slot >= 4 ? setup.rightFaction : setup.leftFaction).roster[slot % 4];
            var def = Object.Instantiate(relic ? source.summon : source);
            var bus = new MatchEventBus();
            var sim = new BattleSimulation(setup, bus, new DeterministicRng(73));
            var root = new GameObject("Live visuals");
            const BindingFlags provider = BindingFlags.NonPublic | BindingFlags.Static;
            var creator = typeof(UnitVisualFactory).GetField("_spineCreator", provider);
            var previous = creator.GetValue(null);
            try
            {
                creator.SetValue(null, (System.Func<Transform, UnitDefinitionSO, IUnitVisual>)((parent, unit) =>
                {
                    var go = new GameObject("Actor");
                    go.transform.SetParent(parent, false);
                    return (IUnitVisual)go.AddComponent(SpineAdapter);
                }));
                var presenter = root.AddComponent<BattleScenePresenter>();
                presenter.Initialize(sim, bus, Color.red, Color.blue, 0f, -2f);
                var unit = Place(sim, side, def);
                presenter.SyncFromSimulation(.02f);
                if (effect == "passenger") effect = unit.BreederChildTier == 2 ? "enemy_dsfull_buff_02" : "enemy_dsfull_buff_04";
                var actor = root.transform.Find("Actor");
                var mesh = actor.Find("Skeleton");
                var anchor = presenter.DamageTextOffset(unit.UnitId).y;
                var shadow = actor.Find("UnitGroundShadow");
                var fx = actor.Find(effect);
                var meter = actor.Find("HpBar");
                Assert.NotNull(fx, effect);
                Assert.IsTrue(shadow.GetComponent<SpriteRenderer>().enabled);
                var visual = (IUnitVisual)actor.GetComponent(SpineAdapter);
                if (!unit.IsMaritus && !relic) visual.PlayAttack(def.attackInterval);
                var anim = SpineAdapter.GetField("_skeletonAnim", Hidden).GetValue(visual);
                var state = anim.GetType().GetProperty("AnimationState").GetValue(anim);
                object Current() => state.GetType().GetMethod("GetCurrent").Invoke(state, new object[] { 0 });
                var track = Current();
                var time = track.GetType().GetProperty("TrackTime");
                time.SetValue(track, .11f);
                var feet = actor.position;
                var origin = mesh.localPosition;
                float initialScale = mesh.localScale.x, initialShadow = shadow.localScale.x;
                float initialEffect = fx.localScale.x, initialHeight = meter == null ? 0 : meter.position.y;
                def.visualScale *= .75f;
                presenter.SyncFromSimulation(0f); // Live tuning also runs with the game paused.
                Assert.AreSame(track, Current());
                Assert.AreEqual(.11f, (float)time.GetValue(track), .0001f);
                Assert.AreEqual(feet, actor.position);
                Assert.AreEqual(origin, mesh.localPosition);
                Assert.AreEqual(initialScale * .75f, mesh.localScale.x, .0001f);
                float altitude = unit.IsMaritus ? BattleScenePresenter.MaritusAltitude : 0f;
                Assert.AreEqual(altitude + (anchor - altitude) * .75f,
                    presenter.DamageTextOffset(unit.UnitId).y, .0001f);
                Assert.AreEqual(initialShadow * .75f, shadow.localScale.x, .0001f);
                Assert.AreEqual(initialEffect * .75f, fx.localScale.x, .0001f);
                Assert.AreSame(fx, actor.Find(effect));
                if (meter != null) Assert.Less(meter.position.y, initialHeight);
                if (relic)
                {
                    Place(sim, side, def);
                    presenter.SyncFromSimulation(.02f);
                    var copies = root.GetComponentsInChildren<Transform>().Where(t => t.name == effect).ToArray();
                    Assert.AreEqual(2, copies.Length);
                    Assert.AreEqual(copies[0].localScale.x, copies[1].localScale.x, .0001f);
                    Assert.AreEqual(copies[0].localPosition.y, copies[1].localPosition.y, .0001f);
                }
            }
            finally
            {
                creator.SetValue(null, previous);
                sim.Dispose();
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(def);
            }
        }

        [Test]
        public void HitsOverlapAtTheVictimFollowThreeShortPathsAndFadeAtBothEnds()
        {
            var root = new GameObject("Damage numbers");
            try
            {
                var pool = root.AddComponent<FloatingDamageTextPool>();
                var camera = root.AddComponent<Camera>();
                camera.orthographicSize = 8;
                pool.SetCamera(camera, true, true);
                var bars = new[] { new Rect(-2, 2, 4, .25f) };
                var origin = Vector3.up * 1.7f;
                for (int n = 0; n < 24; ++n) pool.Spawn(origin, 30, Color.blue);
                pool.PlaceAboveMeters(bars);
                var labels = root.GetComponentsInChildren<TextMeshPro>();
                Assert.AreEqual(24, labels.Length);
                Assert.IsTrue(labels.All(l => l.color.a == 0f && l.text == "30"));
                Assert.IsTrue(labels.All(l => l.transform.position == origin));
                void Advance(float delta)
                {
                    typeof(FloatingDamageTextPool).GetMethod("Advance", Hidden).Invoke(pool, new object[] { delta });
                    pool.PlaceAboveMeters(bars);
                }
                Advance(.03f);
                Assert.IsTrue(labels.All(l => l.color.a > 0 && l.color.a < 1));
                Advance(.20f);
                var movement = labels.Select(l => l.transform.position - origin).ToArray();
                Assert.Greater(movement.Max(v => v.y) - movement.Min(v => v.y), .1f);
                Assert.IsTrue(movement.All(v => v.x == 0f || Mathf.Abs(Mathf.Abs(v.x / v.y) - .42f) < .001f));
                Assert.IsTrue(movement.Any(v => v.x == 0f));
                Assert.Less(movement.Min(v => v.x), -.05f);
                Assert.Greater(movement.Max(v => v.x), .05f);
                Assert.IsTrue(labels.All(l => l.color.a > .95f && l.transform.position.y > origin.y));
                bars[0] = new Rect(-3, 4, 6, 1);
                Advance(.29f);
                Assert.IsTrue(labels.All(l => l.color.a > 0 && l.color.a < .4f));
                foreach (var label in labels)
                {
                    var delta = label.transform.position - origin;
                    Assert.LessOrEqual(Mathf.Abs(delta.x), .4f);
                    Assert.That(delta.y, Is.InRange(.5f, .94f));
                }
                Advance(.10f);
                Assert.AreEqual(0, pool.ActiveCount);
                Assert.AreEqual(24, pool.PooledCount);
                // A side camera can still see hits outside the main viewport.
                var far = new Vector3(23f, 1.8f);
                pool.Spawn(far, 150, Color.red);
                pool.PlaceAboveMeters(bars);
                var heavy = root.GetComponentInChildren<TextMeshPro>();
                Assert.AreEqual(far, heavy.transform.position);
                var ink = heavy.fontSharedMaterial;
                var shadow = new MaterialPropertyBlock();
                heavy.renderer.GetPropertyBlock(shadow);
                Assert.Greater(shadow.GetColor("_UnderlayColor").a, ink.GetColor("_UnderlayColor").a);
                Assert.Greater(shadow.GetFloat("_UnderlayDilate"), ink.GetFloat("_UnderlayDilate"));
                pool.ClearAll();
                pool.SpawnHeal(origin, 45);
                Assert.AreSame(heavy, root.GetComponentInChildren<TextMeshPro>());
                Assert.AreSame(ink, heavy.fontSharedMaterial);
                heavy.renderer.GetPropertyBlock(shadow);
                Assert.IsTrue(shadow.isEmpty);
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
