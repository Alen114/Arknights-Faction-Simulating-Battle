#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;
using ArknightsPlinko.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ArknightsPlinko.Tests.PlayMode
{
    public sealed class MatchTuningTests
    {
        private const string Arena = "Assets/_Project/Scenes/ArenaMain.unity";
        private MatchController game;
        private MatchSetupSO episodeOne, episodeThree;

        [UnitySetUp]
        public IEnumerator LoadArena()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            game = Object.FindObjectOfType<MatchController>();
            episodeOne = game.ActiveSetup;
            episodeThree = Resources.Load<MatchSetupSO>("Episodes/EP03/MatchSetup_EP03");
            foreach (var voice in game.transform.Find("BattleSfx").GetComponents<AudioSource>()) voice.mute = true;
            Assert.IsTrue(game.StartMatch(episodeThree));
        }

        [UnityTearDown]
        public IEnumerator UnloadArena()
        {
            TimeScaleController.ResetGlobalTime();
            var scene = SceneManager.GetSceneByPath(Arena);
            if (scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
        }

        private MatchTuning.Field Field(int side, string label, int index = 0) =>
            game.Tuning.Pages.Where(p => p.Side == side).SelectMany(p => p.Fields)
                .Where(f => f.Label == label).ElementAt(index);

        [UnityTest]
        public IEnumerator ChineseLabelsKeepTheirAtlasAndMeshAcrossAllTuningPages()
        {
            var bar = Object.FindObjectOfType<DebugControlBarUI>();
            var pages = game.Tuning.Pages;
            for (int pass = 0; pass < 2; pass++)
            {
                bar.OpenTuning();
                var panel = GameObject.Find("MatchTuning");
                // The +/- buttons are rebuilt when a page changes. Keep only the
                // navigation and action controls that live for the entire window.
                var window = panel.transform.Find("Window");
                var buttons = window.GetComponentsInChildren<Button>()
                    .Where(b => b.transform.parent == window).ToArray();
                for (int index = 0; index < pages.Count; index++)
                {
                    var page = pages[pass == 0 ? index : pages.Count - 1 - index];
                    buttons.Single(b => b.name == page.Title).onClick.Invoke();
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    var labels = panel.GetComponentsInChildren<TMP_Text>();
                    Assert.AreEqual(2, labels.Count(l => l.text == page.Title), page.Title);
                    foreach (var field in page.Fields)
                        Assert.IsTrue(labels.Any(l => l.text == field.Label), field.Label);
                    foreach (var label in labels) CheckChineseGlyphs(label);
                }
                buttons.Single(b => b.name.StartsWith("关闭")).onClick.Invoke();
                yield return null;
                // Re-register against already expanded atlases as after a script reload.
                ChineseFontFallbackBootstrap.RegisterRuntimeChineseFallback();
                Assert.AreEqual(1, TMP_Settings.fallbackFontAssets.Count(f => f && f.name == "RuntimeChineseFallback_OS"));
            }
        }

        private static void CheckChineseGlyphs(TMP_Text label)
        {
            bool IsHan(char c) => c >= '\u3400' && c <= '\u9fff';
            int expected = label.text.Count(IsHan);
            if (expected == 0) return;
            // A populated .text alone can hide a completely blank generated label.
            var info = label.textInfo;
            int visible = 0;
            for (int i = 0; i < info.characterCount; i++)
            {
                var ch = info.characterInfo[i];
                if (!ch.isVisible || !IsHan(ch.character)) continue;
                var atlas = ch.fontAsset.atlasTextures[ch.textElement.glyph.atlasIndex];
                var mesh = info.meshInfo[ch.materialReferenceIndex];
                Assert.IsTrue(atlas && mesh.material && mesh.material.mainTexture == atlas, label.text);
                Assert.GreaterOrEqual(mesh.vertexCount, ch.vertexIndex + 4, label.text);
                visible++;
            }
            Assert.AreEqual(expected, visible, label.text);
        }

        [UnityTest]
        public IEnumerator MeleeTuningKeepsReachAndModelSizeTogether()
        {
            var session = game.Tuning;
            var unit = game.PlayingSetup.leftFaction.roster[0];
            float original = unit.visualScale;
            var scale = Field(0, "模型缩放");
            var reach = Field(0, "攻击距离 · 格");
            scale.Draft = "0.6";
            Assert.IsTrue(session.Apply(out var error), error);
            Assert.AreEqual(.6f * unit.meleeReachPerScale, reach.Value, .00001f);
            reach.Draft = "1.7";
            Assert.IsTrue(session.Apply(out error), error);
            Assert.AreEqual(1.7f, unit.AttackReach, .00001f);
            Assert.AreEqual(1.7f / unit.meleeReachPerScale, scale.Value, .00001f);
            Assert.AreEqual(original, episodeThree.leftFaction.roster[0].visualScale);
            yield return null;
        }

        [UnityTest]
        public IEnumerator LivePanelEditsTwiceUndoesAndReplaysTheSameSeedWithoutTouchingAssets()
        {
            var source = episodeThree.leftFaction.roster[0];
            float originalHp = source.maxHp;
            var originalSkill = (InvitationSkillSO)episodeThree.leftFaction.factionSkill;
            int originalCount = originalSkill.baseRelics[0];
            float originalHits = source.summon.maxHp;
            int seed = game.CurrentSeed;
            var sim = game.Simulation;
            var session = game.Tuning;
            Assert.IsFalse(session.Dirty || session.Changed || session.CanUndo);
            game.ManualSpawnUnit(FactionSide.Left, 0);
            sim.Tick(.02f);
            var unit = sim.Units.Single(u => u.Side == FactionSide.Left);
            Assert.AreSame(game.PlayingSetup.leftFaction.roster[0], unit.Definition);
            Assert.AreNotSame(source, unit.Definition);
            Assert.AreNotSame(source.summon, unit.Definition.summon);
            unit.ApplyDamage(originalHp * .5f);
            var bar = Object.FindObjectOfType<DebugControlBarUI>();
            bar.OpenTuning();
            yield return null;
            Assert.AreEqual(0f, game.CurrentSpeed);
            var panel = GameObject.Find("MatchTuning");
            Assert.IsNotNull(panel);
            var input = panel.GetComponentsInChildren<TMP_InputField>().Single(f => f.transform.parent.name == "生命上限");
            input.text = "640";
            Field(0, "基础生成数").Draft = "3";
            Field(0, "消灭所需命中").Draft = "7";
            Field(2, "左塔生命").Draft = "6100";
            Assert.IsTrue(session.Dirty);
            panel.GetComponentsInChildren<Button>().Single(b => b.name == "应用到当前局").onClick.Invoke();
            Assert.AreSame(sim, game.Simulation);
            Assert.AreEqual(640f, unit.MaxHp);
            Assert.AreEqual(320f, unit.CurrentHp, .001f);
            Assert.AreEqual(6100f, sim.LeftBase.MaxHp);
            Assert.AreEqual(3, ((InvitationSkillSO)game.PlayingSetup.leftFaction.factionSkill).baseRelics[0]);
            Assert.AreEqual(7f, unit.Definition.summon.maxHp);
            Assert.IsTrue(session.CanUndo && session.Changed && !session.Dirty);
            Field(0, "生命上限").Draft = "880";
            Field(2, "左塔生命").Draft = "8200";
            Assert.IsTrue(session.Apply(out var error), error);
            Assert.AreEqual(440f, unit.CurrentHp, .001f);
            Assert.AreEqual(8200f, sim.LeftBase.MaxHp);
            Assert.IsTrue(session.Undo(out error), error);
            Assert.AreEqual(320f, unit.CurrentHp, .001f);
            Assert.AreEqual(6100f, sim.LeftBase.MaxHp);
            Assert.IsTrue(session.Changed && !session.Dirty);
            Assert.AreEqual(originalHp, source.maxHp);
            Assert.AreEqual(originalHits, source.summon.maxHp);
            Assert.AreEqual(originalCount, originalSkill.baseRelics[0]);
            panel.GetComponentsInChildren<Button>().Single(b => b.name == "应用并同种子重开").onClick.Invoke();
            Assert.AreEqual(seed, game.CurrentSeed);
            Assert.AreNotSame(sim, game.Simulation);
            Assert.AreSame(episodeThree, game.ActiveSetup);
            Assert.AreEqual(1f, game.CurrentSpeed);
            Assert.AreEqual(0, game.Simulation.Units.Count);
            Assert.AreEqual(6100f, game.Simulation.LeftBase.CurrentHp);
            game.ManualSpawnUnit(FactionSide.Left, 0);
            game.Simulation.Tick(.02f);
            var fresh = game.Simulation.Units.Single(u => u.Side == FactionSide.Left);
            Assert.AreEqual(640f, fresh.CurrentHp);
            Assert.AreEqual(7f, fresh.Definition.summon.maxHp);
            Assert.AreEqual(originalHp, source.maxHp);
            Assert.AreEqual(originalHits, source.summon.maxHp);
            Assert.AreEqual(originalCount, originalSkill.baseRelics[0]);
        }

        [UnityTest]
        public IEnumerator InvalidDraftsAreAtomicAndGateChangesSurviveReplay()
        {
            game.SetTimeScale(0f);
            var session = game.Tuning;
            var sim = game.Simulation;
            var gatherer = game.PlayingSetup.rightFaction.roster[1];
            int originalCost = gatherer.plinkoBallCost;
            int lastCost = -1;
            bool locked = true;
            game.EventBus.Subscribe<UnitChargeChangedEvent>(e =>
            {
                if (e.Side != FactionSide.Right || e.SlotIndex != 1) return;
                lastCost = e.CostBalls;
                locked = e.IsLocked;
            });
            Field(1, "出兵消耗 · 球", 1).Draft = "3.5";
            Field(1, "解锁时间 · 秒").Draft = "0";
            Assert.IsFalse(session.Apply(out var error));
            Assert.IsNotEmpty(error);
            Assert.AreEqual(originalCost, gatherer.plinkoBallCost);
            Assert.AreEqual(-1, lastCost);
            Field(1, "出兵消耗 · 球", 1).Draft = "9";
            Field(1, "持续时间 · 秒").Draft = "25";
            Assert.IsFalse(session.Apply(out error));
            Assert.IsNotEmpty(error);
            Assert.AreEqual(originalCost, gatherer.plinkoBallCost);
            Assert.AreEqual(60f, gatherer.unlockAtSeconds);
            Assert.AreEqual(5f, ((SalviaSkillSO)game.PlayingSetup.rightFaction.factionSkill).neuralWaveDuration);
            Assert.IsFalse(session.Changed || session.CanUndo);
            Assert.AreEqual(-1, lastCost);
            Field(1, "持续时间 · 秒").Draft = "4";
            Assert.IsTrue(session.Apply(out error), error);
            Assert.AreSame(sim, game.Simulation);
            Assert.AreEqual(9, lastCost);
            Assert.IsFalse(locked);
            Assert.AreEqual(0, sim.Units.Count);
            game.Replay(true);
            game.SetTimeScale(0f);
            yield return null;
            Assert.AreEqual(9, game.PlayingSetup.rightFaction.roster[1].plinkoBallCost);
            var rig = (Plinko.FactionPlinkoRig)typeof(MatchController).GetField("rightPlinkoRig",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(game);
            Assert.IsFalse(rig.GetUnitGate(1).IsLocked);
            Assert.IsTrue(rig.GetUnitGate(2).IsLocked);
            Assert.AreEqual(originalCost, episodeThree.rightFaction.roster[1].plinkoBallCost);
            Assert.AreEqual(60f, episodeThree.rightFaction.roster[1].unlockAtSeconds);
        }

        [UnityTest]
        public IEnumerator SwitchingEpisodesDropsEditsRejectsStaleSessionsAndKeepsOlderMatchesPlayable()
        {
            var stale = game.Tuning;
            float originalHp = episodeThree.leftFaction.roster[0].maxHp;
            Field(0, "生命上限").Draft = "555";
            Assert.IsTrue(stale.Apply(out var error), error);
            Assert.AreEqual(555f, game.PlayingSetup.leftFaction.roster[0].maxHp);
            foreach (var source in new[] { episodeOne, Resources.Load<MatchSetupSO>("Episodes/EP02/MatchSetup_EP02") })
            {
                Assert.IsTrue(game.StartMatch(source));
                game.SetTimeScale(0);
                yield return null;
                Assert.AreNotSame(stale, game.Tuning);
                Assert.IsFalse(stale.Apply(out error));
                Assert.IsNotEmpty(error);
                Assert.IsFalse(game.Tuning.Changed || game.Tuning.Dirty);
                Assert.IsFalse(game.Simulation.HasEpisodeThreeFactions);
                float hp = source.leftFaction.roster[0].maxHp;
                game.ManualSpawnUnit(FactionSide.Left, 0);
                game.Simulation.Tick(.02f);
                var unit = game.Simulation.Units.Single(u => u.Side == FactionSide.Left);
                Assert.AreEqual(hp, unit.MaxHp);
                Field(0, "生命上限").Draft = MatchTuning.Field.Format(hp + 17);
                Assert.IsTrue(game.Tuning.Apply(out error), error);
                Assert.AreEqual(hp + 17, unit.MaxHp);
                Assert.AreEqual(hp, source.leftFaction.roster[0].maxHp);
                game.Tuning.ResetDraft();
                Assert.IsTrue(game.Tuning.Apply(out error), error);
                Assert.AreEqual(hp, unit.MaxHp);
                Assert.IsFalse(game.Tuning.Changed);
            }
            Assert.IsTrue(game.StartMatch(episodeThree));
            Assert.AreEqual(originalHp, game.PlayingSetup.leftFaction.roster[0].maxHp);
            Assert.IsFalse(game.Tuning.Changed || game.Tuning.Dirty || game.Tuning.CanUndo);
        }

        [UnityTest]
        public IEnumerator LocalPresetsKeepSeparateValuesAndNeverCommitAReadBeforeApply()
        {
            var local = Object.Instantiate(episodeThree);
            local.leftFaction = Object.Instantiate(local.leftFaction);
            local.leftFaction.factionId = System.Guid.NewGuid().ToString("N");
            string key = $"Arena.Tune.2.{local.episodeNumber}.{local.leftFaction.factionId}.{local.rightFaction.factionId}.";
            try
            {
                Assert.IsTrue(game.StartMatch(local));
                var session = game.Tuning;
                var field = Field(1, "攻击力", 1);
                Assert.IsFalse(session.Load(1, out var message));
                Assert.AreEqual("0.5", Field(1, "一阶段反噬 · %").Draft);
                Assert.AreEqual("1", Field(1, "二阶段反噬 · %").Draft);
                Field(1, "一阶段反噬 · %").Draft = "0.75";
                field.Draft = "11";
                Assert.IsTrue(session.Save(1, out message), message);
                Field(1, "二阶段反噬 · %").Draft = "1.5";
                field.Draft = "17";
                Assert.IsTrue(session.Save(2, out message), message);
                Assert.IsTrue(game.StartMatch(local));
                var next = game.Tuning;
                var rules = (SalviaSkillSO)game.PlayingSetup.rightFaction.factionSkill;
                Assert.IsTrue(next.Load(1, out message), message);
                Assert.AreEqual(episodeThree.rightFaction.roster[1].attackDamage, game.PlayingSetup.rightFaction.roster[1].attackDamage);
                Assert.AreEqual(.005f, rules.firstPhaseLoss);
                Assert.IsTrue(next.Apply(out message), message);
                Assert.AreEqual(.0075f, rules.firstPhaseLoss);
                Assert.AreEqual(.01f, rules.linkedLoss);
                Assert.AreEqual(11, game.PlayingSetup.rightFaction.roster[1].attackDamage);
                Assert.IsTrue(next.Load(2, out message), message);
                Assert.IsTrue(next.Apply(out message), message);
                Assert.AreEqual(.0075f, rules.firstPhaseLoss);
                Assert.AreEqual(.015f, rules.linkedLoss);
                Assert.AreEqual(17, game.PlayingSetup.rightFaction.roster[1].attackDamage);
            }
            finally
            {
                PlayerPrefs.DeleteKey(key + "1");
                PlayerPrefs.DeleteKey(key + "2");
                PlayerPrefs.Save();
                game.StartMatch(episodeThree);
                Object.Destroy(local.leftFaction);
                Object.Destroy(local);
            }
            yield return null;
        }

        [System.Serializable]
        private sealed class LegacyPreset
        {
            public string schema;
            public float[] values;
        }

        [UnityTest]
        public IEnumerator NewSkillFieldsCanBeEditedWithoutLosingChargesOrChangingAssetDefaults()
        {
            var session = game.Tuning;
            var sim = game.Simulation;
            var skill = sim.RightSkill;
            var wine = (InvitationSkillSO)game.PlayingSetup.leftFaction.factionSkill;
            for (int i = 0; i < 12; ++i) game.EventBus.Publish(new SkillBallScoredEvent(FactionSide.Right));
            Assert.AreEqual(60, skill.StackPercent);
            Assert.AreEqual(2, skill.CurrentCharge);
            Field(1, "初始分裂率 · %").Draft = "120";
            Field(1, "每次增加 · 百分点").Draft = "8";
            Field(0, "增幅额外命中", 3).Draft = "9";
            Assert.IsTrue(session.Apply(out var error), error);
            Assert.AreEqual(136, skill.StackPercent, .001f);
            Assert.AreEqual(2, skill.CurrentCharge);
            Assert.AreEqual(9, wine.extraHits[3]);
            Assert.AreEqual(5, ((InvitationSkillSO)episodeThree.leftFaction.factionSkill).extraHits[3]);
            Assert.IsTrue(session.Undo(out error), error);
            Assert.AreEqual(60, skill.StackPercent);
            Assert.AreEqual(5, wine.extraHits[3]);
            Assert.IsTrue(game.StartMatch(episodeThree));
            Assert.AreEqual(50, game.Simulation.RightSkill.StackPercent);
            Assert.AreEqual(0, game.Simulation.RightSkill.CurrentCharge);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SharedLossPresetRestoresBothPhasesWithoutShiftingLaterFields()
        {
            var session = game.Tuning;
            var rules = (SalviaSkillSO)game.PlayingSetup.rightFaction.factionSkill;
            var first = Field(1, "一阶段反噬 · %");
            var second = Field(1, "二阶段反噬 · %");
            var burst = Field(1, "爆发伤害");
            var tower = Field(2, "右塔生命");
            var chance = Field(1, "初始分裂率 · %");
            var cost = Field(1, "技能消耗 · 球");
            bool WasPresent(MatchTuning.Field f) => f != first && f.Label != "增幅额外命中" && f.Label != "每次增加 · 百分点";
            var legacy = new LegacyPreset
            {
                schema = string.Join("|", session.Pages.Select(p => p.Side + p.Title.Replace("化物器伥", "万物有灵") +
                    string.Join(",", p.Fields.Where(WasPresent).Select(f => f == second ? "连接反噬 · %" :
                        f == chance ? "分裂概率 · %" : f.Label)))),
                values = session.Pages.SelectMany(p => p.Fields).Where(WasPresent)
                    .Select(f => f == second ? 2.25f : f == burst ? 450f : f == tower ? 6300f :
                        f == chance ? 70f : f == cost ? 8f : f.Value).ToArray()
            };
            const int slot = -103;
            string key = $"Arena.Tune.2.{episodeThree.episodeNumber}.{episodeThree.leftFaction.factionId}.{episodeThree.rightFaction.factionId}.{slot}";
            try
            {
                PlayerPrefs.SetString(key, JsonUtility.ToJson(legacy));
                Assert.IsTrue(session.Load(slot, out var message), message);
                Assert.AreEqual("2.25", first.Draft);
                Assert.AreEqual("2.25", second.Draft);
                Assert.AreEqual("450", burst.Draft);
                Assert.AreEqual("6300", tower.Draft);
                Assert.AreEqual("70", chance.Draft);
                Assert.AreEqual("8", cost.Draft);
                Assert.AreEqual("5", Field(1, "每次增加 · 百分点").Draft);
                Assert.AreEqual("1", Field(0, "增幅额外命中").Draft);
                Assert.AreEqual("5", Field(0, "增幅额外命中", 3).Draft);
                Assert.AreEqual(.005f, rules.firstPhaseLoss);
                Assert.AreEqual(.01f, rules.linkedLoss);
                Assert.IsTrue(session.Apply(out message), message);
                Assert.AreEqual(.0225f, rules.firstPhaseLoss);
                Assert.AreEqual(.0225f, rules.linkedLoss);
                Assert.AreEqual(450f, rules.burstDamage);
                Assert.AreEqual(6300f, game.Simulation.RightBase.MaxHp);
            }
            finally
            {
                PlayerPrefs.DeleteKey(key);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator NeuralWaveShowsAnEffectForNewTroopsAndClearsAtExpiry()
        {
            var rules = (SalviaSkillSO)game.PlayingSetup.rightFaction.factionSkill;
            rules.neuralWaveInterval = .3f;
            rules.neuralWaveDuration = .16f;
            game.SetTimeScale(0);
            var sim = game.Simulation;
            game.ManualSpawnUnit(FactionSide.Right, 3);
            game.ManualSpawnUnit(FactionSide.Right, 0);
            for (int i = 0; i < 17; ++i) sim.Tick(.02f);
            Assert.Greater(sim.NeuralWaveRemaining(FactionSide.Right), 0f);
            game.ManualSpawnUnit(FactionSide.Right, 1);
            sim.Tick(.02f);
            yield return null;
            yield return null;
            var lit = Object.FindObjectsOfType<SpriteRenderer>().Where(r => r.name == "NeuralCharge" && r.enabled).ToList();
            Assert.AreEqual(3, lit.Count);
            foreach (var r in lit)
            {
                Assert.AreEqual(14, r.gameObject.layer);
                Assert.AreEqual("ArknightsPlinko/NeuralPulse", r.sharedMaterial.shader.name);
            }
            for (int i = 0; i < 8; ++i) sim.Tick(.02f);
            yield return null;
            yield return null;
            Assert.IsTrue(lit.All(r => r == null || !r.enabled));
        }

    }
}
#endif
