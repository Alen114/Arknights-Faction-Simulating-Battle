#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using ArknightsPlinko.Battle;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;
using ArknightsPlinko.UI;
using ArknightsPlinko.Visual;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ArknightsPlinko.Tests.PlayMode
{
    public class TerraArenaTests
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
        public IEnumerator StackedBossesStayOnTheirSimulatedPositionsAndCameraResets()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            var game = Object.FindObjectOfType<MatchController>();
            var first = game.ActiveSetup;
            var cam = GameObject.Find("BattleCamera").GetComponent<Camera>();
            float size = cam.orthographicSize, y = cam.transform.position.y;
            var second = Resources.Load<MatchSetupSO>("Episodes/EP02/MatchSetup_EP02");
            Assert.IsTrue(game.StartMatch(second));
            Assert.Less(cam.orthographicSize, size);
            var sim = game.Simulation;
            for (int i = 0; i < 2; i++)
            {
                game.ManualSpawnUnit(FactionSide.Left, 3);
                game.ManualSpawnUnit(FactionSide.Right, 3);
            }
            sim.Tick(.02f);
            Assert.AreEqual(4, sim.Units.Count);
            foreach (var u in sim.Units) u.MoveForward(1, 14 / u.Definition.moveSpeed, sim.LaneLength);
            yield return null;
            yield return null;
            foreach (var side in new[] { FactionSide.Left, FactionSide.Right })
            {
                var pair = sim.Units.Where(u => u.Side == side).ToArray();
                Assert.AreEqual(pair[0].X, pair[1].X, .001f);
                var name = "SpineUnit_" + pair[0].Definition.unitId;
                var roots = Object.FindObjectsOfType<Transform>().Where(t => t.name == name).ToArray();
                Assert.AreEqual(2, roots.Length);
                Assert.AreEqual(roots[0].position.y, roots[1].position.y, .001f);
                Assert.AreEqual(roots[0].position.x, roots[1].position.x, .001f);
            }
            Assert.IsTrue(game.StartMatch(first));
            yield return null;
            Assert.AreEqual(size, cam.orthographicSize, .001f);
            Assert.AreEqual(y, cam.transform.position.y, .001f);
        }

        [UnityTest]
        public IEnumerator MenaceTracksTheRealRadiusAndReleasesItsNativeRingsOnDeath()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            var game = Object.FindObjectOfType<MatchController>();
            Assert.IsTrue(game.StartMatch(Resources.Load<MatchSetupSO>("Episodes/EP02/MatchSetup_EP02")));
            game.enabled = false;
            var view = Object.FindObjectOfType<BattleScenePresenter>();
            var sim = game.Simulation;
            game.ManualSpawnUnit(FactionSide.Right, 3);
            sim.Tick(.02f);
            var wolf = sim.Units.Single();
            const string name = "enemy_wlfmster_b_buff_02";
            wolf.ApplyDamage(wolf.MaxHp - 1831);
            sim.Tick(.02f);
            view.SyncFromSimulation(.02f);
            Assert.IsNull(GameObject.Find(name));

            wolf.ApplyDamage(1);
            sim.Tick(.02f);
            view.SyncFromSimulation(.02f);
            var aura = GameObject.Find(name);
            Assert.IsNotNull(aura);
            var meshes = aura.GetComponentsInChildren<MeshRenderer>();
            var outer = meshes.Single(m => m.name == "huan");
            Assert.AreEqual(wolf.MenaceRadius * 2, outer.bounds.size.x, .04f);
            Assert.Greater(outer.bounds.size.y, 1.25f);
            var inner = meshes.Single(m => m.name == "MenaceRipple");
            Assert.AreSame(outer.sharedMaterial, inner.sharedMaterial);
            Assert.AreSame(outer.GetComponent<MeshFilter>().sharedMesh, inner.GetComponent<MeshFilter>().sharedMesh);
            Assert.IsTrue(outer.HasPropertyBlock() && inner.HasPropertyBlock());
            Assert.Less(inner.bounds.size.x, outer.bounds.size.x * .5f);
            for (int i = 0; i < 25; ++i) view.SyncFromSimulation(.02f);
            Assert.That(inner.bounds.size.x / outer.bounds.size.x, Is.InRange(.85f, .98f));
            Assert.AreEqual(7.6f, outer.bounds.size.x, .04f);

            wolf.ApplyDamage(wolf.MaxHp);
            view.SyncFromSimulation(.02f);
            yield return null;
            Assert.IsTrue(aura == null && inner == null);
        }

        [UnityTest]
        public IEnumerator CrowdedUnitsUseSimulatedXOnBothSides()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            var game = Object.FindObjectOfType<MatchController>();
            Assert.IsTrue(game.StartMatch(Resources.Load<MatchSetupSO>("Episodes/EP02/MatchSetup_EP02")));
            var view = Object.FindObjectOfType<BattleScenePresenter>();
            var sim = game.Simulation;
            for (int i = 0; i < 8; i++)
            {
                game.ManualSpawnUnit(FactionSide.Left, 1);
                game.ManualSpawnUnit(FactionSide.Right, 1);
            }
            sim.Tick(.02f);
            Assert.AreEqual(16, sim.Units.Count);
            // Mix identical positions and sub-tile gaps in a single row.
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                u.MoveForward(1, (12f + i / 4 * .35f) / u.Definition.moveSpeed, sim.LaneLength);
            }
            var physical = sim.Units.Select(u => u.X).ToArray();
            view.SyncFromSimulation(.033f);
            var origin = new System.Collections.Generic.List<float>();
            foreach (var side in new[] { FactionSide.Left, FactionSide.Right })
            {
                var row = sim.Units.Where(u => u.Side == side).OrderBy(u => u.X).ToArray();
                var name = "SpineUnit_" + row[0].Definition.unitId;
                var roots = Object.FindObjectsOfType<Transform>().Where(t => t.name == name)
                    .Select(t => t.position.x).OrderBy(x => x).ToArray();
                Assert.AreEqual(row.Length, roots.Length);
                for (int i = 0; i < row.Length; i++) origin.Add(roots[i] - row[i].X);
            }
            Assert.AreEqual(origin.Min(), origin.Max(), .0001f, "Both sides must use the same world origin.");
            for (int frame = 0; frame < 60; ++frame)
            {
                view.SyncFromSimulation(.033f);
                for (int i = 0; i < sim.Units.Count; ++i)
                {
                    var u = sim.Units[i];
                    Assert.AreEqual(physical[i], u.X);
                    Assert.AreEqual(0f, u.VisualYOffset);
                    Assert.AreEqual(0f, view.DisplayOffset(u.UnitId), .0001f);
                }
            }
        }

        [UnityTest]
        public IEnumerator StationaryUnitsKeepTheirFeetWhenAFrontRankDisappears()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            var game = Object.FindObjectOfType<MatchController>();
            var view = Object.FindObjectOfType<BattleScenePresenter>();
            Assert.IsTrue(game.StartMatch(Resources.Load<MatchSetupSO>("Episodes/EP02/MatchSetup_EP02")));
            var sim = game.Simulation;
            foreach (var side in new[] { FactionSide.Left, FactionSide.Right })
            {
                game.ManualSpawnUnit(side, 3);
                game.ManualSpawnUnit(side, 1);
                game.ManualSpawnUnit(side, 1);
            }
            sim.Tick(.02f);
            foreach (var u in sim.Units) u.MoveForward(1, 12 / u.Definition.moveSpeed, sim.LaneLength);
            view.SyncFromSimulation(.02f);
            var casters = sim.Units.Where(u => u.Definition.tier == 2).ToArray();
            var before = casters.Select(u => u.X + view.DisplayOffset(u.UnitId)).ToArray();
            foreach (var boss in sim.Units.Where(u => u.Definition.tier == 4))
                boss.ApplyDamage(boss.MaxHp);
            for (int i = 0; i < 30; ++i) view.SyncFromSimulation(.033f);
            for (int i = 0; i < casters.Length; ++i)
                Assert.AreEqual(before[i], casters[i].X + view.DisplayOffset(casters[i].UnitId), .0001f);
            for (int step = 0; step < 55; ++step)
            {
                foreach (var u in casters) u.MoveForward(1, .02f, sim.LaneLength);
                view.SyncFromSimulation(.02f);
                for (int i = 0; i < casters.Length; ++i)
                {
                    var u = casters[i];
                    float x = u.X + view.DisplayOffset(u.UnitId);
                    float delta = (x - before[i]) * u.ForwardDirection;
                    Assert.AreEqual(u.Definition.moveSpeed * .02f, delta, .0001f);
                    before[i] = x;
                }
            }
        }

        [UnityTest]
        public IEnumerator LateVolleyAndHealLeaveTheLeadersMeterVisible()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            var game = Object.FindObjectOfType<MatchController>();
            Assert.IsTrue(game.StartMatch(Resources.Load<MatchSetupSO>("Episodes/EP02/MatchSetup_EP02")));
            var pool = Object.FindObjectOfType<FloatingDamageTextPool>();
            game.ManualSpawnUnit(FactionSide.Left, 3);
            var sim = game.Simulation;
            sim.Tick(.02f);
            var leader = sim.Units.Single();
            leader.MoveForward(1f, 19f / leader.Definition.moveSpeed, sim.LaneLength);
            yield return null;
            yield return null;
            var unit = GameObject.Find("SpineUnit_" + leader.Definition.unitId);
            var bar = unit.transform.Find("HpBar");
            Assert.NotNull(bar);
            var origin = bar.position + Vector3.up * .37f;
            for (int i = 0; i < 11; ++i)
                pool.Spawn(origin, i % 3 == 0 ? 400 : i % 3 == 1 ? 158 : 24,
                    Color.red, subdued: i % 3 == 2, wrapCrowdedHits: true);
            pool.SpawnHeal(origin, 16);
            Assert.AreEqual(12, pool.ActiveCount);
            var slots = new System.Collections.Generic.Dictionary<int, float>();
            for (int frame = 0; frame < 3; ++frame)
            {
                yield return null;
                var labels = pool.GetComponentsInChildren<TMPro.TextMeshPro>();
                Assert.AreEqual(12, labels.Length);
                foreach (var label in labels)
                {
                    if (frame == 0) slots[label.GetInstanceID()] = label.transform.position.x;
                    else Assert.AreEqual(slots[label.GetInstanceID()], label.transform.position.x, .001f);
                    if (Mathf.Abs(label.transform.position.x - bar.position.x) < 1.25f)
                        Assert.Greater(label.transform.position.y - bar.position.y, .20f, label.text);
                }
            }
        }

        [UnityTest]
        public IEnumerator TowerSweepKeepsAllHitsButLabelsOnlyBossesAndCleanersInEpisodeTwo()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            var game = Object.FindObjectOfType<MatchController>();
            var pool = Object.FindObjectOfType<FloatingDamageTextPool>();
            var first = game.ActiveSetup;
            var second = Resources.Load<MatchSetupSO>("Episodes/EP02/MatchSetup_EP02");
            var damageBase = typeof(BattleSimulation).GetMethod("ApplyHitToBase",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

            foreach (var setup in new[] { second, first })
            {
                Assert.IsTrue(game.StartMatch(setup));
                var sim = game.Simulation;
                for (int i = 0; i < 8; i++) game.ManualSpawnUnit(FactionSide.Right, 1);
                game.ManualSpawnUnit(FactionSide.Right, 0);
                game.ManualSpawnUnit(FactionSide.Right, 2);
                game.ManualSpawnUnit(FactionSide.Right, 3);
                sim.Tick(.02f);
                if (setup == second)
                    for (int i = 0; i < setup.rightFaction.factionSkill.ballsRequired; i++) sim.RightSkill.AddSkillBall();
                var attackers = sim.Units.ToArray();
                Assert.AreEqual(setup == second ? 12 : 11, attackers.Length);
                pool.ClearAll();
                var troop = attackers.First(u => u.Definition.tier == 2);
                // Even a lethal-looking hit with no attacker ID is not necessarily a purge.
                foreach (var kind in new[] { HitEffectKind.MeleeSlash, HitEffectKind.TowerArts, HitEffectKind.Scorch })
                    game.EventBus.Publish(new UnitDamagedEvent(troop.UnitId, troop.Side,
                        kind == HitEffectKind.Scorch ? 400f : troop.MaxHp, 0, troop.X, troop.VisualYOffset, kind));
                Assert.AreEqual(3, pool.ActiveCount);
                pool.ClearAll();
                foreach (var unit in attackers)
                    unit.MoveForward(1f, sim.LaneLength * 2f / unit.Definition.moveSpeed, sim.LaneLength);
                int hits = 0, deaths = 0;
                game.EventBus.Subscribe<UnitDamagedEvent>(e => ++hits);
                game.EventBus.Subscribe<UnitDiedEvent>(e => ++deaths);
                damageBase.Invoke(sim, new object[] { sim.LeftBase, 3000f, HitEffectKind.MeleeSlash, null });
                Assert.AreEqual(500f, sim.LeftBase.CurrentHp);
                Assert.AreEqual(attackers.Length, hits);
                Assert.AreEqual(hits, deaths);
                Assert.IsTrue(attackers.All(u => !u.IsAlive));
                Assert.AreEqual(setup == second ? 2 : hits, pool.ActiveCount);
                if (setup == second)
                    CollectionAssert.AreEquivalent(new[] { "3050", "950" },
                        pool.GetComponentsInChildren<TMPro.TextMeshPro>().Select(label => label.text));
            }
        }

        [UnityTest]
        public IEnumerator EpisodeTwoEndCardStaysBetweenScoresAndClearsOnRestart()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            var game = Object.FindObjectOfType<MatchController>();
            var hud = Object.FindObjectOfType<MatchHudController>().transform;
            var first = game.ActiveSetup;
            var second = Resources.Load<MatchSetupSO>("Episodes/EP02/MatchSetup_EP02");
            Assert.IsTrue(game.StartMatch(second));
            var left = (RectTransform)hud.Find("LeftHudCard");
            var right = (RectTransform)hud.Find("RightHudCard");
            foreach (var winner in new[] { FactionSide.Left, FactionSide.Right })
            {
                game.EventBus.Publish(new MatchEndedEvent(winner));
                var result = (RectTransform)hud.Find("ScoreResult");
                Assert.IsTrue(result.gameObject.activeSelf);
                Assert.Greater(result.anchorMin.x, left.anchorMax.x);
                Assert.Less(result.anchorMax.x, right.anchorMin.x);
                Assert.AreEqual(left.anchorMin.y, result.anchorMin.y, .0001f);
                var team = winner == FactionSide.Left ? second.leftFaction : second.rightFaction;
                StringAssert.Contains(team.factionName, result.Find("Winner").GetComponent<TMPro.TMP_Text>().text);
                Assert.IsFalse(hud.Find("VictoryBanner").gameObject.activeSelf);
                game.RestartMatch();
                Assert.IsFalse(result.gameObject.activeSelf);
            }
            Assert.IsTrue(game.StartMatch(first));
            game.EventBus.Publish(new MatchEndedEvent(FactionSide.Right));
            Assert.IsTrue(hud.Find("VictoryBanner").gameObject.activeSelf);
            Assert.IsFalse(hud.Find("ScoreResult").gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator SkillCountdownLeavesTheBattleClearAndRestoresEpisodeOne()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            var game = Object.FindObjectOfType<MatchController>();
            var hud = Object.FindObjectOfType<MatchHudController>().transform;
            var first = game.ActiveSetup;
            var left = (RectTransform)hud.Find("LeftHudCard/InnerFill/ActiveSkill");
            var right = (RectTransform)hud.Find("RightHudCard/InnerFill/ActiveSkill");
            var oldMin = right.anchorMin;
            var oldMax = right.anchorMax;
            var top = hud.Find("CenterVsPanel/InnerFill");
            var code = top.Find("RightSubTag").GetComponent<TMPro.TMP_Text>();
            var oldCodeColor = code.color;
            Assert.IsTrue(game.StartMatch(Resources.Load<MatchSetupSO>("Episodes/EP02/MatchSetup_EP02")));
            Assert.IsTrue(top.Find("PortraitBacklight").gameObject.activeSelf);
            Assert.AreEqual("SIRACUSA", code.text);
            foreach (var side in new[] { FactionSide.Left, FactionSide.Right })
            {
                var banner = side == FactionSide.Left ? left : right;
                game.EventBus.Publish(new FactionSkillStateChangedEvent(side, 4, 10, 0, true, 3.5f));
                Assert.IsTrue(banner.gameObject.activeSelf);
                Assert.Greater(banner.anchorMin.y, .49f);
                Assert.LessOrEqual(banner.anchorMax.y, 1f);
                Assert.AreEqual("4 / 10", banner.parent.Find("SkillCharge").GetComponent<TMPro.TMP_Text>().text);
                Assert.AreEqual(side == FactionSide.Left ? "燃烧的芦苇丛" : "清算时刻",
                    banner.Find("Status/Effect").GetComponent<TMPro.TMP_Text>().text);
                game.EventBus.Publish(new FactionSkillStateChangedEvent(side, 5, 10, 0, false, 0));
                Assert.IsFalse(banner.gameObject.activeSelf);
                game.EventBus.Publish(new FactionSkillStateChangedEvent(side, 5, 10, 0, true, 3.2f));
            }
            Assert.IsTrue(game.StartMatch(first));
            Assert.IsFalse(left.gameObject.activeSelf || right.gameObject.activeSelf);
            Assert.IsFalse(top.Find("PortraitBacklight").gameObject.activeSelf);
            Assert.AreEqual(oldCodeColor, code.color);
            Assert.AreEqual(13f, code.fontSize);
            Assert.AreEqual(oldMin, right.anchorMin);
            Assert.AreEqual(oldMax, right.anchorMax);
            Assert.IsFalse(right.Find("Status/Effect").GetComponent<TMPro.TMP_Text>().enableAutoSizing);
        }

        [UnityTest]
        public IEnumerator OriginalSoundsFollowContactAndGroupSimultaneousHits()
        {
            if (Resources.Load<AudioClip>("BattleSfx/e_atk_dmbullet_n") == null)
                Assert.Ignore("Local EP02 audio has not been imported.");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            var game = Object.FindObjectOfType<MatchController>();
            var first = game.ActiveSetup;
            var setup = Resources.Load<MatchSetupSO>("Episodes/EP02/MatchSetup_EP02");
            Assert.IsTrue(game.StartMatch(setup));
            var voices = game.transform.Find("BattleSfx").GetComponents<AudioSource>();
            int Count(string name) => voices.Count(v => v.clip != null && v.clip.name == name);
            BattleUnitState Left(int index) => new BattleUnitState(index + 1, FactionSide.Left,
                setup.leftFaction.roster[index], 5, 0, .5f);
            void Hit(string source, HitEffectKind kind, FactionSide victim = FactionSide.Right) =>
                game.EventBus.Publish(new UnitDamagedEvent(10, victim, 24, 0, 5, 0, kind, sourceDefinitionId: source));

            game.EventBus.Publish(new CombatActionEvent(CombatAction.Windup, Left(0)));
            Hit(null, HitEffectKind.ScorchTick);
            Assert.IsFalse(voices.Any(v => v.clip != null));
            Hit("enemy_1288_duskls", HitEffectKind.MeleeSlash);
            Hit("enemy_1277_sgman", HitEffectKind.MeleeSlash, FactionSide.Left);
            Assert.AreEqual(1, Count("e_imp_mediumsword"));
            Assert.AreEqual(1, Count("e_imp_sword_n"));
            game.RestartMatch();
            var leader = Left(3);
            for (int i = 0; i < 2; ++i)
                game.EventBus.Publish(new CombatActionEvent(CombatAction.Launch, leader));
            Assert.AreEqual(1, Count("e_atk_dmbullet_n"));
            Assert.AreEqual(0, Count("e_imp_dmbullet_n"));
            for (int i = 0; i < 20; ++i)
            {
                Hit(leader.Definition.unitId, HitEffectKind.ArtsBurst);
                Hit(null, HitEffectKind.Dominion);
                Hit(null, HitEffectKind.Scorch);
            }
            Assert.AreEqual(1, Count("e_imp_dmbullet_n"));
            Assert.AreEqual(1, Count("b_char_fireharm"));
            Assert.AreEqual(0, Count("e_imp_dmfttr_d"));
            game.EventBus.Publish(new TerraEvent(TerraCue.Detonate, FactionSide.Left, 5));
            Assert.AreEqual(1, Count("e_imp_dmfttr_d"));

            game.RestartMatch();
            Hit("enemy_1535_wlfmster", HitEffectKind.ArtsBurst, FactionSide.Left);
            Assert.AreEqual(1, Count("e_imp_wlfmster_h"));
            game.EventBus.Publish(new TerraEvent(TerraCue.WolfStrike, FactionSide.Right, 5));
            Assert.AreEqual(1, Count("e_imp_wlfmster_h"), "The visual cue cannot deal an audible hit.");
            Hit("enemy_1535_wlfmster", HitEffectKind.WolfSecond, FactionSide.Left);
            Assert.AreEqual(2, Count("e_imp_wlfmster_h"));

            game.RestartMatch();
            game.EventBus.Publish(new UnitDiedEvent(1, FactionSide.Right, setup.rightFaction.roster[2]));
            Assert.AreEqual(0, Count("e_imp_carcrush_1"));
            game.EventBus.Publish(new TerraEvent(TerraCue.Car, FactionSide.Right, 5));
            Assert.AreEqual(1, Count("e_imp_carcrush_1"));
            game.EventBus.Publish(new UnitDiedEvent(2, FactionSide.Right, setup.rightFaction.roster[0]));
            Assert.AreEqual(0, Count("e_imp_spiritdie"));
            game.SetTimeScale(0);
            Assert.IsTrue(game.StartMatch(first));
            yield return new WaitForSeconds(.6f);
            Assert.AreEqual(0, Count("e_imp_spiritdie"), "Delayed EP02 sounds cannot follow a restart into EP01.");
            Assert.AreEqual(8, game.GetComponentsInChildren<AudioSource>().Length);
        }

        [UnityTest]
        public IEnumerator UnblockedAshShowsTheCommonInvisibleEffectUntilContact()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            var game = Object.FindObjectOfType<MatchController>();
            Assert.IsTrue(game.StartMatch(Resources.Load<MatchSetupSO>("Episodes/EP02/MatchSetup_EP02")));
            var sim = game.Simulation;
            game.ManualSpawnUnit(FactionSide.Left, 0);
            sim.Tick(.02f);
            var unit = sim.Units.First();
            unit.MoveForward(1, 9f, sim.LaneLength);
            typeof(BattleSimulation).GetMethod("ApplyHitToUnit",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(sim, new object[] { unit, 5000f, 0f, HitEffectKind.MeleeSlash, 1, null, null });
            yield return null;
            yield return null;
            Assert.IsTrue(unit.Hidden && unit.IsEmber && !unit.EmberBlocked);
            var root = GameObject.Find("SpineUnit_" + unit.Definition.unitId).transform;
            Assert.IsNotNull(root.Find("common_invisible"));
            Assert.IsNull(root.Find("enemy_sgkill_buff"));
            game.ManualSpawnUnit(FactionSide.Right, 0);
            sim.Tick(.02f);
            var enemy = sim.Units.Last();
            enemy.MoveForward(1, (enemy.X - unit.X - 1.5f) / enemy.Definition.moveSpeed, sim.LaneLength);
            sim.Tick(.02f);
            yield return null;
            yield return null;
            Assert.IsFalse(unit.Hidden);
            Assert.IsTrue(unit.EmberBlocked);
            Assert.IsTrue(root.Find("common_invisible") == null);
        }

        [UnityTest]
        public IEnumerator KindledLeaderFinishesTheFourExitTracksAfterLeavingTheRoster()
        {
            const string prefix = "enemy_ncrmcr_c2_buff_";
            if (!Resources.Load<GameObject>("TerraExtras/" + prefix + "weapon_end_01"))
                Assert.Ignore("Local EP02 supplemental effects have not been imported.");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            var game = Object.FindObjectOfType<MatchController>();
            Assert.IsTrue(game.StartMatch(Resources.Load<MatchSetupSO>("Episodes/EP02/MatchSetup_EP02")));
            var sim = game.Simulation;
            game.ManualSpawnUnit(FactionSide.Left, 3);
            game.ManualSpawnUnit(FactionSide.Right, 2);
            sim.Tick(.02f);
            var leader = sim.Units.Single(a => a.Ability == UnitAbility.Eblana);
            var car = sim.Units.Single(a => a.Ability == UnitAbility.FamilyCar);
            leader.MoveForward(1, 18 / leader.Definition.moveSpeed, sim.LaneLength);
            car.MoveForward(1, 18 / car.Definition.moveSpeed, sim.LaneLength);
            leader.ApplyDamage(leader.MaxHp * .6f);
            sim.Tick(.02f);
            Assert.IsTrue(leader.Kindled);
            yield return null;
            yield return null;
            var root = GameObject.Find("SpineUnit_enemy_1536_ncrmcr").transform;
            Assert.NotNull(root.Find(prefix + "eye_01"));
            leader.ApplyDamage(leader.MaxHp);
            Assert.IsTrue(sim.CanDeployBoss(FactionSide.Left));
            yield return null;
            yield return null;
            Assert.Greater(root.GetComponent<IUnitVisual>().DieClipDuration, 3.9f);
            foreach (var slot in new[] { "eye", "tail", "waist", "weapon" })
            {
                Assert.IsNull(root.Find(prefix + slot + "_01"));
                Assert.NotNull(root.Find(prefix + slot + "_end_01"));
            }
            for (int i = 0; i < 120; ++i) sim.Tick(.02f);
            var view = Object.FindObjectOfType<BattleScenePresenter>();
            view.SyncFromSimulation(.1f);
            Assert.IsFalse(sim.Units.Contains(leader));
            Assert.NotNull(root.Find(prefix + "weapon_end_01"));
            for (int i = 0; i < 45; ++i) view.SyncFromSimulation(.1f);
            yield return null;
            Assert.IsTrue(root == null);
            Assert.IsNull(GameObject.Find(prefix + "weapon_end_01"));
        }

        [UnityTest]
        public IEnumerator ExtinguishedAshCancelsBothLayersOfTheRise()
        {
            if (!Resources.Load<GameObject>("TerraExtras/enemy_duskls_revive_4"))
                Assert.Ignore("Local EP02 supplemental effects have not been imported.");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            var game = Object.FindObjectOfType<MatchController>();
            Assert.IsTrue(game.StartMatch(Resources.Load<MatchSetupSO>("Episodes/EP02/MatchSetup_EP02")));
            var sim = game.Simulation;
            game.ManualSpawnUnit(FactionSide.Left, 0);
            sim.Tick(.02f);
            var unit = sim.Units.First();
            unit.MoveForward(1, 7, sim.LaneLength);
            var apply = typeof(BattleSimulation).GetMethod("ApplyHitToUnit",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            void Hit() => apply.Invoke(sim, new object[] { unit, 5000f, 0f, HitEffectKind.MeleeSlash, 1, null, null });
            Hit();
            yield return null;
            yield return null;
            Assert.NotNull(GameObject.Find("enemy_duskls_idle_2"));
            Assert.IsNull(GameObject.Find("enemy_duskls_revive_4"));
            for (int i = 0; i < 200 && !unit.EmberRising; i++) sim.Tick(.02f);
            yield return null;
            yield return null;
            Assert.IsTrue(unit.EmberRising);
            Assert.NotNull(GameObject.Find("enemy_duskls_revive_3"));
            Assert.NotNull(GameObject.Find("enemy_duskls_revive_4"));
            for (int i = 0; i < 5; i++) Hit();
            Assert.IsFalse(unit.EmberRising);
            yield return null;
            yield return null;
            Assert.IsTrue(GameObject.Find("enemy_duskls_revive_3") == null);
            Assert.IsTrue(GameObject.Find("enemy_duskls_revive_4") == null);
            Assert.IsFalse(unit.Returned);
        }

        [UnityTest]
        public IEnumerator ReedFireCoversFractionalEdgesOnceAndCanReigniteWhileCooling()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            var game = Object.FindObjectOfType<MatchController>();
            Assert.IsTrue(game.StartMatch(Resources.Load<MatchSetupSO>("Episodes/EP02/MatchSetup_EP02")));
            game.enabled = false;
            var sim = game.Simulation;
            var view = Object.FindObjectOfType<BattleScenePresenter>();
            var light = typeof(BattleSimulation).GetMethod("SmallFire",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            void Ignite() => light.Invoke(sim, new object[] { FactionSide.Left, 20.25f });
            SpriteRenderer[] Heat() => view.GetComponentsInChildren<SpriteRenderer>()
                .Where(r => r.name == "ReedHeat").OrderBy(r => r.transform.position.x).ToArray();
            Ignite();
            Ignite();
            view.SyncFromSimulation(.02f);
            var hot = Heat();
            Assert.AreEqual(3, hot.Length);
            CollectionAssert.AreEqual(new[] { .75f, 1f, .25f },
                hot.Select(r => r.transform.parent.localScale.x).ToArray());
            Assert.AreEqual(3, view.GetComponentsInChildren<ParticleSystem>().Count(ps => ps.name == "ReedFringe"));
            float alpha = hot[1].color.a;
            void BurnOut()
            {
                for (int i = 0; i < 100; ++i) sim.Tick(.033f);
                Assert.IsEmpty(sim.Fields);
                view.SyncFromSimulation(.15f);
            }
            BurnOut();
            Assert.That(hot[1].color.a, Is.InRange(.01f, alpha - .01f));
            Ignite();
            view.SyncFromSimulation(.02f);
            CollectionAssert.AreEqual(hot, Heat());
            Assert.AreEqual(alpha, hot[1].color.a);
            Assert.IsTrue(hot[1].transform.parent.GetComponentsInChildren<ParticleSystem>().All(ps => ps.isPlaying));
            BurnOut();
            view.SyncFromSimulation(.8f);
            yield return null;
            Assert.IsEmpty(Heat());
        }

        [UnityTest]
        public IEnumerator ScorchDamageFollowsOneNativeDebuffUntilTheLastTick()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            var game = Object.FindObjectOfType<MatchController>();
            var setup = Resources.Load<MatchSetupSO>("Episodes/EP02/MatchSetup_EP02");
            Assert.IsTrue(game.StartMatch(setup));
            game.enabled = false;
            var sim = game.Simulation;
            var view = Object.FindObjectOfType<BattleScenePresenter>();
            game.ManualSpawnUnit(FactionSide.Right, 3);
            sim.Tick(.02f);
            var wolf = sim.Units.Single();
            wolf.MoveForward(1f, 9f / wolf.Definition.moveSpeed, sim.LaneLength);
            view.SyncFromSimulation(.02f);
            typeof(BattleSimulation).GetMethod("AddBurn",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(sim, new object[] { wolf, setup.leftFaction.factionSkill, 400f });
            view.SyncFromSimulation(.02f);
            var flames = GameObject.Find("common_firedamage_debuff");
            Assert.IsNotNull(flames);
            for (int second = 1; second <= 10; second++)
            {
                for (int tick = 0; tick < 50; tick++) sim.Tick(.02f);
                view.SyncFromSimulation(1f);
                yield return null;
                Assert.AreEqual(wolf.MaxHp - 400 - second * 30, wolf.CurrentHp);
                Assert.IsNull(GameObject.Find("common_firedamage_hit"));
                if (second < 10) Assert.AreSame(flames, GameObject.Find("common_firedamage_debuff"));
            }
            Assert.IsTrue(flames == null);
            Assert.IsNull(GameObject.Find("common_firedamage_debuff"));
        }

        [UnityTest]
        public IEnumerator ScorchBurstsFitTheVictimAndOutliveALethalHit()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            var game = Object.FindObjectOfType<MatchController>();
            var setup = Resources.Load<MatchSetupSO>("Episodes/EP02/MatchSetup_EP02");
            Assert.IsTrue(game.StartMatch(setup));
            game.ManualSpawnUnit(FactionSide.Right, 0);
            game.ManualSpawnUnit(FactionSide.Right, 3);
            var sim = game.Simulation;
            sim.Tick(.02f);
            var wolf = sim.Units.Single(u => u.Definition.tier == 4);
            var soldier = sim.Units.Single(u => u.Definition.tier == 1);
            soldier.MoveForward(1, 12f / soldier.Definition.moveSpeed, sim.LaneLength);
            wolf.MoveForward(1, 7f / wolf.Definition.moveSpeed, sim.LaneLength);
            yield return null;
            yield return null;
            var ignite = typeof(BattleSimulation).GetMethod("AddBurn",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            foreach (var unit in new[] { soldier, wolf })
                ignite.Invoke(sim, new object[] { unit, setup.leftFaction.factionSkill, 500f });
            yield return null;
            var rings = Object.FindObjectsOfType<Transform>().Where(t => t.name == "common_firedamage_hit")
                .OrderBy(t => t.position.x).ToArray();
            Assert.IsFalse(soldier.IsAlive);
            Assert.AreEqual(wolf.MaxHp - 400f, wolf.CurrentHp);
            Assert.AreEqual(2, rings.Length);
            Assert.Greater(rings[0].localScale.x, 1.16f);
            Assert.Greater(rings[1].localScale.x, rings[0].localScale.x * 1.3f);
            Assert.Greater(rings[1].position.y, rings[0].position.y);
            var residual = GameObject.Find("SpineUnit_enemy_1535_wlfmster").transform.Find("common_firedamage_debuff");
            Assert.NotNull(residual);
            Assert.Greater(residual.localScale.x, 1f);
            game.RestartMatch();
            yield return null;
            Assert.IsNull(GameObject.Find("common_firedamage_hit"));
            Assert.IsNull(GameObject.Find("common_firedamage_debuff"));
        }

        [UnityTest]
        public IEnumerator CleanerMeterClearsBothTowerFramesAndSettlesAfterLeaving()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            var game = Object.FindObjectOfType<MatchController>();
            var setup = Resources.Load<MatchSetupSO>("Episodes/EP02/MatchSetup_EP02");
            Assert.IsTrue(game.StartMatch(setup));
            var sim = game.Simulation;
            var view = Object.FindObjectOfType<BattleScenePresenter>();
            for (int i = 0; i < setup.rightFaction.factionSkill.ballsRequired; i++) sim.RightSkill.AddSkillBall();
            var cleaner = sim.Units.Single(u => u.IsCleaner);
            view.SyncFromSimulation(.02f);
            yield return null;
            var frame = GameObject.Find("SpineUnit_enemy_1283_sgkill").transform.Find("HpFrame").GetComponent<SpriteRenderer>();
            var towers = view.GetComponentsInChildren<SpriteRenderer>()
                .Where(s => s.name == "TowerHpFrame").OrderBy(s => s.bounds.center.x).ToArray();
            Assert.AreEqual(2, towers.Length);
            float firstHeight = frame.bounds.center.y;
            Assert.Greater(frame.bounds.min.y, towers[1].bounds.max.y);
            cleaner.MoveForward(1f, 5f / cleaner.Definition.moveSpeed, sim.LaneLength);
            for (int i = 0; i < 25; i++) view.SyncFromSimulation(.02f);
            Assert.Less(frame.bounds.center.y, firstHeight - .05f);
            cleaner.MoveForward(1f, sim.LaneLength / cleaner.Definition.moveSpeed, sim.LaneLength);
            view.SyncFromSimulation(.02f);
            Assert.Greater(frame.bounds.min.y, towers[0].bounds.max.y);
            Assert.AreEqual(0f, cleaner.VisualYOffset);
        }

        [UnityTest]
        public IEnumerator CleanerUsesTheNativeVeilAndSwitchesEyesAtExecution()
        {
            if (!Resources.Load<GameObject>("TerraFX/enemy_sgkill_buff"))
                Assert.Ignore("Local EP02 visuals have not been imported.");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            var game = Object.FindObjectOfType<MatchController>();
            var setup = Resources.Load<MatchSetupSO>("Episodes/EP02/MatchSetup_EP02");
            Assert.IsTrue(game.StartMatch(setup));
            var sim = game.Simulation;
            for (int i = 0; i < setup.rightFaction.factionSkill.ballsRequired; i++) sim.RightSkill.AddSkillBall();
            var cleaner = sim.Units.Single(u => u.IsCleaner);
            cleaner.MoveForward(1, 9f, sim.LaneLength);
            yield return null;
            yield return null;
            var root = GameObject.Find("SpineUnit_enemy_1283_sgkill").transform;
            Assert.IsTrue(cleaner.Hidden);
            Assert.NotNull(root.Find("enemy_sgkill_buff"));
            Assert.NotNull(root.Find("HpBar"));
            Assert.Greater(root.Find("HpBar").localPosition.y, 3.3f, "The cleaner needs clearance above the moving mask.");
            Assert.IsNull(root.Find("common_invisible"));
            Assert.NotNull(root.Find("enemy_sgkill_eye_01"));
            Assert.IsNull(root.Find("enemy_sgkill_eye_02"));
            sim.EnqueueSpawn(FactionSide.Left, setup.leftFaction.roster[2]);
            sim.Tick(.02f);
            var guard = sim.Units.First(u => u.Side == FactionSide.Left);
            guard.MoveForward(1, (cleaner.X - 3f - guard.X) / guard.Definition.moveSpeed, sim.LaneLength);
            sim.Tick(.02f);
            yield return null;
            yield return null;
            Assert.IsTrue(cleaner.Executing);
            var eye = root.Find("enemy_sgkill_eye_02");
            Assert.NotNull(eye);
            Assert.IsNull(root.Find("enemy_sgkill_eye_01"));
            Assert.Greater(eye.GetComponentInChildren<MeshFilter>().sharedMesh.bounds.size.x, 9f);
            Assert.IsTrue(root.GetComponent<ArknightsPlinko.Visual.ICombatVisual>().TryGetAnchor("F_Heads", out var head));
            Assert.Less(Vector3.Distance(eye.position, head), .08f);
            guard.MoveForward(1, Mathf.Max(0,cleaner.X - 1f - guard.X) / guard.Definition.moveSpeed, sim.LaneLength);
            sim.Tick(.02f);
            yield return null;
            yield return null;
            Assert.IsFalse(cleaner.Hidden);
            Assert.IsNull(root.Find("enemy_sgkill_buff"));
            Assert.AreSame(eye, root.Find("enemy_sgkill_eye_02"));
            game.RestartMatch();
            yield return null;
            Assert.IsNull(GameObject.Find("enemy_sgkill_eye_02"));
        }

        [UnityTest]
        public IEnumerator OptionalSlotsLeaveThePaidBossInReserveUntilTheWaveEnds()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            var game = Object.FindObjectOfType<MatchController>();
            var setup = Object.Instantiate(Resources.Load<MatchSetupSO>("Episodes/EP02/MatchSetup_EP02"));
            setup.secondBossUnlockAtSeconds = 600f;
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            foreach (var side in new[] { FactionSide.Left, FactionSide.Right })
            {
                Assert.IsTrue(game.StartMatch(setup));
                var sim = game.Simulation;
                bool left = side == FactionSide.Left;
                var rig = (Plinko.FactionPlinkoRig)typeof(MatchController)
                    .GetField(left ? "leftPlinkoRig" : "rightPlinkoRig", flags).GetValue(game);
                var credit = rig.GetType().GetMethod("CreditUnitSlot", flags);
                var advance = rig.GetType().GetMethod("FixedUpdate", flags);
                int cost = (left ? setup.leftFaction : setup.rightFaction).roster[3].plinkoBallCost;
                int charge = -1, count = 0;
                game.EventBus.Subscribe<UnitChargeChangedEvent>(e =>
                {
                    if (e.Side == side && e.SlotIndex == 3) charge = e.CurrentBalls;
                });
                game.EventBus.Subscribe<UnitSpawnedEvent>(e => { if (e.Definition.tier == 4) ++count; });
                for (int i = 0; i < 2 * cost; i++) credit.Invoke(rig, new object[] { 3 });
                sim.Tick(.02f);
                var first = sim.Units.Single(u => u.Definition.tier == 4);
                first.MoveForward(1f, sim.LaneLength * 2f / first.Definition.moveSpeed, sim.LaneLength);
                typeof(BattleSimulation).GetMethod("ApplyHitToBase", flags).Invoke(sim,
                    new object[] { left ? sim.RightBase : sim.LeftBase, 3000f, HitEffectKind.MeleeSlash, null });
                Assert.IsFalse(first.IsAlive);
                for (int i = 0; i < 95; i++)
                {
                    advance.Invoke(rig, null);
                    sim.Tick(.02f);
                    if (i != 84) continue;
                    Assert.AreEqual(cost, charge);
                    Assert.AreEqual(1, count);
                }
                Assert.AreEqual(0, charge);
                Assert.AreEqual(2, count);
                var next = sim.Units.Single(u => u.Definition.tier == 4 && u.IsAlive);
                Assert.AreNotSame(first, next);
                Assert.AreEqual(next.MaxHp, next.CurrentHp);
            }
            Object.Destroy(setup);
        }

        [UnityTest]
        public IEnumerator EachThirdSlotReportsItsOwnCostAndStillFundsInfantry()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            var game = Object.FindObjectOfType<MatchController>();
            var setup = Resources.Load<MatchSetupSO>("Episodes/EP02/MatchSetup_EP02");
            Assert.IsTrue(game.StartMatch(setup));
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            foreach (var side in new[] { FactionSide.Left, FactionSide.Right })
            {
                bool left = side == FactionSide.Left;
                int cost = left ? 10 : 11;
                var rig = (Plinko.FactionPlinkoRig)typeof(MatchController)
                    .GetField(left ? "leftPlinkoRig" : "rightPlinkoRig", flags).GetValue(game);
                var credit = rig.GetType().GetMethod("CreditUnitSlot", flags);
                UnitChargeChangedEvent last = default;
                game.EventBus.Subscribe<UnitChargeChangedEvent>(e =>
                {
                    if (e.Side == side && e.SlotIndex == 2) last = e;
                });
                for (int ball = 1; ball <= 12; ball++)
                {
                    credit.Invoke(rig, new object[] { 2 });
                    game.Simulation.Tick(.02f);
                    Assert.AreEqual(cost, last.CostBalls);
                    Assert.AreEqual(ball % cost, last.CurrentBalls);
                    var allies = game.Simulation.Units.Where(u => u.Side == side);
                    Assert.AreEqual(ball / cost, allies.Count(u => u.Definition.tier == 3));
                    Assert.AreEqual(ball / 12, allies.Count(u => u.Definition.tier == 1));
                }
            }
        }

        [UnityTest]
        public IEnumerator EveryPaidBossDeploysAndTheFourthChargeStartsImmediately()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            var game = Object.FindObjectOfType<MatchController>();
            var setup = Resources.Load<MatchSetupSO>("Episodes/EP02/MatchSetup_EP02");
            Assert.IsTrue(game.StartMatch(setup));
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var rig = (Plinko.FactionPlinkoRig)typeof(MatchController).GetField("leftPlinkoRig", flags).GetValue(game);
            var credit = rig.GetType().GetMethod("CreditUnitSlot", flags);
            int current = -1;
            game.EventBus.Subscribe<UnitChargeChangedEvent>(e =>
            {
                if (e.Side == FactionSide.Left && e.SlotIndex == 3) current = e.CurrentBalls;
            });
            int cost = setup.leftFaction.roster[3].plinkoBallCost;
            Assert.AreEqual(1.5f, Plinko.FactionPlinkoRig.GetUpperFireIntervalSeconds(240f, setup.minimumUpperFireInterval));
            Assert.AreEqual(2f, Plinko.FactionPlinkoRig.GetUpperFireIntervalSeconds(239f, setup.minimumUpperFireInterval));
            for (int i = 0; i < 3 * cost + 1; i++)
            {
                credit.Invoke(rig, new object[] {3});
                Assert.AreEqual((i + 1) % cost, current);
            }
            var sim = game.Simulation;
            sim.Tick(.02f);
            Assert.AreEqual(3, sim.Units.Count(u => u.Definition.tier == 4));
            Assert.AreEqual((3 * cost + 1) / 12, sim.Units.Count(u => u.Definition.tier == 1));
            typeof(Plinko.FactionPlinkoRig).GetField("_elapsedSeconds", flags).SetValue(rig, 240f);
            yield return new WaitForFixedUpdate();
            Assert.AreEqual(1, current);
            Assert.AreEqual(1.5f, rig.CurrentUpperFireInterval);
            Assert.AreEqual("1.5 秒 / 球", GameObject.Find("FireInterval").GetComponent<TMPro.TMP_Text>().text);
            game.RestartMatch();
            yield return new WaitForFixedUpdate();
            Assert.IsFalse(game.Simulation.Units.Any());
            Assert.IsTrue(game.Simulation.CanDeployBoss(FactionSide.Left));
        }

        [UnityTest]
        public IEnumerator EpisodePickerLoadsNineSpinesThenReturnsToUnchangedFirstMatch()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            var game = Object.FindObjectOfType<MatchController>();
            var bar = Object.FindObjectOfType<DebugControlBarUI>();
            var first = game.ActiveSetup;
            Assert.AreEqual(1, first.episodeNumber);
            bar.TogglePanel();
            yield return null;
            var row = bar.transform.Find("DebugControlBar/EpisodeRow");
            var picker = row.Find("EpisodeDropdown").GetComponent<TMPro.TMP_Dropdown>();
            var load = row.Find("LoadEpisode").GetComponent<UnityEngine.UI.Button>();
            int next = picker.options.FindIndex(opt => opt.text.StartsWith("EP02"));
            Assert.Greater(next, 0);
            picker.value = next;
            Assert.AreSame(first, game.ActiveSetup);
            load.onClick.Invoke();
            bar.TogglePanel();
            yield return null;
            var sim = game.Simulation;
            Assert.IsTrue(sim.IsTerraMatch);
            for (int slot = 0; slot < 4; ++slot)
            {
                game.ManualSpawnUnit(FactionSide.Left, slot);
                game.ManualSpawnUnit(FactionSide.Right, slot);
            }
            for (int i = 0; i < 10; ++i) { sim.LeftSkill.AddSkillBall(); sim.RightSkill.AddSkillBall(); }
            yield return new WaitForFixedUpdate();
            yield return null;
            yield return null;
            Assert.AreEqual(9, sim.Units.Count);
            foreach (var u in sim.Units) Assert.NotNull(GameObject.Find("SpineUnit_" + u.Definition.unitId), u.Definition.unitId);
            for (int i = 0; i < 690; ++i) sim.Tick(.02f);
            yield return null;
            yield return null;
            Assert.IsTrue(sim.Units.Any(u => u.Burn > 0 || u.Recovery > 0));
            var gauge = GameObject.Find("ScorchGauge");
            Assert.IsNotNull(gauge);
            var gaugeRenderer = gauge.GetComponent<SpriteRenderer>();
            Assert.IsNotNull(gaugeRenderer);
            Assert.AreEqual("slider_ep_back_enemy", gaugeRenderer.sprite.name);
            var mat = gaugeRenderer.sharedMaterial;
            Assert.AreEqual("ArknightsPlinko/EnemyScorchGauge", mat.shader.name);
            Assert.IsTrue(mat.shader.isSupported);
            foreach (var layer in new[] { "_Plate", "_Track", "_Ring", "_BreakSpread", "_BreakHint" })
                Assert.IsNotNull(mat.GetTexture(layer), layer);
            var nova = Resources.Load<GameObject>("TerraFX/enemy_ncrmcr_skill_01_range_01");
            var smoke = nova.GetComponentsInChildren<ParticleSystemRenderer>(true)
                .Select(r => r.sharedMaterial).First(m => m != null && m.mainTexture != null && m.mainTexture.name == "smoke_47");
            Assert.AreEqual("ArknightsPlinko/TerraParticles", smoke.shader.name);
            Assert.AreEqual(512, smoke.mainTexture.width, "The 128px opaque smoke mask is a different source asset.");
            Assert.AreEqual(512, smoke.mainTexture.height);
            game.RestartMatch();
            Assert.AreEqual(2, game.ActiveSetup.episodeNumber);
            Assert.AreEqual(0, game.Simulation.Fields.Count);
            Assert.AreEqual(0, game.Simulation.RightSkill.CurrentCharge);
            Assert.IsTrue(game.StartMatch(first));
            yield return null;
            Assert.IsNull(GameObject.Find("ScorchGauge"));
            Assert.IsFalse(game.Simulation.IsTerraMatch);
            Assert.AreSame(first, game.DefaultSetup);
        }
    }
}
#endif
