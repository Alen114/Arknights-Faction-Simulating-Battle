#if UNITY_EDITOR
using System.Collections;
using ArknightsPlinko.Battle;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;
using ArknightsPlinko.UI;
using ArknightsPlinko.Plinko;
using ArknightsPlinko.Visual;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ArknightsPlinko.Tests.PlayMode
{
    public class FactionArenaTests
    {
        private const string Arena = "Assets/_Project/Scenes/ArenaMain.unity";

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            var scene = SceneManager.GetSceneByPath(Arena);
            if (scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            TimeScaleController.ResetGlobalTime();
        }

        [UnityTest]
        public IEnumerator EpisodePanelStartsHiddenAndRestoresSavedLineup()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            var game = Object.FindObjectOfType<MatchController>();
            var bar = Object.FindObjectOfType<DebugControlBarUI>();
            var panel = bar.transform.Find("DebugControlBar");
            var first = game.ActiveSetup;
            Assert.AreEqual(1, first.episodeNumber);
            Assert.IsFalse(panel.gameObject.activeSelf);
            bar.TogglePanel();
            yield return null;
            var row = panel.Find("EpisodeRow");
            Assert.IsTrue(row.gameObject.activeInHierarchy);
            var picker = row.Find("EpisodeDropdown").GetComponent<TMPro.TMP_Dropdown>();
            StringAssert.StartsWith("EP01", picker.captionText.text);
            Assert.IsNotNull(DebugControlBarUI.SaveEpisode);
            panel.Find("LeftFactionDD").GetComponent<TMPro.TMP_Dropdown>().value = 1;
            Assert.AreSame(first.rightFaction, game.ActiveSetup.leftFaction);
            Assert.AreNotSame(first.leftFaction, first.rightFaction);
            game.RestartMatch();
            Assert.AreSame(first.rightFaction, game.ActiveSetup.leftFaction);
            row.Find("LoadEpisode").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            Assert.AreSame(first, game.ActiveSetup);
            game.SetTimeScale(0f);
            picker.Show();
            Assert.IsTrue(picker.IsExpanded);
            bar.TogglePanel();
            yield return null;
            Assert.IsFalse(panel.gameObject.activeSelf);
            Assert.IsFalse(picker.IsExpanded);
            bar.TogglePanel();
            Assert.AreSame(row, panel.Find("EpisodeRow"));
            bar.TogglePanel();
        }

        [UnityTest]
        public IEnumerator CombatNumbersStaySeparateAndReuseTheirMaterial()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            var pool = Object.FindObjectOfType<FloatingDamageTextPool>();
            var origin = GameObject.Find("BattleCamera").transform.position;
            origin.z = 0f;
            pool.Spawn(origin, 70, Color.red);
            pool.Spawn(origin, 230, Color.yellow);
            pool.SpawnHeal(origin, 16);
            var labels = pool.GetComponentsInChildren<TMPro.TextMeshPro>();
            Assert.AreEqual(3, labels.Length);
            var left = GameObject.Find("LeftBaseHp").GetComponent<TMPro.TextMeshProUGUI>();
            var right = GameObject.Find("RightBaseHp").GetComponent<TMPro.TextMeshProUGUI>();
            Assert.AreSame(left.font, right.font);
            var scoreFont = Resources.Load<Font>("BattleFonts/Novecentowide-Medium");
            var hitFont = Resources.Load<Font>("BattleFonts/Novecentowide-Bold");
            if (scoreFont != null) Assert.AreSame(scoreFont, left.font.sourceFontFile);
            if (hitFont != null) Assert.AreSame(hitFont, labels[0].font.sourceFontFile);
            Assert.AreNotEqual(left.color, right.color);
            Assert.IsFalse(left.isTextOverflowing || right.isTextOverflowing);
            var ink = labels[0].fontSharedMaterial;
            foreach (char digit in "0123456789+") Assert.IsTrue(labels[0].font.HasCharacter(digit));
            Assert.IsTrue(ink.IsKeywordEnabled("UNDERLAY_ON"));
            Assert.Greater(ink.GetFloat("_UnderlayOffsetX"), 0f);
            Assert.Less(ink.GetFloat("_UnderlayOffsetY"), 0f);
            for (int i = 0; i < labels.Length; ++i)
            {
                Assert.AreSame(ink, labels[i].fontSharedMaterial);
                for (int j = 0; j < i; ++j)
                    Assert.Greater(Mathf.Abs(labels[i].transform.position.x - labels[j].transform.position.x), .5f);
            }
            yield return null;
            Assert.Greater(labels[0].transform.position.y, origin.y);
            Assert.AreEqual(Vector3.one, labels[0].transform.localScale);
            pool.ClearAll();
            pool.Spawn(origin, 70, Color.red);
            Assert.AreEqual(2, pool.PooledCount);
            Assert.AreSame(ink, pool.GetComponentInChildren<TMPro.TextMeshPro>().fontSharedMaterial);
        }

        [UnityTest]
        public IEnumerator DamageUsesAttackerAccentIncludingShieldAndFriendlyDrone()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            var game = Object.FindObjectOfType<MatchController>();
            var pool = Object.FindObjectOfType<FloatingDamageTextPool>();
            Color32 reunion = new Color32(255, 112, 77, 255);
            Color32 knights = new Color32(243, 190, 82, 255);
            game.EventBus.Publish(new UnitDamagedEvent(1, FactionSide.Right, 28, 28, 10, 0));
            Assert.AreEqual(reunion, (Color32)pool.GetComponentInChildren<TMPro.TextMeshPro>().color);
            pool.ClearAll();
            game.EventBus.Publish(new UnitDamagedEvent(2, FactionSide.Left, 230, 0, 11, 0, HitEffectKind.BloodStrike));
            Assert.AreEqual(knights, (Color32)pool.GetComponentInChildren<TMPro.TextMeshPro>().color);
            pool.ClearAll();
            game.EventBus.Publish(new UnitDamagedEvent(3, FactionSide.Right, 1, 0, 12, 0, HitEffectKind.SponsorDrone));
            Assert.AreEqual(knights, (Color32)pool.GetComponentInChildren<TMPro.TextMeshPro>().color);
            game.SelectFactionAndRestart(FactionSide.Left, game.ActiveSetup.rightFaction);
            game.EventBus.Publish(new UnitDamagedEvent(4, FactionSide.Right, 42, 0, 13, 0));
            Assert.AreEqual(knights, (Color32)pool.GetComponentInChildren<TMPro.TextMeshPro>().color);
        }

        [UnityTest]
        public IEnumerator BattleSoundsGroupHitsAndResetWithMatch()
        {
            if (Resources.Load<AudioClip>("BattleSfx/e_skill_skulsrshot") == null)
                Assert.Ignore("Native battle audio is local only.");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            var game = Object.FindObjectOfType<MatchController>();
            var sources = game.transform.Find("BattleSfx").GetComponents<AudioSource>();
            Assert.AreEqual(8, sources.Length);
            game.SetTimeScale(4f);
            for (int i = 0; i < 20; i++)
                game.EventBus.Publish(new UnitDamagedEvent(i, FactionSide.Left, 230, 0, 10, 0, HitEffectKind.BloodStrike));
            Assert.AreEqual(1, System.Array.FindAll(sources, v => v.clip != null && v.clip.name == "e_imp_bldkgtpol_n").Length);
            game.SetTimeScale(0);
            Assert.IsTrue(System.Array.Exists(sources, v => v.clip != null && v.clip.name == "b_ui_applypause"));
            game.RestartMatch();
            Assert.AreEqual(8, game.GetComponentsInChildren<AudioSource>().Length);
            Assert.IsFalse(System.Array.Exists(sources, v => v.isPlaying));
            game.ManualSpawnUnit(FactionSide.Right, 3);
            game.Simulation.Tick(.02f);
            var knight = game.Simulation.Units[0];
            knight.ApplyDamage(9999);
            game.Simulation.Tick(.02f);
            Assert.AreEqual(1, System.Array.FindAll(sources, v => v.clip != null && v.clip.name == "e_skill_bldkgtsummon").Length);
            for (int i = 0; i < 250; ++i) game.Simulation.Tick(.02f);
            Assert.IsTrue(System.Array.Exists(sources, v => v.clip != null && v.clip.name == "e_skill_bldkgtrebirth"));
        }

        [UnityTest]
        public IEnumerator TierOneOnlySoundsOnContactAndBoltsUseTheirImpact()
        {
            if (Resources.Load<AudioClip>("BattleSfx/p_imp_swordtie") == null)
                Assert.Ignore("Native battle audio is local only.");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            var game = Object.FindObjectOfType<MatchController>();
            var voices = game.transform.Find("BattleSfx").GetComponents<AudioSource>();
            var sim = game.Simulation;
            foreach (FactionSide side in new[] { FactionSide.Left, FactionSide.Right })
            {
                var faction = side == FactionSide.Left ? game.ActiveSetup.leftFaction : game.ActiveSetup.rightFaction;
                sim.EnqueueSpawn(side, faction.roster[0], .1f);
            }
            sim.Tick(.02f);
            foreach (var unit in sim.Units)
                unit.MoveForward(1, (sim.LaneLength / 2 - .65f) / unit.Definition.moveSpeed, sim.LaneLength);
            sim.Tick(.02f);
            Assert.AreEqual(UnitActionPhase.Windup, sim.Units[0].Phase);
            Assert.AreEqual(UnitActionPhase.Windup, sim.Units[1].Phase);
            Assert.IsFalse(System.Array.Exists(voices, v => v.clip != null));
            for (int i = 0; i < 6; ++i) sim.Tick(.02f);
            foreach (var name in new[] { "p_imp_swordtie", "p_imp_darkatana_n" })
                Assert.IsTrue(System.Array.Exists(voices, v => v.clip != null && v.clip.name == name), name);
            game.EventBus.Publish(new ProjectileDetonatedEvent(FactionSide.Left, ProjectileVisualKind.CrossbowBolt,
                false, 18, 0, 0, 0, false));
            Assert.IsFalse(System.Array.Exists(voices, v => v.clip != null && v.clip.name == "e_imp_arrow_n"));
            game.EventBus.Publish(new UnitDamagedEvent(2, FactionSide.Right, 28, 0, 18, 0,
                HitEffectKind.ArrowPierce, sourceDefinitionId: "enemy_1003_ncbow"));
            Assert.IsTrue(System.Array.Exists(voices, v => v.clip != null && v.clip.name == "e_imp_arrow_n"));
        }

        [UnityTest]
        public IEnumerator TowerDefeatPlaysOutLosingUnitsAfterSimulationStops()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            var game = Object.FindObjectOfType<MatchController>();
            var presenter = Object.FindObjectOfType<BattleScenePresenter>();
            var sim = game.Simulation;
            game.enabled = false;
            sim.EnqueueSpawn(FactionSide.Right, game.ActiveSetup.rightFaction.roster[0], .05f);
            for (int i = 0; i < 4; ++i) game.ManualSpawnUnit(FactionSide.Left, i);
            sim.Tick(.02f);
            foreach (var u in sim.Units)
                u.MoveForward(1, (u.Side == FactionSide.Right ? sim.LaneLength : 12f) / u.Definition.moveSpeed, sim.LaneLength);
            sim.LeftBase.ApplyDamage(sim.LeftBase.MaxHp - 1);
            presenter.SyncFromSimulation(.02f);
            for (int i = 0; i < 10 && !sim.IsEnded; ++i) sim.Tick(.02f);
            Assert.AreEqual(FactionSide.Right, sim.Winner);
            presenter.SyncFromSimulation(.02f);
            foreach (var unit in sim.Units)
            {
                var view = presenter.transform.Find("SpineUnit_" + unit.Definition.unitId);
                Assert.IsTrue(view.gameObject.activeSelf, "Death animation must start before hiding");
                Assert.AreEqual(unit.Side == FactionSide.Right, unit.IsAlive);
            }
            for (int i = 0; i < 110; ++i) presenter.SyncFromSimulation(.02f);
            foreach (var unit in sim.Units)
            {
                var view = presenter.transform.Find("SpineUnit_" + unit.Definition.unitId);
                Assert.AreEqual(unit.IsAlive, view.gameObject.activeSelf, unit.Definition.unitId);
            }
        }

        [UnityTest]
        public IEnumerator CenterPanelsFitBetweenBoardsWhenGameViewResizes()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            var sync = Object.FindObjectOfType<PlinkoHudAnchorSync>();
            var hud = (RectTransform)sync.transform;
            var framing = Object.FindObjectOfType<ResponsivePlinkoCamera>();
            var camera = framing.GetComponent<Camera>();
            var rightCamera = framing.RightCamera;
            var battle = GameObject.Find("BattleCamera").GetComponent<Camera>();
            Assert.AreEqual(.38f * .875f, camera.rect.height, .00001f);
            Assert.AreEqual(camera.rect.height, rightCamera.rect.height);
            Assert.AreEqual(camera.rect.yMin, rightCamera.rect.yMin);
            Assert.AreEqual(camera.rect.yMin, battle.rect.yMax, .00001f);
            Assert.AreEqual(0f, battle.rect.yMin);
            var left = GameObject.Find("LeftPlinkoRig").transform;
            var right = GameObject.Find("RightPlinkoRig").transform;
            var portraits = (RectTransform)hud.Find("CenterVsPanel");
            var map = (RectTransform)hud.Find("TacticalMapOuter");
            Vector3 leftOrigin = left.position, rightOrigin = right.position;
            // Simulate Game view resizes in one scene without resizing the editor window.
            hud.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            foreach (var size in new[] { new Vector2(1470, 719), new Vector2(1920, 1080),
                                         new Vector2(2560, 1080), new Vector2(1024, 768), new Vector2(1470, 719) })
            {
                hud.sizeDelta = size;
                camera.aspect = size.x * camera.rect.width / (size.y * camera.rect.height);
                framing.ApplyFraming();
                sync.SyncAll();
                float half = ArknightsPlinko.Plinko.PlinkoBoardGenerator.BoardWidth * .5f;
                Assert.AreEqual(leftOrigin, left.position);
                Assert.AreEqual(rightOrigin, right.position);
                float x0 = ProjectX(camera, left, half, size.x);
                float x1 = ProjectX(rightCamera, right, -half, size.x);
                float gutter = ProjectX(camera, left, -half, size.x);
                Assert.That(gutter, Is.InRange(0f, .013f * size.x), "Outer gutter at " + size);
                Assert.AreEqual(gutter, size.x - ProjectX(rightCamera, right, half, size.x), .5f);
                float originalSize = Mathf.Max(2.52f, 23.4f * .38f * size.y / (2f * size.x));
                float originalPixelsPerUnit = .38f * size.y / (2f * originalSize);
                float expectedWidth = originalPixelsPerUnit * PlinkoBoardGenerator.BoardWidth;
                Assert.AreEqual(expectedWidth, x0 - gutter, .5f, "Board width changed at " + size);
                AssertChamberHeights(camera, left, originalPixelsPerUnit, size.y);
                AssertChamberHeights(rightCamera, right, originalPixelsPerUnit, size.y);
                foreach (string side in new[] { "Left", "Right" })
                {
                    var card = PanelBounds(hud, (RectTransform)hud.Find(side + "HudCard"));
                    Assert.AreEqual(battle.rect.yMax * size.y, card.yMax, .5f);
                }
                var rightCount = PanelBounds(hud, (RectTransform)hud.Find("RightSlot_1"));
                Assert.AreEqual(x1 + expectedWidth / 8f, rightCount.center.x, .5f);
                var leftCount = PanelBounds(hud, (RectTransform)hud.Find("LeftSlot_1"));
                Assert.AreEqual(x0 - expectedWidth / 8f, leftCount.center.x, .5f);
                var top = PanelBounds(hud, portraits);
                var bottom = PanelBounds(hud, map);
                Assert.Greater(top.xMin, x0, "Left board covered at " + size);
                Assert.Less(top.xMax, x1, "Right board covered at " + size);
                Assert.AreEqual((x0 + x1) * .5f, top.center.x, .5f);
                Assert.AreEqual(top.xMin, bottom.xMin, .5f);
                Assert.AreEqual(top.xMax, bottom.xMax, .5f);
                Assert.Greater(top.yMin, bottom.yMax);
                Assert.LessOrEqual(top.yMax, size.y);
                Assert.Greater(bottom.yMin, size.y * camera.rect.yMin);
                Assert.AreEqual(242f / 123f, top.height / bottom.height, .01f);
                var studio = GameObject.Find("BossShowcaseCamera");
                if (studio != null)
                    Assert.AreEqual(top.width / top.height, studio.GetComponent<Camera>().aspect, .01f);
                var overview = GameObject.Find("TacticalMapCamera").GetComponent<Camera>();
                if (overview.targetTexture != null)
                {
                    var game = Object.FindObjectOfType<MatchController>();
                    var main = GameObject.Find("BattleCamera").GetComponent<Camera>();
                    Object.FindObjectOfType<TacticalMapUI>().Refresh(game.Simulation, main, 0f);
                    Assert.AreEqual(bottom.width / bottom.height, overview.aspect, .01f);
                    Assert.GreaterOrEqual(overview.orthographicSize * overview.aspect, game.Simulation.LaneLength / 2f + 1.3f);
                }
                if (size.x == 1470) Assert.Greater(top.width, 585f);
                if (size.x == 2560) Assert.Greater(top.width, 1200f);
                if (size.x == 1920) Assert.AreEqual(614, top.width, 2f);
            }
        }

        private static void AssertChamberHeights(Camera view, Transform rig, float originalPixelsPerUnit, float screenHeight)
        {
            foreach (string side in new[] { "Upper", "Lower" })
            {
                var board = rig.Find("BoardGeometry");
                var top = board.Find(side + "Chamber_Top");
                var bottom = board.Find(side + "Chamber_Bottom");
                float high = view.WorldToViewportPoint(top.position).y;
                float low = view.WorldToViewportPoint(bottom.position).y;
                float height = (high - low) * view.rect.height * screenHeight;
                Assert.AreEqual(2.38f * originalPixelsPerUnit * .875f, height, .5f);
                var track = board.Find(side + "ConveyorTrack").GetComponent<PlinkoConveyorPegTrack>();
                var level = track.transform.TransformPoint(track.EvaluateLocalPosition(.7f));
                Assert.AreEqual((high + low) * .5f, view.WorldToViewportPoint(level).y, .0001f);
                var peg = track.GetComponentInChildren<SpriteRenderer>();
                Assert.AreEqual("ArknightsPlinko/PlinkoSprite", peg.sharedMaterial.shader.name);
                Assert.AreEqual(.875f, peg.sharedMaterial.GetFloat("_WidthScale"));
            }
        }

        private static float ProjectX(Camera camera, Transform rig, float localX, float width)
        {
            float x = camera.WorldToViewportPoint(rig.TransformPoint(Vector3.right * localX)).x;
            return (camera.rect.x + x * camera.rect.width) * width;
        }

        private static Rect PanelBounds(RectTransform hud, RectTransform panel)
        {
            var corners = new Vector3[4];
            panel.GetWorldCorners(corners);
            Vector2 min = (Vector2)hud.InverseTransformPoint(corners[0]) - hud.rect.min;
            Vector2 max = (Vector2)hud.InverseTransformPoint(corners[2]) - hud.rect.min;
            return new Rect(min, max - min);
        }

        [UnityTest]
        public IEnumerator SpectatorHudFollowsSkillsAndResetsWithoutDuplicatingPortraits()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            var controller = Object.FindObjectOfType<MatchController>();
            var hud = Object.FindObjectOfType<MatchHudController>().transform;
            Assert.IsFalse(hud.Find("DebugControlBar").gameObject.activeSelf);
            Assert.IsTrue(hud.Find("LeftSlot_1").gameObject.activeSelf);
            Assert.IsFalse(hud.Find("LeftSlot_4").gameObject.activeSelf);
            var leftProgress = (RectTransform)hud.Find("LeftSlot_1/SlotProgress");
            var rightProgress = (RectTransform)hud.Find("RightSlot_1/SlotProgress");
            controller.EventBus.Publish(new ReinforcementChargeChangedEvent(FactionSide.Left, 6, 12));
            controller.EventBus.Publish(new UnitChargeChangedEvent(FactionSide.Left, 0, 0, 1, false, 1f));
            Assert.AreEqual(72f, leftProgress.rect.width, .001f);
            Assert.AreEqual(0f, rightProgress.rect.width, .001f);
            var left = hud.Find("LeftHudCard/InnerFill/ActiveSkill");
            var right = hud.Find("RightHudCard/InnerFill/ActiveSkill");
            Assert.IsFalse(left.gameObject.activeSelf);
            Assert.IsFalse(right.gameObject.activeSelf);
            for (int i = 0; i < 10; i++)
            {
                controller.EventBus.Publish(new SkillBallScoredEvent(FactionSide.Left));
                controller.EventBus.Publish(new SkillBallScoredEvent(FactionSide.Right));
            }
            Assert.IsTrue(left.gameObject.activeSelf);
            Assert.IsFalse(right.gameObject.activeSelf, "Spawning the drone alone does not grant attack speed.");
            controller.EventBus.Publish(new FactionSkillStateChangedEvent(FactionSide.Right, 1, 10, 0, true, 3.2f));
            Assert.IsTrue(right.gameObject.activeSelf);
            var bar = (RectTransform)right.Find("Status/Duration");
            Assert.AreEqual(.64f * .966f, bar.anchorMax.x - bar.anchorMin.x, .001f);
            controller.RestartMatch();
            yield return null;
            Assert.IsFalse(left.gameObject.activeSelf);
            Assert.IsFalse(right.gameObject.activeSelf);
            Assert.IsFalse(hud.Find("RightSlot_4").gameObject.activeSelf);
            Assert.AreEqual(0f, leftProgress.rect.width, .001f);
            var center = hud.Find("CenterVsPanel/InnerFill");
            int portraits = 0;
            foreach (Transform child in center)
                if (child.name == "LiveBossPortraits") portraits++;
            Assert.AreEqual(1, portraits);
        }

        [UnityTest]
        public IEnumerator InvincibilityFollowsSecondFormForFourSeconds()
            => CheckInvincibilityEffect(false);

        [UnityTest]
        public IEnumerator InvincibilityEffectStopsOnEmergencyPurge()
            => CheckInvincibilityEffect(true);

        private IEnumerator CheckInvincibilityEffect(bool triggerPurge)
        {
            if (Resources.Load<GameObject>("BossFX/common_invincible_01") == null)
                Assert.Ignore("Native invincibility effect is local only.");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            var game = Object.FindObjectOfType<MatchController>();
            game.enabled = false;
            var presenter = Object.FindObjectOfType<BattleScenePresenter>();
            game.ManualSpawnUnit(FactionSide.Right, 3);
            var sim = game.Simulation;
            sim.Tick(.02f);
            presenter.SyncFromSimulation(.02f);
            var knight = sim.Units[0];
            var root = presenter.transform.Find("SpineUnit_enemy_1524_bldkgt");
            if (triggerPurge)
            {
                knight.MoveForward(1, (knight.X - 4.5f) / knight.Definition.moveSpeed, sim.LaneLength);
                sim.LeftBase.ApplyDamage(sim.LeftBase.MaxHp - 600f);
            }
            knight.ApplyDamage(knight.MaxHp);
            for (int i = 0; i < 249; i++) sim.Tick(.02f);
            presenter.SyncFromSimulation(.02f);
            Assert.IsNull(root.Find("common_invincible_01"));
            sim.Tick(.02f);
            presenter.SyncFromSimulation(.02f);
            var fx = root.Find("common_invincible_01");
            Assert.IsNotNull(fx);
            Assert.AreEqual(3, fx.GetComponentsInChildren<ParticleSystem>().Length);
            var tracks = fx.GetComponent<BossFxMotion>().tracks;
            Assert.AreEqual(2, tracks.Length);
            foreach (var track in tracks)
            {
                Assert.IsTrue(track.loop);
                Assert.AreEqual("_MainTex_ST", track.property);
                Assert.AreEqual(TextureWrapMode.Repeat, track.target.sharedMaterial.mainTexture.wrapMode);
            }
            float start = fx.position.x;
            for (int i = 0; i < 199; i++)
            {
                sim.Tick(.02f);
                if (triggerPurge && !knight.IsAlive) break;
            }
            presenter.SyncFromSimulation(.02f);
            yield return null;
            if (triggerPurge)
            {
                Assert.IsTrue(sim.LeftBase.HasTriggeredEmergencyPurge);
                Assert.IsFalse(knight.IsAlive);
            }
            else
            {
                Assert.IsTrue(fx != null && fx.position.x < start);
                sim.Tick(.02f);
                presenter.SyncFromSimulation(.02f);
                yield return null;
            }
            Assert.IsTrue(fx == null);
            game.CleanupMatch();
        }

        [UnityTest]
        public IEnumerator StealthAndBloodBindUseLocalTextures()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            var controller = Object.FindObjectOfType<MatchController>();
            var presenter = Object.FindObjectOfType<BattleScenePresenter>();
            controller.enabled = false;
            var sim = controller.Simulation;
            controller.ManualSpawnUnit(FactionSide.Left, 3);
            controller.ManualSpawnUnit(FactionSide.Right, 3);
            for (int i = 0; i < 10; ++i)
                controller.EventBus.Publish(new SkillBallScoredEvent(FactionSide.Left));
            sim.Tick(0.02f);
            presenter.SyncFromSimulation(0.02f);
            var skullRoot = presenter.transform.Find("SpineUnit_enemy_1500_skulsr");
            bool nativeVeil = Resources.Load<GameObject>("BossFX/common_invisible") != null;
            var veil = skullRoot.Find(nativeVeil ? "common_invisible" : "Stealth");
            Assert.IsNotNull(veil);
            if (nativeVeil) Assert.IsNotEmpty(veil.GetComponentsInChildren<ParticleSystem>());
            else Assert.AreEqual("Stealth", veil.GetComponent<SpriteRenderer>().sprite.texture.name);
            sim.Units[0].MoveForward(1f, 11f, sim.LaneLength);
            sim.Units[1].MoveForward(1f, 14f, sim.LaneLength);
            bool trailSeen = false;
            for (int i = 0; i < 600 && sim.Units[0].Bleed <= 0; ++i)
            {
                sim.Tick(0.02f);
                presenter.SyncFromSimulation(0.02f);
                trailSeen |= presenter.transform.Find("SpineUnit_enemy_1524_bldkgt/enemy_bldkgt_skill_01_trail_01") != null;
            }
            yield return null;
            if (nativeVeil) Assert.IsTrue(veil == null);
            else Assert.IsFalse(veil.GetComponent<SpriteRenderer>().enabled);
            if (Resources.Load<GameObject>("BossFX/enemy_bldkgt_skill_01_loop_01") != null)
            {
                Assert.IsTrue(trailSeen);
                var bind = skullRoot.Find("enemy_bldkgt_skill_01_loop_01");
                Assert.IsNotNull(bind);
                Assert.IsNotEmpty(bind.GetComponentsInChildren<ParticleSystem>());
                Assert.IsNull(skullRoot.Find("BloodBind"));
            }
            else
                Assert.AreEqual("enemy_bldkgt_13_02", skullRoot.Find("BloodBind").GetComponent<SpriteRenderer>().sprite.texture.name);
            if (Resources.Load<GameObject>("BossFX/buff_stun") != null)
            {
                var stun = skullRoot.Find("buff_stun");
                Assert.IsNotNull(stun);
                Assert.AreEqual(3, stun.GetComponentsInChildren<ParticleSystem>().Length);
                Assert.Greater(stun.position.y, skullRoot.position.y + 3f);
                var rotation = stun.GetComponent<BossFxMotion>().tracks[0];
                Assert.AreEqual("localEulerAngles", rotation.property);
                Assert.IsTrue(rotation.loop);
                for (int i = 0; i < 249; ++i) sim.Tick(.02f);
                presenter.SyncFromSimulation(.02f);
                yield return null;
                Assert.IsTrue(stun != null, "Stun VFX must remain through the fifth second.");
                sim.Tick(.02f);
                presenter.SyncFromSimulation(.02f);
                yield return null;
                Assert.IsTrue(stun == null, "Stun VFX must disappear after five seconds.");
            }
            controller.CleanupMatch();
        }

        [UnityTest]
        public IEnumerator OrdinaryUnitsPlayTheirOwnAttacks()
        {
            if (Resources.Load<GameObject>("BossFX/common_enemy_hit_01") == null)
                Assert.Ignore("Local combat effects are optional.");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            var controller = Object.FindObjectOfType<MatchController>();
            var presenter = Object.FindObjectOfType<BattleScenePresenter>();
            controller.enabled = false;
            var sim = controller.Simulation;
            for (int slot = 0; slot < 3; ++slot)
            {
                controller.ManualSpawnUnit(FactionSide.Left, slot);
                controller.ManualSpawnUnit(FactionSide.Right, slot);
            }
            sim.Tick(0.02f);
            foreach (var unit in sim.Units)
            {
                float distance = unit.Definition.tier == 2 ? 16.2f : 17.7f;
                unit.MoveForward(1, distance / unit.Definition.moveSpeed, sim.LaneLength);
            }
            var pending = new System.Collections.Generic.HashSet<string>
            {
                "common_gongjian_trail_01", "common_hit_01", "common_enemy_hit_01", "enemy_sdkght_attack_01_hit",
                "enemy_aruarw_attack_start_01", "enemy_aruarw_attack_trail_01", "enemy_aruarw_attack_hit_01"
            };
            for (int i = 0; i < 250 && pending.Count > 0; ++i)
            {
                sim.Tick(0.02f);
                presenter.SyncFromSimulation(0.02f);
                foreach (Transform child in presenter.transform)
                {
                    pending.Remove(child.name);
                    if (!child.name.StartsWith("Proj_")) continue;
                    foreach (Transform trail in child) pending.Remove(trail.name);
                }
                if (i % 20 == 0) yield return null;
            }
            Assert.IsEmpty(pending, string.Join(", ", pending));
            controller.CleanupMatch();
        }

        [UnityTest]
        public IEnumerator ArenaLoadsBothBossesAndPresentsRevivalAndSponsor()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            var controller = Object.FindObjectOfType<MatchController>();
            var presenter = Object.FindObjectOfType<BattleScenePresenter>();
            Assert.AreEqual(MatchPhase.Running, controller.Phase);
            controller.enabled = false; // Advance both the battle and its presenter in fixed increments.
            var sim = controller.Simulation;
            controller.ManualSpawnUnit(FactionSide.Left, 3);
            controller.ManualSpawnUnit(FactionSide.Right, 3);
            sim.Tick(0.02f);
            var skull = sim.Units[0];
            var knight = sim.Units[1];
            Assert.IsTrue(skull.IsSkull && knight.IsKnight);
            Assert.AreEqual(0.466667f, skull.WindupSeconds, 0.001f);
            Assert.AreEqual(1.266667f, knight.WindupSeconds, 0.001f);
            skull.MoveForward(1, 10, sim.LaneLength);
            knight.MoveForward(1, 11.5f, sim.LaneLength);
            controller.ManualSpawnUnit(FactionSide.Right, 0);
            sim.Tick(0.02f);
            sim.Units[2].MoveForward(1, 9.5f, sim.LaneLength);
            for (int i = 0; i < 10; ++i)
                controller.EventBus.Publish(new SkillBallScoredEvent(FactionSide.Right));

            bool sponsored = false, marked = false, detonated = false;
            bool native = Resources.Load<GameObject>("BossFX/skulsr_attack_02_hit") != null;
            var explosionFrames = new System.Collections.Generic.HashSet<string>();
            for (int i = 0; i < 500; ++i)
            {
                if (i == 180) knight.ApplyDamage(9999);
                sim.Tick(0.02f);
                presenter.SyncFromSimulation(0.02f);
                if (!sponsored && sim.RightSkill.IsActive && Resources.Load<GameObject>("BossFX/enemy_byokai_die_buff") != null)
                {
                    Assert.IsNotNull(presenter.transform.Find("enemy_byokai_die_start"));
                    Assert.IsNotNull(presenter.transform.Find("SpineUnit_enemy_1099_nbkght/enemy_byokai_die_buff"));
                    var buff = presenter.transform.Find("SpineUnit_enemy_1524_bldkgt/enemy_byokai_die_buff");
                    Assert.AreEqual(knight.CanFight, buff != null, "A knight in revival cannot attack.");
                    Assert.AreEqual(2f, sim.RightSkill.AttackSpeed);
                }
                sponsored |= sim.RightSkill.IsActive;
                marked |= knight.Mark > 0;
                if (i >= 40 && i < 85)
                {
                    var hit = presenter.transform.Find("skulsr_attack_02_hit");
                    if (hit != null)
                        foreach (var ps in hit.GetComponentsInChildren<ParticleSystem>())
                            if (ps.emission.burstCount > 0 && ps.textureSheetAnimation.numTilesX == 4 &&
                                ps.textureSheetAnimation.numTilesY == 4) detonated = true;
                    foreach (var renderer in presenter.GetComponentsInChildren<SpriteRenderer>())
                        if (renderer.sprite != null && renderer.sprite.texture.name == "SkullExplosion")
                            explosionFrames.Add(renderer.sprite.name);
                }
                if (i == 120)
                {
                    Assert.IsNotNull(presenter.transform.Find("SpineUnit_enemy_1106_byokai"));
                    var mark = presenter.transform.Find("SpineUnit_enemy_1524_bldkgt/Fracture");
                    Assert.IsNotNull(mark);
                    Assert.AreEqual("Fracture", mark.GetComponent<SpriteRenderer>().sprite.texture.name);
                }
                if (i == 182)
                {
                    Assert.IsNotNull(presenter.transform.Find("SpineUnit_enemy_1186_bldbld"));
                    if (native)
                    {
                        Assert.IsNotNull(presenter.transform.Find("SpineUnit_enemy_1186_bldbld/enemy_bldbld_move_01"));
                        Assert.IsNotNull(presenter.transform.Find("SpineUnit_enemy_1524_bldkgt/enemy_bldkgt_reborn_loop_01"));
                    }
                }
                if (i == 435 && native)
                    Assert.IsNotNull(presenter.transform.Find("enemy_bldkgt_reborn_end_02_explosion_01"));
                if (i % 30 == 0) yield return null;
                if (i == 330)
                {
                    // Switching attachment groups must not interpolate B from A's offscreen parking position.
                    yield return null; // Allow Spine LateUpdate to upload the new mesh.
                    var root = presenter.transform.Find("SpineUnit_" + knight.Definition.unitId);
                    Assert.IsNotNull(root);
                    var mesh = root.GetComponentInChildren<MeshRenderer>();
                    Assert.Less(Mathf.Abs(mesh.bounds.center.x - root.position.x), 1.5f);
                }
            }
            if (native)
            {
                Assert.IsTrue(detonated, "Grenade should emit the supplied 4x4 explosion.");
                Assert.IsEmpty(explosionFrames);
            }
            else Assert.GreaterOrEqual(explosionFrames.Count, 12, "Grenade should advance through its native sprite sheet.");
            Assert.IsTrue(sponsored);
            Assert.IsTrue(marked);
            Assert.IsTrue(knight.SecondForm);
            Assert.IsTrue(presenter.ActiveUnitViewCount >= 2);
            controller.RestartMatch();
            Assert.AreEqual(0, controller.Simulation.Units.Count);
            Assert.AreEqual(0, presenter.ActiveUnitViewCount);
        }
    }
}
#endif
