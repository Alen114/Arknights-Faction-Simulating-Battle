using System.IO;
using ArknightsPlinko.Battle;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;
using ArknightsPlinko.Editor;
using ArknightsPlinko.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ArknightsPlinko.Tests.EditMode
{
    public class EpisodeTests
    {
        private MatchSetupSO first;

        [SetUp]
        public void ReadFirst()
        {
            first = AssetDatabase.LoadAssetAtPath<MatchSetupSO>(EpisodeAssets.FirstPath);
            Assert.IsNotNull(first);
        }

        [Test]
        public void EpisodeOneCannotBeOverwrittenAndMatchesOriginalLineup()
        {
            Assert.Throws<IOException>(() => EpisodeAssets.Create(first, 1));
            var old = AssetDatabase.LoadAssetAtPath<MatchSetupSO>(
                "Assets/_Project/ScriptableObjects/Matches/MatchSetup_Default.asset");
            Assert.AreEqual(1, first.episodeNumber);
            Assert.AreNotSame(old.plinkoConfig, first.plinkoConfig);
            Assert.AreEqual(JsonUtility.ToJson(old.plinkoConfig), JsonUtility.ToJson(first.plinkoConfig));
            foreach (bool left in new[] { true, false })
            {
                var original = left ? old.leftFaction : old.rightFaction;
                var current = left ? first.leftFaction : first.rightFaction;
                Assert.AreNotSame(original, current);
                Assert.AreNotSame(original.factionSkill, current.factionSkill);
                for (int i = 0; i < 4; i++)
                {
                    var a = original.roster[i];
                    var b = current.roster[i];
                    Assert.AreNotSame(a, b);
                    Assert.AreEqual(a.unitId, b.unitId);
                    Assert.AreEqual(a.attackDamage, b.attackDamage);
                    Assert.AreEqual(a.maxHp, b.maxHp);
                    Assert.AreEqual(a.plinkoBallCost, b.plinkoBallCost);
                    Assert.AreNotSame(a.spineAnimationMap, b.spineAnimationMap);
                    Assert.AreSame(a.spineAnimationMap.skeletonDataAsset, b.spineAnimationMap.skeletonDataAsset);
                    Assert.AreEqual(JsonUtility.ToJson(a.spineAnimationMap), JsonUtility.ToJson(b.spineAnimationMap));
                }
            }
            Assert.AreEqual(2f, first.rightFaction.factionSkill.sponsorAttackSpeed);
            Assert.AreEqual(JsonUtility.ToJson(new SkullParameters()),
                JsonUtility.ToJson(first.leftFaction.roster[3].skullSettings.values));
            Assert.AreEqual(JsonUtility.ToJson(new BloodKnightParameters()),
                JsonUtility.ToJson(first.rightFaction.roster[3].bloodKnightSettings.values));
        }

        [Test]
        public void SavingATunedMatchOwnsTheNewRosterWithoutEditingItsSource()
        {
            var source = AssetDatabase.LoadAssetAtPath<MatchSetupSO>(EpisodeAssets.Root + "/EP03/MatchSetup_EP03.asset");
            var original = source.leftFaction.roster[1];
            var rules = (InvitationSkillSO)source.leftFaction.factionSkill;
            string beforeUnit = JsonUtility.ToJson(original);
            string beforeRelic = JsonUtility.ToJson(original.summon);
            string beforeRules = JsonUtility.ToJson(rules);
            int number = 800000000 + (System.Guid.NewGuid().GetHashCode() & 0xFFFFFF);
            string folder = EpisodeAssets.Root + "/EP" + number;
            string guid = null;
            var host = new GameObject("EpisodeTuning");
            var controller = host.AddComponent<MatchController>();
            try
            {
                Assert.IsTrue(controller.StartMatch(source));
                var tuning = controller.Tuning;
                var page = tuning.Pages[1];
                page.Fields.Find(f => f.Label.StartsWith("解锁时间")).Draft = "30";
                page.Fields.Find(f => f.Label.StartsWith("出兵消耗")).Draft = "7";
                foreach (var candidate in tuning.Pages)
                {
                    if (!candidate.Title.Contains(original.summon.displayName)) continue;
                    candidate.Fields.Find(f => f.Label == "基础生成数").Draft = "8";
                    candidate.Fields.Find(f => f.Label == "消灭所需命中").Draft = "4";
                }
                Assert.IsTrue(tuning.Apply(out string error), error);
                Assert.AreSame(source, controller.ActiveSetup);
                EpisodeAssets.Create(controller.PlayingSetup, number);
                guid = AssetDatabase.AssetPathToGUID(folder);
                controller.CleanupMatch();
                var saved = AssetDatabase.LoadAssetAtPath<MatchSetupSO>(folder + "/MatchSetup_EP" + number + ".asset");
                var unit = saved.leftFaction.roster[1];
                Assert.AreNotSame(original, unit);
                Assert.AreNotSame(original.summon, unit.summon);
                Assert.AreEqual(30f, unit.unlockAtSeconds);
                Assert.AreEqual(7, unit.plinkoBallCost);
                Assert.AreEqual(4f, unit.summon.maxHp);
                Assert.AreEqual(8, ((InvitationSkillSO)saved.leftFaction.factionSkill).baseRelics[1]);
                Assert.AreEqual(beforeUnit, JsonUtility.ToJson(original));
                Assert.AreEqual(beforeRelic, JsonUtility.ToJson(original.summon));
                Assert.AreEqual(beforeRules, JsonUtility.ToJson(rules));
            }
            finally
            {
                Object.DestroyImmediate(host);
                if (!string.IsNullOrEmpty(guid) && AssetDatabase.AssetPathToGUID(folder) == guid)
                    AssetDatabase.DeleteAsset(folder);
            }
        }

        [Test]
        public void NewEpisodeOwnsBothSidesAndUsesLocalBossValues()
        {
            int number = 800000000 + (System.Guid.NewGuid().GetHashCode() & 0xFFFFFF);
            var saved = EpisodeAssets.Create(first, number);
            var folder = EpisodeAssets.Root + "/EP" + number;
            string guid = AssetDatabase.AssetPathToGUID(folder);
            try
            {
                Assert.AreNotSame(first.plinkoConfig, saved.plinkoConfig);
                var right = saved.rightFaction;
                var knight = right.roster[3];
                var skull = saved.leftFaction.roster[3];
                var original = first.rightFaction.roster[3];
                Assert.AreNotSame(first.rightFaction.factionSkill.sponsorDrone, right.factionSkill.sponsorDrone);
                Assert.AreNotSame(original.summon, knight.summon);
                Assert.AreNotSame(original.summon.spineAnimationMap, knight.summon.spineAnimationMap);
                Assert.AreNotSame(original.bloodKnightSettings, knight.bloodKnightSettings);
                Assert.AreNotSame(first.leftFaction.roster[3].skullSettings, skull.skullSettings);
                var settings = knight.bloodKnightSettings.values;
                settings.reviveDelay = .2f;
                settings.protectionSeconds = .4f;
                settings.secondDamage = 415f;
                settings.secondRange = 4.5f;
                skull.skullSettings.values.grenadeRange = 9.5f;
                Assert.AreEqual(9.5f, new BattleUnitState(1, FactionSide.Left, skull, 0f, 0f, .2f).Reach);
                using (var sim = new BattleSimulation(saved, new MatchEventBus(), new DeterministicRng(25)))
                {
                    sim.EnqueueSpawn(FactionSide.Right, knight);
                    sim.Tick(.02f);
                    var unit = sim.Units[0];
                    unit.ApplyDamage(unit.MaxHp);
                    for (int i = 0; i < 12; ++i) sim.Tick(.02f);
                    Assert.IsTrue(unit.SecondForm && unit.IsInvincible);
                    Assert.AreEqual(415f, unit.Power);
                    Assert.AreEqual(4.5f, unit.Reach);
                    for (int i = 0; i < 22; ++i) sim.Tick(.02f);
                    Assert.IsFalse(unit.IsInvincible);
                }
                Assert.AreEqual(280f, original.bloodKnightSettings.values.secondDamage);
                Assert.AreEqual(8f, first.leftFaction.roster[3].skullSettings.values.grenadeRange);
            }
            finally
            {
                if (!string.IsNullOrEmpty(guid) && AssetDatabase.AssetPathToGUID(folder) == guid)
                    AssetDatabase.DeleteAsset(folder);
            }
        }
    }
}
