using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using ArknightsPlinko.Battle;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;
using ArknightsPlinko.UI;

namespace ArknightsPlinko.Tests.EditMode
{
    public class CameraAndTacticalMapTests
    {
        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            TimeScaleController.ResetGlobalTime();
            for (int i = 0; i < _created.Count; i++)
            {
                if (_created[i] != null)
                {
                    Object.DestroyImmediate(_created[i]);
                }
            }
            _created.Clear();
        }

        [Test]
        public void ComputeClampedFrontlineX_TracksMidpointOfFrontmostUnitsAndClampsBounds()
        {
            UnitDefinitionSO def = Track(ScriptableObject.CreateInstance<UnitDefinitionSO>());
            def.maxHp = 100f;
            def.attackInterval = 2f;

            List<BattleUnitState> units = new List<BattleUnitState>
            {
                new BattleUnitState(1, FactionSide.Left, def, 10f, 0f, 0.5f),
                new BattleUnitState(2, FactionSide.Left, def, 18f, 0f, 0.5f),
                new BattleUnitState(3, FactionSide.Right, def, 26f, 0f, 0.5f),
                new BattleUnitState(4, FactionSide.Right, def, 34f, 0f, 0.5f)
            };

            // Frontmost left = 18, frontmost right = 26 -> midpoint = 22
            float mid = FrontlineCameraController.ComputeClampedFrontlineX(units, 40f, 8f);
            Assert.AreEqual(22f, mid, 0.001f);

            // Push both units near left edge -> clamped to halfViewWidth (8)
            List<BattleUnitState> edgeUnits = new List<BattleUnitState>
            {
                new BattleUnitState(5, FactionSide.Left, def, 1f, 0f, 0.5f),
                new BattleUnitState(6, FactionSide.Right, def, 2f, 0f, 0.5f)
            };
            float clamped = FrontlineCameraController.ComputeClampedFrontlineX(edgeUnits, 40f, 8f);
            Assert.AreEqual(8f, clamped, 0.001f);
        }

        [Test]
        public void ComputeClampedFrontlineX_HandlesEmptyDeadUnitsSingleSideAndWideViewport()
        {
            UnitDefinitionSO def = Track(ScriptableObject.CreateInstance<UnitDefinitionSO>());
            def.maxHp = 100f;
            def.attackInterval = 2f;

            // Empty -> lane midpoint
            Assert.AreEqual(20f, FrontlineCameraController.ComputeClampedFrontlineX(null, 40f, 8f), 0.001f);
            Assert.AreEqual(20f, FrontlineCameraController.ComputeClampedFrontlineX(new List<BattleUnitState>(), 40f, 8f), 0.001f);

            // Dead units are ignored
            BattleUnitState deadLeft = new BattleUnitState(1, FactionSide.Left, def, 38f, 0f, 0.5f);
            deadLeft.ApplyDamage(1000f);
            BattleUnitState aliveLeft = new BattleUnitState(2, FactionSide.Left, def, 12f, 0f, 0.5f);
            List<BattleUnitState> mixed = new List<BattleUnitState> { deadLeft, aliveLeft };
            // No imaginary opponent at the empty tower.
            Assert.AreEqual(12f, FrontlineCameraController.ComputeClampedFrontlineX(mixed, 40f, 8f), 0.001f);
            var right = new BattleUnitState(5, FactionSide.Right, def, 31f, 0f, .5f);
            Assert.AreEqual(31f, FrontlineCameraController.ComputeClampedFrontlineX(new[] { right }, 40f, 8f), .001f);
            var fronts = new[] { aliveLeft, right };
            float nearLeft = FrontlineCameraController.ComputeClampedFrontlineX(fronts, 40f, 8f, currentX: 12f);
            float nearRight = FrontlineCameraController.ComputeClampedFrontlineX(fronts, 40f, 8f, currentX: 31f);
            Assert.Less(Mathf.Abs(nearLeft - aliveLeft.X), 7f);
            Assert.Less(Mathf.Abs(nearRight - right.X), 7f);

            var droneDef = Track(ScriptableObject.CreateInstance<UnitDefinitionSO>());
            droneDef.ability = UnitAbility.SponsorDrone;
            var drone = new BattleUnitState(6, FactionSide.Right, droneDef, 27f, 0f, .5f);
            mixed.Add(drone);
            Assert.AreEqual(12f, FrontlineCameraController.ComputeClampedFrontlineX(mixed, 40f, 8f), .001f);
            aliveLeft.ApplyDamage(1000f);
            Assert.AreEqual(27f, FrontlineCameraController.ComputeClampedFrontlineX(mixed, 40f, 8f), .001f);

            // Right edge clamp
            List<BattleUnitState> rightEdge = new List<BattleUnitState>
            {
                new BattleUnitState(3, FactionSide.Left, def, 38f, 0f, 0.5f),
                new BattleUnitState(4, FactionSide.Right, def, 39f, 0f, 0.5f)
            };
            Assert.AreEqual(32f, FrontlineCameraController.ComputeClampedFrontlineX(rightEdge, 40f, 8f), 0.001f);

            // Viewport wider than lane -> stays centered
            Assert.AreEqual(20f, FrontlineCameraController.ComputeClampedFrontlineX(rightEdge, 40f, 25f), 0.001f);
        }

        [Test]
        public void TacticalMap_ComputeViewportNormalizedRange_ReturnsClampedZeroToOneSpan()
        {
            Vector2 range = TacticalMapUI.ComputeViewportNormalizedRange(20f, 8f, 40f);
            Assert.AreEqual(0.3f, range.x, 0.001f);
            Assert.AreEqual(0.7f, range.y, 0.001f);

            Vector2 leftClamped = TacticalMapUI.ComputeViewportNormalizedRange(2f, 8f, 40f);
            Assert.AreEqual(0f, leftClamped.x, 0.001f);
            Assert.AreEqual(0.25f, leftClamped.y, 0.001f);

            Vector2 rightClamped = TacticalMapUI.ComputeViewportNormalizedRange(38f, 8f, 40f);
            Assert.AreEqual(0.75f, rightClamped.x, 0.001f);
            Assert.AreEqual(1f, rightClamped.y, 0.001f);
        }

        [Test]
        public void TacticalMap_InitializePreservesViewportFrameAcrossRefreshAndRestart()
        {
            GameObject mapGo = Track(new GameObject("TacticalMap", typeof(RectTransform)));
            RectTransform mapRt = mapGo.GetComponent<RectTransform>();

            GameObject frameGo = new GameObject("ViewportFrame", typeof(RectTransform));
            frameGo.transform.SetParent(mapGo.transform, false);
            RectTransform frameRt = frameGo.GetComponent<RectTransform>();

            TacticalMapUI mapUi = mapGo.AddComponent<TacticalMapUI>();
            mapUi.ConfigureReferences(mapRt, frameRt);
            mapUi.Initialize(Color.green, Color.yellow);

            MatchSetupSO setup = CreateValidSetup("left_a", "right_a");
            MatchEventBus bus = new MatchEventBus();
            BattleSimulation sim = new BattleSimulation(setup, bus, new DeterministicRng(7));
            sim.EnqueueSpawn(FactionSide.Left, setup.leftFaction.roster[0]);
            sim.EnqueueSpawn(FactionSide.Right, setup.rightFaction.roster[0]);
            sim.Tick(0.02f);

            GameObject camGo = Track(new GameObject("BattleCam"));
            Camera cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 4f;
            cam.aspect = 2f;
            camGo.transform.position = new Vector3(20f, 0f, -10f);

            mapUi.Refresh(sim, cam, 0f);
            Assert.AreSame(frameRt, mapUi.ViewportFrame);
            Assert.AreEqual(mapRt.childCount - 1, frameRt.GetSiblingIndex(), "ViewportFrame must stay on top of dots.");

            // Re-initializing (e.g. on match restart) must preserve ViewportFrame even if child 0 is now DotsContainer
            mapUi.Initialize(Color.cyan, Color.red);
            Assert.AreSame(frameRt, mapUi.ViewportFrame);
            Assert.AreEqual(mapRt.childCount - 1, frameRt.GetSiblingIndex());

            sim.Dispose();
        }

        [Test]
        public void MatchHudController_FormatSlotChargeLabel_FormatsLockedAndUnlockedStates()
        {
            Assert.AreEqual("LOCK 0%", MatchHudController.FormatSlotChargeLabel(0, 7, true, 0f));
            Assert.AreEqual("LOCK 65%", MatchHudController.FormatSlotChargeLabel(0, 7, true, 0.65f));
            Assert.AreEqual("3/7", MatchHudController.FormatSlotChargeLabel(3, 7, false, 1f));
        }

        [Test]
        public void MatchController_SelectFactionAndRestart_DestroysPreviousRuntimeSetupAndRestartsCleanly()
        {
            MatchSetupSO assetSetup = CreateValidSetup("left_a", "right_a");
            FactionDefinitionSO altFactionB = CreateValidFaction("alt_b", Color.blue);
            FactionDefinitionSO altFactionC = CreateValidFaction("alt_c", Color.red);

            GameObject ctrlGo = Track(new GameObject("MatchControllerTest"));
            MatchController controller = ctrlGo.AddComponent<MatchController>();
            controller.ConfigureReferences(assetSetup, null, null, null, null, null, null, null, null);

            Assert.IsTrue(controller.StartMatch(assetSetup));
            Assert.AreEqual(MatchPhase.Running, controller.Phase);
            Assert.AreSame(assetSetup, controller.ActiveSetup);

            controller.SelectFactionAndRestart(FactionSide.Left, altFactionB);
            MatchSetupSO firstClone = controller.ActiveSetup;
            Assert.IsNotNull(firstClone);
            Assert.AreNotSame(assetSetup, firstClone);
            Assert.AreSame(altFactionB, firstClone.leftFaction);
            Assert.AreSame(assetSetup.rightFaction, firstClone.rightFaction);

            // Restarting preserves the active cloned setup
            controller.RestartMatch();
            Assert.AreEqual(MatchPhase.Running, controller.Phase);
            Assert.AreSame(firstClone, controller.ActiveSetup);

            // Switching faction again creates a new clone and destroys the first clone cleanly
            controller.SelectFactionAndRestart(FactionSide.Right, altFactionC);
            MatchSetupSO secondClone = controller.ActiveSetup;
            Assert.IsNotNull(secondClone);
            Assert.AreNotSame(firstClone, secondClone);
            Assert.AreSame(altFactionB, secondClone.leftFaction);
            Assert.AreSame(altFactionC, secondClone.rightFaction);
            Assert.IsTrue(firstClone == null, "Previous runtime-cloned MatchSetupSO must be destroyed to prevent leaks.");

            // CleanupMatch (also invoked by OnDestroy) cleans up the latest runtime clone
            controller.CleanupMatch();
            Assert.AreEqual(MatchPhase.Setup, controller.Phase);
            Assert.IsTrue(secondClone == null, "Owned runtime MatchSetupSO must be destroyed on MatchController cleanup.");
            Assert.IsTrue(assetSetup != null, "Original asset MatchSetupSO must never be destroyed.");
        }

        [Test]
        public void MatchHudController_BindMirrorsRightFlagshipAvatarAndShowsNoTextOnEmergencyPurge()
        {
            GameObject hudGo = Track(new GameObject("HudMirrorTest"));
            MatchHudController hud = hudGo.AddComponent<MatchHudController>();

            GameObject leftAvatarGo = Track(new GameObject("LeftAvatar"));
            Image leftAvatar = leftAvatarGo.AddComponent<Image>();
            GameObject rightAvatarGo = Track(new GameObject("RightAvatar"));
            Image rightAvatar = rightAvatarGo.AddComponent<Image>();
            GameObject victoryRoot = Track(new GameObject("VictoryBanner"));

            hud.ConfigureReferences(null, null, null, null, null, null, null, null, victoryRoot, null);
            hud.ConfigureEnhancedReferences(null, null, null, null, leftAvatar, rightAvatar, null, null);

            MatchSetupSO setup = CreateValidSetup("left_sym", "right_sym");
            MatchEventBus bus = new MatchEventBus();
            hud.Bind(setup, bus);

            Assert.AreEqual(1f, leftAvatar.transform.localScale.x, 0.001f, "Left flagship avatar must remain unmirrored.");
            Assert.AreEqual(-1f, rightAvatar.transform.localScale.x, 0.001f, "Right flagship avatar must be horizontally mirrored for symmetry.");

            bus.Publish(new BaseEmergencyPurgeEvent(FactionSide.Right, 500f, 40f, 26f, 46f));
            Assert.IsFalse(victoryRoot.activeSelf, "500 HP emergency purge must NEVER show any text banner on screen.");
            hud.Unbind();
        }

        private MatchSetupSO CreateValidSetup(string leftId, string rightId)
        {
            MatchSetupSO setup = Track(ScriptableObject.CreateInstance<MatchSetupSO>());
            setup.laneLength = 40f;
            setup.maxUnitsPerSide = 60;
            setup.useFixedSeed = true;
            setup.randomSeed = 42;
            setup.plinkoConfig = Track(ScriptableObject.CreateInstance<PlinkoBoardConfigSO>());
            setup.leftFaction = CreateValidFaction(leftId, Color.green);
            setup.rightFaction = CreateValidFaction(rightId, Color.yellow);
            return setup;
        }

        private FactionDefinitionSO CreateValidFaction(string id, Color color)
        {
            FactionDefinitionSO faction = Track(ScriptableObject.CreateInstance<FactionDefinitionSO>());
            faction.factionId = id;
            faction.factionName = id;
            faction.themeColor = color;
            faction.baseMaxHp = 1000f;
            faction.factionSkill = Track(ScriptableObject.CreateInstance<StatBuffFactionSkillSO>());
            faction.roster = new UnitDefinitionSO[4];

            for (int i = 0; i < 4; i++)
            {
                UnitDefinitionSO unit = Track(ScriptableObject.CreateInstance<UnitDefinitionSO>());
                unit.unitId = id + "_t" + (i + 1);
                unit.displayName = unit.unitId;
                unit.tier = i + 1;
                unit.archetype = (UnitArchetype)i;
                unit.plinkoBallCost = i + 1;
                unit.unlockAtSeconds = i < 2 ? 0f : 60f;
                unit.maxHp = 200f;
                unit.attackDamage = 30f;
                unit.attackInterval = 2f;
                unit.attackRange = 2f;
                unit.maxTargets = 1;
                unit.moveSpeed = 1.5f;
                unit.visualScale = 1f;
                faction.roster[i] = unit;
            }

            return faction;
        }

        private T Track<T>(T obj) where T : Object
        {
            _created.Add(obj);
            return obj;
        }
    }
}
