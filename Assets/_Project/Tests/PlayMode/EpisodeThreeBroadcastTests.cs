#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using ArknightsPlinko.Battle;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;
using ArknightsPlinko.UI;
using ArknightsPlinko.Visual;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ArknightsPlinko.Tests.PlayMode
{
    public sealed class EpisodeThreeBroadcastTests
    {
        private const string Arena = "Assets/_Project/Scenes/ArenaMain.unity";
        private MatchController _game;
        private MatchSetupSO _old;
        private MatchHudController _hud;
        private AudioSource[] _voices;

        [UnitySetUp]
        public IEnumerator LoadEpisode()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            _game = Object.FindObjectOfType<MatchController>();
            _hud = Object.FindObjectOfType<MatchHudController>();
            _old = _game.ActiveSetup;
            _voices = _game.transform.Find("BattleSfx").GetComponents<AudioSource>();
            foreach (var voice in _voices) voice.mute = true;
            Assert.IsTrue(_game.StartMatch(Resources.Load<MatchSetupSO>("Episodes/EP03/MatchSetup_EP03")));
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            TimeScaleController.ResetGlobalTime();
            var scene = SceneManager.GetSceneByPath(Arena);
            if (scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
        }

        [UnityTest]
        public IEnumerator DamageStartsOnTheDisplayedVictimEvenUnderStackedMeters()
        {
            _game.SetTimeScale(0);
            var sim = _game.Simulation;
            var presenter = Object.FindObjectOfType<BattleScenePresenter>();
            var pool = Object.FindObjectOfType<FloatingDamageTextPool>();
            for (int i = 0; i < 3; i++) _game.ManualSpawnUnit(FactionSide.Left, 2);
            sim.Tick(.02f);
            presenter.SyncFromSimulation(.02f);
            var victim = sim.Units.Last(u => u.Side == FactionSide.Left);
            float shift = presenter.UnitDisplayShift(victim.UnitId);
            Assert.AreNotEqual(0f, shift);
            var origin = new UnityEditor.SerializedObject(_game);
            float feetX = origin.FindProperty("battleLaneOriginX").floatValue + victim.X + shift;
            float feetY = origin.FindProperty("battleLaneBaseY").floatValue + victim.VisualYOffset;
            pool.ClearAll();
            for (int i = 0; i < 12; i++)
                _game.EventBus.Publish(new UnitDamagedEvent(victim.UnitId, victim.Side,
                    20 + i, 0, victim.X, victim.VisualYOffset));
            yield return null;
            var labels = pool.GetComponentsInChildren<TextMeshPro>();
            Assert.AreEqual(12, labels.Length);
            Assert.AreEqual(12, labels.Select(l => l.text).Distinct().Count());
            foreach (var label in labels)
            {
                Assert.AreEqual(feetX, label.transform.position.x, .0001f);
                Assert.That(label.transform.position.y - feetY, Is.InRange(1.3f, 1.7f));
                Assert.AreEqual(0f, label.color.a);
            }
        }

        [UnityTest]
        public IEnumerator TowerFeedFollowsHiddenRelicsEvenWhenTheMainViewIsElsewhere()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("A render device is required to inspect the tower feed.");
            _game.SetTimeScale(0);
            var sim = _game.Simulation;
            var tower = sim.RightBase;
            var feed = _hud.transform.Find("RightTowerFeed");
            var camera = GameObject.Find("RightTowerFeedCamera").GetComponent<Camera>();
            Assert.IsFalse(feed.gameObject.activeSelf);
            Assert.IsFalse(camera.enabled);
            Assert.AreSame(camera.targetTexture, feed.Find("TowerLive").GetComponent<RawImage>().texture);
            Assert.IsNull(camera.GetComponent<AudioListener>());
            var relic = _game.ActiveSetup.leftFaction.roster[2].summon;
            void MoveTo(BattleUnitState u, float x) =>
                u.MoveForward(1f, (x - u.X) / u.Definition.moveSpeed, sim.LaneLength);
            sim.EnqueueSpawn(FactionSide.Left, relic);
            sim.EnqueueSpawn(FactionSide.Left, relic);
            sim.Tick(.02f);
            var items = sim.Units.Where(u => u.IsRelic).ToArray();
            Assert.AreEqual(2, items.Length);
            float edge = tower.X - tower.AttackRange;
            foreach (var item in items)
            {
                MoveTo(item, edge - .2f);
                typeof(BattleUnitState).GetProperty("ConcealRemaining").SetValue(item, 3f);
            }
            sim.Tick(.02f);
            yield return null;
            Assert.IsFalse(feed.gameObject.activeSelf);
            Assert.IsTrue(items.All(u => u.Hidden));
            MoveTo(items[0], edge + .02f);
            yield return null;
            Assert.IsTrue(feed.gameObject.activeSelf && camera.enabled);
            var counter = feed.Find("InRange").GetComponent<TMP_Text>();
            Assert.AreEqual("× 1", counter.text);
            MoveTo(items[1], edge + .1f);
            yield return null;
            Assert.AreEqual("× 2", counter.text);
            var health = tower.CurrentHp;
            MoveTo(items[0], tower.X);
            sim.Tick(.02f);
            yield return null;
            Assert.AreEqual(health - 50f, tower.CurrentHp, .01f);
            Assert.AreEqual("× 1", counter.text);
            Assert.IsTrue(feed.GetComponentsInChildren<TMP_Text>().Any(t => t.text == "-50"));
            MoveTo(items[1], tower.X);
            sim.Tick(.02f);
            yield return null;
            Assert.AreEqual("× 0", counter.text);
            Assert.IsTrue(camera.enabled, "Retain the last tower damage until the viewer can read it.");
            _game.SetTimeScale(1);
            yield return new WaitForSeconds(.74f);
            Assert.IsFalse(feed.gameObject.activeSelf || camera.enabled);
            Assert.IsTrue(_game.StartMatch(_old));
            yield return null;
            Assert.IsTrue(camera == null && feed == null);
        }

        [UnityTest]
        public IEnumerator SiegeFeedStaysOppositeTheVisibleTowerForTheWholeWave()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("A render device is required to inspect the tower feed.");
            _game.SetTimeScale(0);
            var sim = _game.Simulation;
            var main = GameObject.Find("BattleCamera").GetComponent<Camera>();
            var controller = Object.FindObjectOfType<FrontlineCameraController>();
            controller.enabled = false;
            var p = main.transform.position;
            p.x = sim.RightBase.X - 5;
            main.transform.position = p;
            var feed = (RectTransform)_hud.transform.Find("RightTowerFeed");
            sim.EnqueueSpawn(FactionSide.Left, _game.ActiveSetup.leftFaction.roster[2].summon);
            sim.Tick(.02f);
            var relic = sim.Units.Single(u => u.IsRelic);
            relic.MoveForward(1f, (sim.RightBase.X - 2 - relic.X) / relic.Definition.moveSpeed, sim.LaneLength);
            yield return null;
            Assert.IsTrue(feed.gameObject.activeSelf);
            Assert.Less(feed.anchorMax.x, .5f);
            Assert.IsTrue(feed.Find("Live").GetComponent<TMP_Text>().text.Contains("右塔"));
            p.x = sim.LaneLength * .5f;
            main.transform.position = p;
            yield return null;
            Assert.Less(feed.anchorMax.x, .5f);
        }

        [UnityTest]
        public IEnumerator RelicMeterShowsQuantityThenDurabilityAndResetsBothOnReplay()
        {
            var body = _hud.transform.Find("LeftHudCard/InnerFill");
            var title = body.Find("LeftSkillText").GetComponent<TMP_Text>();
            var charge = body.Find("SkillCharge").GetComponent<TMP_Text>();
            var meter = body.Find("RelicMeter");
            var fills = meter.GetComponentsInChildren<Image>().Where(t => t.name == "Fill").ToArray();
            var durability = meter.GetComponentsInChildren<Image>().Where(t => t.name == "Durability").ToArray();
            Assert.AreEqual(4, fills.Length);
            Assert.AreEqual(4, durability.Length);
            for (int n = 0; n <= 121; n++)
            {
                if (n > 0) _game.EventBus.Publish(new SkillBallScoredEvent(FactionSide.Left));
                StringAssert.Contains("化物器伥", title.text);
                StringAssert.Contains(n < 60 ? $"数量 {n / 15}/4" : $"耐久 {(n - 60) / 15}/4", title.text);
                Assert.AreEqual(n >= 120 ? "MAX" : (n % 15) + " / 15", charge.text);
                for (int i = 0; i < 4; ++i)
                {
                    Assert.AreEqual(Mathf.Clamp01(n / 15f - i), fills[i].rectTransform.anchorMax.x, .0001f);
                    Assert.AreEqual(Mathf.Clamp01(n / 15f - i - 4), durability[i].rectTransform.anchorMax.x, .0001f);
                }
            }
            _game.RestartMatch();
            Assert.AreEqual("0 / 15", charge.text);
            Assert.IsTrue(fills.Concat(durability).All(img => img.rectTransform.anchorMax.x == 0f));
            Assert.IsTrue(_game.StartMatch(_old));
            Assert.IsFalse(meter.gameObject.activeSelf);
            Assert.IsTrue(body.Find("LeftSkillSegments").gameObject.activeSelf);
            yield return null;
        }

        [UnityTest]
        public IEnumerator RelicModelsUseFourSeparateLiveCellsAndLeaveWithTheFaction()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null ||
                UnitStandeeRegistry.CreateStandee == null || _game.ActiveSetup.leftFaction.roster.Any(u =>
                    u.summon.spineAnimationMap == null || u.summon.spineAnimationMap.skeletonDataAsset == null))
                Assert.Ignore("A render device and the four local relic skeletons are required.");
            yield return null;
            var studio = GameObject.Find("LeftRelicModelsCamera");
            Assert.IsNotNull(studio);
            var camera = studio.GetComponent<Camera>();
            var meter = _hud.transform.Find("LeftHudCard/InnerFill/RelicMeter");
            Assert.AreEqual(4, studio.transform.childCount);
            Assert.IsNull(camera.GetComponent<AudioListener>());
            var target = camera.targetTexture;
            camera.Render();
            var captured = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            var oldTarget = RenderTexture.active;
            try
            {
                RenderTexture.active = target;
                captured.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                for (int i = 0; i < 4; ++i)
                {
                    var relic = _game.ActiveSetup.leftFaction.roster[i].summon;
                    Assert.IsNotNull(studio.transform.Find("SpineStandee_" + relic.unitId));
                    var model = meter.Find($"Relic{i + 1}/Model").GetComponent<RawImage>();
                    Assert.IsTrue(model.enabled);
                    Assert.AreSame(target, model.texture);
                    Assert.AreEqual(.25f * i, model.uvRect.x);
                    Assert.AreEqual(.25f, model.uvRect.width);
                    int size = target.height;
                    Assert.Greater(captured.GetPixels(i * size, 0, size, size).Count(p => p.a > .25f),
                        size, $"Empty relic cell {relic.unitId}");
                }
            }
            finally
            {
                RenderTexture.active = oldTarget;
                Object.Destroy(captured);
            }
            Assert.IsTrue(_game.StartMatch(_old));
            yield return null;
            Assert.IsTrue(studio == null && target == null);
            Assert.IsNull(GameObject.Find("LeftRelicModelsCamera"));
        }

        [UnityTest]
        public IEnumerator DivisionReadoutKeepsTheNextChanceAboveOneHundredPercent()
        {
            _game.SetTimeScale(0);
            var body = _hud.transform.Find("RightHudCard/InnerFill");
            var title = body.Find("RightSkillText").GetComponent<TMP_Text>();
            var charge = body.Find("SkillCharge").GetComponent<TMP_Text>();
            var segments = body.Find("RightSkillSegments");
            Assert.AreEqual(5, segments.GetComponentsInChildren<Image>().Length);
            for (int n = 0; n <= 70; ++n)
            {
                if (n != 0) _game.EventBus.Publish(new SkillBallScoredEvent(FactionSide.Right));
                StringAssert.Contains($"分裂  {50 + n / 5 * 5}%", title.text);
                Assert.AreEqual($"{n % 5} / 5", charge.text);
            }
            _game.SetTimeScale(1);
            yield return null;
            StringAssert.Contains("120%", title.text);
            StringAssert.Contains("+0", title.text);
            _game.RestartMatch();
            Assert.AreEqual("分裂  50%", title.text);
            Assert.AreEqual("0 / 5", charge.text);
            Assert.IsTrue(_game.StartMatch(_old));
            Assert.AreEqual(10, segments.GetComponentsInChildren<Image>().Length);
        }

        [UnityTest]
        public IEnumerator NativeBanksUseRealContactsAndCoalesceSplash()
        {
            if (Resources.Load<AudioClip>("BattleSfx/EP03/e_imp_paperweight") == null)
                Assert.Ignore("Local episode 3 sound assets are not installed.");
            int Count(string name) => _voices.Count(v => v.clip != null && v.clip.name == name);
            var setup = _game.ActiveSetup;
            var heart = new BattleUnitState(3, FactionSide.Left, setup.leftFaction.roster[1], 10, 0, .5f);
            _game.EventBus.Publish(new CombatActionEvent(CombatAction.Launch, heart));
            Assert.AreEqual(0, Count("e_imp_paperweight"));
            for (int i = 0; i < 10; ++i)
                _game.EventBus.Publish(new UnitDamagedEvent(70 + i, FactionSide.Right, 42, 0, 15, 0,
                    HitEffectKind.ArrowPierce, sourceDefinitionId: heart.Definition.unitId));
            Assert.AreEqual(1, Count("e_imp_paperweight"));
            Assert.AreEqual(0, Count("e_imp_arrow_n"));
            for (int i = 1; i <= 5; ++i)
                _game.EventBus.Publish(new BaseDamagedEvent(FactionSide.Right, 2500 - 50 * i, 2500, 50, HitEffectKind.RelicImpact));
            Assert.AreEqual(1, Count("b_ui_alarmenter"));
            var alarm = _voices.Single(v => v.clip != null && v.clip.name == "b_ui_alarmenter");
            var master = new UnityEditor.SerializedObject(_game).FindProperty("sfxVolume").floatValue;
            Assert.AreEqual(master * 2.1f * .150f, alarm.volume, .0001f);
            for (int i = 0; i < 5; ++i) _game.EventBus.Publish(new SkillBallScoredEvent(FactionSide.Right));
            Assert.AreEqual(1, Count("e_atk_cldvsnad"));
            _game.RestartMatch();
            Assert.IsTrue(_voices.All(v => v.clip == null));
            Assert.AreEqual(8, _game.GetComponentsInChildren<AudioSource>().Length);
            yield return null;
        }
    }
}
#endif
