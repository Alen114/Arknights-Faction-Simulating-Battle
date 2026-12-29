using System.Linq;
using System.Reflection;
using ArknightsPlinko.Battle;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;
using ArknightsPlinko.Visual;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ArknightsPlinko.Tests.EditMode
{
    public class EpisodeThreeFxTests
    {
        [Test]
        public void LocalEffectsRetainMeshesLinksAnimationAndTrailMaterials()
        {
            var effects = Resources.LoadAll<GameObject>("EP03FX");
            if (effects.Length == 0) Assert.Ignore("EP03 local effects are optional.");
            Assert.AreEqual(63, effects.Length);
            Assert.AreEqual(20, effects.Count(e => e.name.StartsWith("enemy_dsbish_")));
            // The 128px opaque texture of the same name paints black squares on the floor.
            var fog = effects.Single(g => g.name == "enemy_sfden_skill_range_01");
            var smoke = fog.GetComponentsInChildren<ParticleSystemRenderer>(true)
                .Single(r => r.name == "smoke_01 (2)").sharedMaterial.mainTexture;
            Assert.AreEqual(512, smoke.width);
            var source = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(smoke));
            Assert.IsTrue(source.DoesSourceTextureHaveAlpha());
            for (int i = 1; i <= 3; ++i)
            {
                var mark = effects.Single(g => g.name == "common_061_numb_0" + i);
                var symbol = mark.GetComponentsInChildren<ParticleSystemRenderer>(true).Single(r => r.enabled && r.name != "fixed");
                Assert.AreEqual("common_numb0" + (4 - i), symbol.sharedMaterial.mainTexture.name);
                Assert.IsTrue(symbol.GetComponent<ParticleSystem>().main.loop);
            }
            var discharge = effects.Single(g => g.name == "common_061_numb_hit_01");
            Assert.IsTrue(discharge.GetComponentsInChildren<ParticleSystem>(true).Any(s => s.name == "canliushandian"));
            int systems = 0, shapes = 0, lines = 0, motion = 0, trails = 0;
            foreach (var effect in effects)
            {
                Assert.IsFalse(effect.activeSelf, effect.name);
                foreach (var ps in effect.GetComponentsInChildren<ParticleSystem>(true))
                {
                    systems++;
                    if (ps.shape.mesh != null) shapes++;
                    if (ps.trails.enabled)
                        Assert.IsNotNull(ps.GetComponent<ParticleSystemRenderer>().sharedMaterials[1], effect.name);
                }
                foreach (var renderer in effect.GetComponentsInChildren<Renderer>(true))
                {
                    if (!renderer.enabled) continue;
                    string label = effect.name + "/" + renderer.name;
                    var mat = renderer.sharedMaterial;
                    Assert.IsNotNull(mat, label);
                    Assert.AreEqual("ArknightsPlinko/TerraParticles", mat.shader.name, label);
                    Assert.IsFalse(ShaderUtil.ShaderHasError(mat.shader), label);
                    // A pair of native flow layers intentionally contains only a dissolve mask.
                    Assert.IsTrue(mat.mainTexture != null || mat.GetTexture("_DissolveTex") != null, label);
                    if (renderer is ParticleSystemRenderer pr && pr.renderMode == ParticleSystemRenderMode.Mesh)
                        Assert.IsNotNull(pr.mesh, label);
                    if (renderer is MeshRenderer) Assert.IsNotNull(renderer.GetComponent<MeshFilter>().sharedMesh, label);
                    if (renderer is TrailRenderer) trails++;
                    if (renderer is LineRenderer line)
                    {
                        lines++;
                        Assert.IsTrue(line.useWorldSpace);
                        Assert.AreEqual(2, line.positionCount);
                        Assert.IsTrue(mat.IsKeywordEnabled("TERRA_RAM"));
                        Assert.IsNotNull(mat.GetTexture("_DisturbTex"));
                        Assert.IsNotNull(mat.GetTexture("_DissolveTex"));
                        var alpha = effect.GetComponent<BossFxMotion>().tracks.Single(t => t.property == "_Amount");
                        Assert.AreEqual(line, alpha.target);
                        Assert.Greater(alpha.samples.Length, 1);
                    }
                }
                if (effect.GetComponent<BossFxMotion>() != null) motion++;
            }
            Assert.AreEqual(289, systems);
            Assert.AreEqual(6, shapes);
            Assert.AreEqual(3, lines);
            Assert.AreEqual(5, trails);
            Assert.AreEqual(16, motion);
        }

        [Test]
        public void LampKeepsBothTheGroundBurstAndMovingSmokeWithoutChangingTheSharedPrefab()
        {
            var setup = Resources.Load<MatchSetupSO>("Episodes/EP03/MatchSetup_EP03");
            var shared = Resources.Load<GameObject>("BossFX/common_invisible");
            if (setup == null || shared == null || Resources.Load<GameObject>("EP03FX/enemy_sfden_skill_range_01") == null)
                Assert.Ignore("Requires local concealment effects.");
            var bus = new MatchEventBus();
            var simulation = new BattleSimulation(setup, bus, new DeterministicRng(238));
            var root = new GameObject("EP03 lamp fixture");
            try
            {
                var presenter = root.AddComponent<BattleScenePresenter>();
                presenter.Initialize(simulation, bus, Color.blue, Color.red);
                const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
                var add = typeof(BattleSimulation).GetMethod("AddAt", hidden);
                BattleUnitState Place(UnitDefinitionSO def, float x) => (BattleUnitState)add.Invoke(simulation,
                    new object[] { FactionSide.Left, def, x, 0f });
                var caster = Place(setup.leftFaction.roster[2], 20);
                var stamp = Place(setup.leftFaction.roster[0], 21);
                var relic = Place(stamp.Definition.summon, 22);
                var original = shared.GetComponentsInChildren<ParticleSystem>(true).Single(p => p.name == "yanwu");
                var alpha = original.main.startColor.color.a;
                presenter.SyncFromSimulation(.02f);
                typeof(BattleSimulation).GetMethod("ConcealAllies", hidden).Invoke(simulation, new object[] { caster });
                simulation.Tick(.02f);
                presenter.SyncFromSimulation(.02f);
                ParticleSystem[] Active() => root.GetComponentsInChildren<ParticleSystem>();
                Assert.IsTrue(stamp.Hidden && relic.Hidden && !caster.Hidden);
                Assert.AreEqual(1, Active().Count(p => p.name == "fog_01"));
                var puff = Active().Single(p => p.name == "smoke_01 (2)");
                Assert.IsTrue(puff.GetComponent<Renderer>().enabled);
                Assert.AreEqual(15, puff.emission.GetBurst(0).count.constant);
                var personal = Active().Where(p => p.name == "yanwu").ToList();
                Assert.AreEqual(2, personal.Count);
                Assert.IsTrue(personal.All(p => p.main.startColor.color.a >= alpha - .001f));
                Assert.AreEqual(alpha, original.main.startColor.color.a);
                float x = puff.transform.position.x;
                float[] old = personal.Select(p => p.transform.position.x).ToArray();
                simulation.Tick(.2f);
                presenter.SyncFromSimulation(.2f);
                Assert.AreEqual(x, puff.transform.position.x, .001f);
                for (int i = 0; i < personal.Count; ++i)
                    Assert.Greater(personal[i].transform.position.x, old[i]);
                for (int i = 0; i < 31; ++i) simulation.Tick(.1f);
                presenter.SyncFromSimulation(3.1f);
                Assert.IsFalse(Active().Any(p => p.name == "yanwu" || p.name == "smoke_01 (2)"));
            }
            finally { simulation.Dispose(); Object.DestroyImmediate(root); }
        }

        [Test]
        public void ThreeInterruptionsEmptyTheLightningWithoutAStunOrHalberdSwing()
        {
            var setup = Resources.Load<MatchSetupSO>("Episodes/EP03/MatchSetup_EP03");
            if (setup == null || Resources.Load<GameObject>("EP03FX/common_061_numb_03") == null)
                Assert.Ignore("Requires the local EP03 paralysis effects.");
            var bus = new MatchEventBus();
            var simulation = new BattleSimulation(setup, bus, new DeterministicRng(239));
            var root = new GameObject("EP03 paralysis fixture");
            try
            {
                var presenter = root.AddComponent<BattleScenePresenter>();
                presenter.Initialize(simulation, bus, Color.blue, Color.red);
                const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
                var sword = (BattleUnitState)typeof(BattleSimulation).GetMethod("AddAt", hidden).Invoke(simulation,
                    new object[] { FactionSide.Left, setup.leftFaction.roster[3], 20f, 0f });
                presenter.SyncFromSimulation(.02f);
                typeof(BattleSimulation).GetMethod("AddNeural", hidden).Invoke(simulation,
                    new object[] { sword, sword.NeuralLimit, "enemy_1433_dsbasi_2" });
                int Count(string name) => root.GetComponentsInChildren<Transform>().Count(t => t.name == name);
                for (int layer = 3; layer >= 1; --layer)
                {
                    sword.BeginWindup();
                    sword.AdvanceWindup(sword.WindupSeconds - .03f);
                    presenter.SyncFromSimulation(.02f);
                    Assert.AreEqual(1, Count("common_061_numb_0" + layer));
                    Assert.AreEqual(0, Count("enemy_sfji_02_attack_02_start_02"));
                    simulation.Tick(.04f);
                    presenter.SyncFromSimulation(.04f);
                    Assert.Greater(sword.PalsyRemaining, 0f);
                    Assert.AreEqual(0, Count("common_061_numb_0" + layer));
                    Assert.AreEqual(1, Count("common_061_numb_hit_01"));
                    Assert.AreEqual(0, Count("buff_stun"));
                    Assert.AreEqual(4, sword.BladesRemaining);
                    simulation.Tick(.7f);
                    presenter.SyncFromSimulation(.7f);
                    Assert.AreEqual(UnitActionPhase.InterruptedCooldown, sword.Phase);
                    Assert.AreEqual(0, Count("enemy_sfji_02_attack_02_start_02"),
                        "Releasing the interrupted pose must not resume the slash.");
                }
                Assert.AreEqual(0, Count("common_061_numb_hit_01"));
                sword.BeginWindup();
                sword.AdvanceWindup(sword.WindupSeconds - .03f);
                presenter.SyncFromSimulation(.02f);
                Assert.AreEqual(1, Count("enemy_sfji_02_attack_02_start_02"));
            }
            finally { simulation.Dispose(); Object.DestroyImmediate(root); }
        }

        [TestCase(FactionSide.Left, 1, "enemy_sfji_02_attack_02_start_02")]
        [TestCase(FactionSide.Right, 0, "enemy_sfji_attack_01_start_01")]
        public void SlashSpansTheWeaponFromTheGripOnEitherSide(FactionSide side, int blades, string effect)
        {
            var setup = Resources.Load<MatchSetupSO>("Episodes/EP03/MatchSetup_EP03");
            if (setup == null || Resources.Load<GameObject>("EP03FX/" + effect) == null)
                Assert.Ignore("Requires the local EP03 match and effects.");
            setup = Object.Instantiate(setup);
            var sword = setup.leftFaction.roster[3];
            if (side == FactionSide.Right)
                (setup.leftFaction, setup.rightFaction) = (setup.rightFaction, setup.leftFaction);
            var bus = new MatchEventBus();
            var simulation = new BattleSimulation(setup, bus, new DeterministicRng(234));
            var root = new GameObject("EP03 slash fixture");
            try
            {
                var presenter = root.AddComponent<BattleScenePresenter>();
                presenter.Initialize(simulation, bus, Color.blue, Color.red);
                var add = typeof(BattleSimulation).GetMethod("AddAt", BindingFlags.NonPublic | BindingFlags.Instance);
                var unit = (BattleUnitState)add.Invoke(simulation, new object[] { side, sword, 20f, 0f });
                typeof(BattleUnitState).GetProperty("BladesRemaining").SetValue(unit, blades);
                presenter.SyncFromSimulation(.02f);
                unit.BeginWindup();
                unit.AdvanceWindup(unit.WindupSeconds - .03f);
                presenter.SyncFromSimulation(.02f);
                unit.AdvanceWindup(.04f);
                presenter.SyncFromSimulation(.04f);

                var arc = root.GetComponentsInChildren<Transform>().Single(t => t.name == effect);
                var pivot = arc.TransformPoint(new Vector3(.28458f, .84838f, 0f));
                float model = sword.visualScale * UnitVisualFactory.BattleUnitScaleMultiplier;
                Assert.AreEqual(20f + unit.ForwardDirection * .15f * model, pivot.x, .01f);
                Assert.AreEqual(1.34f * model, pivot.y, .01f);
                Assert.AreEqual(6.39f * model, arc.TransformVector(Vector3.right * 1.30f).magnitude, .01f);
                Assert.AreEqual(3.9528f, unit.Reach, .001f);
            }
            finally
            {
                simulation.Dispose();
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(setup);
            }
        }

        [Test]
        public void PhaseChangeReplacesOnlyActiveLinksAndRestartClearsAllVisuals()
        {
            var setup = Resources.Load<MatchSetupSO>("Episodes/EP03/MatchSetup_EP03");
            if (setup == null || Resources.Load<GameObject>("EP03FX/enemy_dsbish_c1_line_01") == null)
                Assert.Ignore("Requires the local EP03 match and effects.");
            var bus = new MatchEventBus();
            var simulation = new BattleSimulation(setup, bus, new DeterministicRng(234));
            var root = new GameObject("EP03 visual fixture");
            var presenter = root.AddComponent<BattleScenePresenter>();
            try
            {
                presenter.Initialize(simulation, bus, Color.blue, Color.red);
                var right = setup.rightFaction.roster;
                var add = typeof(BattleSimulation).GetMethod("AddAt", BindingFlags.NonPublic | BindingFlags.Instance);
                BattleUnitState Place(int tier, float x) => (BattleUnitState)add.Invoke(simulation,
                    new object[] { FactionSide.Right, right[tier - 1], x, 0f });
                var boss = Place(4, 24);
                var carrier = Place(3, 21);
                var predator = Place(1, 19);
                const BindingFlags hidden = BindingFlags.NonPublic | BindingFlags.Instance;
                var tick = typeof(BattleSimulation).GetMethod("TickMaritus", hidden);
                var kill = typeof(BattleUnitState).GetMethod("RemoveImmediately", hidden);
                void SetBoss(string field, object value) =>
                    typeof(BattleUnitState).GetField(field, hidden).SetValue(boss, value);
                var seen = new System.Collections.Generic.HashSet<string>();
                Transform[] Active() => root.GetComponentsInChildren<Transform>();
                int Count(string name) => Active().Count(t => t.name == name);
                void Sync(float dt)
                {
                    presenter.SyncFromSimulation(dt);
                    foreach (var t in Active())
                        if (t.name.StartsWith("enemy_dsbish_")) seen.Add(t.name);
                }
                Sync(.02f);
                var bossRoot = Active().Single(t => t.name == "enemy_dsbish_c1_buff_01").parent;
                Assert.AreEqual(0, boss.VisualYOffset);
                Assert.AreEqual(0, bossRoot.position.y, .001f);
                Assert.AreEqual(.04f, bossRoot.Find("UnitGroundShadow").position.y, .001f);
                Assert.Greater(bossRoot.Find("HpBar").position.y, 4.1f);
                SetBoss("ActionCountdown", .01f);
                tick.Invoke(simulation, new object[] { boss, .02f });
                Sync(.02f);
                Assert.AreEqual(1, Count("enemy_dsbish_c1_start_01"), "One cast for two recipients");
                Assert.AreEqual(2, Count("enemy_dsbish_c1_skill02_buff_01"));
                Assert.AreEqual(2, Count("enemy_dsfull_buff_01"));
                Assert.AreEqual(2, root.GetComponentsInChildren<ParticleSystemRenderer>()
                    .Count(r => r.enabled && r.sharedMaterial != null && r.sharedMaterial.IsKeywordEnabled("TERRA_MARK")));
                var ribbons = root.GetComponentsInChildren<LineRenderer>();
                Assert.AreEqual(2, ribbons.Length);
                foreach (var ribbon in ribbons)
                {
                    Assert.Greater(ribbon.sortingOrder, 405);
                    Assert.AreEqual(1f, ribbon.sharedMaterial.GetFloat("_SeaLink"));
                    Assert.AreEqual(LineTextureMode.Stretch, ribbon.textureMode);
                    Assert.Less(ribbon.widthMultiplier, .13f);
                    Assert.Greater(ribbon.positionCount, 10);
                    Assert.Greater(ribbon.GetPosition(0).y, 2.4f);
                    var start = ribbon.GetPosition(0);
                    var end = ribbon.GetPosition(ribbon.positionCount - 1);
                    var midpoint = ribbon.GetPosition(ribbon.positionCount / 2);
                    Assert.Greater((midpoint - (start + end) * .5f).magnitude, .005f);
                }
                float DisplayX(BattleUnitState u) => u.X + presenter.UnitDisplayShift(u.UnitId);
                Assert.AreEqual(21f, carrier.X);
                Assert.AreEqual(19f, predator.X);
                CollectionAssert.AreEquivalent(new[] { DisplayX(carrier), DisplayX(predator) },
                    ribbons.Select(l => l.GetPosition(l.positionCount - 1).x));

                SetBoss("EvolutionLosses", ((SalviaSkillSO)setup.rightFaction.factionSkill).lossesToLink - 1);
                kill.Invoke(carrier, null);
                typeof(BattleSimulation).GetMethod("ResolveLinkLoss", hidden).Invoke(simulation, new object[] { carrier });
                for (int i = 0; i < 3; ++i)
                    bus.Publish(new UnitDamagedEvent(boss.UnitId, boss.Side, 30, 0, boss.X, 0, HitEffectKind.LinkLoss));
                Assert.AreEqual(1, Count("enemy_dsbish_blood_01"), "One feedback pulse per caster and frame");
                Sync(.02f);
                Assert.IsTrue(boss.MaritusPhaseTwo);
                Assert.AreEqual(0, Count("enemy_dsfull_buff_01"));
                Assert.AreEqual(0, Count("enemy_dsbish_c1_skill02_buff_01"));
                var link = root.GetComponentsInChildren<LineRenderer>().Single(l => l.widthMultiplier < .1f);
                Assert.AreEqual(19f, predator.X);
                Assert.AreEqual(DisplayX(predator), link.GetPosition(link.positionCount - 1).x, .001f);
                Sync(.4f);
                Sync(.5f);
                Sync(.5f);
                Sync(.55f);
                SetBoss("ActionCountdown", .01f);
                SetBoss("SummonCountdown", .01f);
                tick.Invoke(simulation, new object[] { boss, .02f });
                Sync(.02f);
                Assert.AreEqual(3, Count("enemy_dsbish_c1_line_02"));
                kill.Invoke(boss, null);
                Sync(.02f);
                Assert.AreEqual(0, Count("enemy_dsbish_c1_line_02"));
                Assert.AreEqual(0, Count("enemy_dsbish_c2_screen"));
                var nativeFx = Resources.LoadAll<GameObject>("EP03FX").Where(g => g.name.StartsWith("enemy_dsbish_"));
                CollectionAssert.AreEquivalent(nativeFx.Select(g => g.name), seen);
                presenter.ClearAll();
                Assert.IsEmpty(root.GetComponentsInChildren<LineRenderer>(true));
                Assert.AreEqual(0, presenter.ActiveUnitViewCount);
            }
            finally
            {
                simulation.Dispose();
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void OverlappingBossMetersStayOnTheirOwnersAndLeaveTheTowerFixed()
        {
            var setup = Resources.Load<MatchSetupSO>("Episodes/EP03/MatchSetup_EP03");
            if (setup == null) Assert.Ignore("Requires the local EP03 match.");
            var bus = new MatchEventBus();
            var simulation = new BattleSimulation(setup, bus, new DeterministicRng(235));
            var root = new GameObject("EP03 tower fixture");
            var presenter = root.AddComponent<BattleScenePresenter>();
            try
            {
                presenter.Initialize(simulation, bus, Color.blue, Color.red, 0, -2);
                var tower = root.GetComponentsInChildren<SpriteRenderer>()
                    .Where(s => s.name == "TowerHpFrame").OrderBy(s => s.bounds.center.x).Last();
                var towerCentre = tower.bounds.center;
                var add = typeof(BattleSimulation).GetMethod("AddAt", BindingFlags.NonPublic | BindingFlags.Instance);
                for (int i = 0; i < 2; i++)
                    add.Invoke(simulation, new object[] { FactionSide.Right, setup.rightFaction.roster[3], simulation.LaneLength, 0f });
                presenter.SyncFromSimulation(.02f);
                var frames = root.GetComponentsInChildren<SpriteRenderer>().Where(s => s.name == "HpBar").ToArray();
                Assert.AreEqual(2, frames.Length);
                Assert.AreEqual(frames[0].bounds.center, frames[1].bounds.center);
                Assert.AreEqual(towerCentre, tower.bounds.center);
                var offset = frames[0].transform.localPosition;
                Assert.AreEqual(0f, offset.x, .001f);
                Assert.Greater(offset.y, 4.4f);
                foreach (var f in frames)
                {
                    Assert.AreEqual(-2, f.transform.parent.position.y, .001f);
                    Assert.AreEqual(simulation.LaneLength, f.transform.parent.position.x, .001f);
                }
                typeof(BattleUnitState).GetProperty("X").SetValue(simulation.Units[0], simulation.LaneLength - 5f);
                presenter.SyncFromSimulation(.02f);
                Assert.Greater(Mathf.Abs(frames[0].transform.position.x - frames[1].transform.position.x), .1f);
                foreach (var f in frames) Assert.AreEqual(offset, f.transform.localPosition);
                Assert.AreEqual(towerCentre, tower.bounds.center);
            }
            finally
            {
                simulation.Dispose();
                Object.DestroyImmediate(root);
            }
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void InterruptedPoseUsesTheLastWindupFrameAndOnlyShakesTheModel(int tier)
        {
            var type = System.Type.GetType("ArknightsPlinko.Visual.Spine38.Spine38UnitVisual, ArknightsPlinko.Visual.Spine38");
            var unit = Resources.Load<MatchSetupSO>("Episodes/EP03/MatchSetup_EP03")?.leftFaction.roster[tier - 1];
            if (type == null || unit?.spineAnimationMap?.skeletonDataAsset == null)
                Assert.Ignore("Requires the local EP03 Spine adapter and skeleton.");
            var root = new GameObject("EP03 interrupted pose");
            try
            {
                var view = (IUnitVisual)root.AddComponent(type);
                view.Initialize(unit, FactionSide.Left);
                view.SetWorldPosition(9f, -2f);
                Assert.IsTrue(view.TryGetImpactTimeOffset(out float impact));
                var actor = new BattleUnitState(1, FactionSide.Left, unit, 9f, 0, impact);
                var child = root.transform.Find("Skeleton");
                var anim = type.GetField("_skeletonAnim", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view);
                object Read(object obj, string name) => obj.GetType().GetProperty(name).GetValue(obj);
                var state = Read(anim, "AnimationState");
                object Track() => state.GetType().GetMethod("GetCurrent").Invoke(state, new object[] { 0 });
                void Sync(float remaining)
                {
                    typeof(BattleUnitState).GetProperty("PalsyRemaining").SetValue(actor, remaining);
                    ((ICombatVisual)view).SyncCombat(actor);
                }
                view.PlayAttack(unit.attackInterval);
                Sync(.5f);
                var pose = Track();
                Assert.AreEqual("Attack", Read(Read(pose, "Animation"), "Name"));
                Assert.AreEqual(0f, Read(state, "TimeScale"));
                Assert.AreEqual(impact - 1f / 30f, (float)Read(pose, "TrackTime"), .0001f);
                var x = child.localPosition.x;
                Sync(.46f);
                Assert.AreSame(pose, Track());
                Assert.AreNotEqual(x, child.localPosition.x);
                Assert.AreEqual(0f, child.localPosition.y);
                Assert.AreEqual(new Vector3(9f, -2f, 0f), root.transform.position);
                Sync(0f);
                Assert.AreEqual(Vector3.zero, child.localPosition);
                Assert.AreEqual(1f, Read(state, "TimeScale"));
                view.PlayMove();
                Assert.AreEqual("Move", Read(Read(Track(), "Animation"), "Name"));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void OnlyTheMaritusSpineIsRaisedFromTheLaneIncludingDuringFormChange()
        {
            var type = System.Type.GetType("ArknightsPlinko.Visual.Spine38.Spine38UnitVisual, ArknightsPlinko.Visual.Spine38");
            var setup = Resources.Load<MatchSetupSO>("Episodes/EP03/MatchSetup_EP03");
            if (type == null || setup == null || setup.rightFaction.roster[3].spineAnimationMap?.skeletonDataAsset == null)
                Assert.Ignore("Requires the local EP03 Spine adapter and skeleton.");
            var root = new GameObject("EP03 float fixture");
            try
            {
                foreach (int tier in new[] { 3, 4 })
                {
                    var go = new GameObject("Unit");
                    go.transform.SetParent(root.transform, false);
                    var visual = (IUnitVisual)go.AddComponent(type);
                    visual.Initialize(setup.rightFaction.roster[tier - 1], FactionSide.Right);
                    visual.SetWorldPosition(8f, -2f);
                    var skeleton = go.transform.Find("Skeleton");
                    float altitude = tier == 4 ? BattleScenePresenter.MaritusAltitude : 0;
                    Assert.AreEqual(-2f, go.transform.position.y, .001f);
                    Assert.AreEqual(altitude - 2f, skeleton.position.y, .001f);
                    if (tier == 4)
                    {
                        ((IEpisodeThreeVisual)visual).PlayAction(EpisodeThreeCue.Link);
                        visual.SetWorldPosition(7f, -2f);
                        Assert.AreEqual(-2f, go.transform.position.y, .001f);
                        Assert.AreEqual(altitude - 2f, skeleton.position.y, .001f);
                    }
                }
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
