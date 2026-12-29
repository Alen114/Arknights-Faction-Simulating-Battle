using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;
using ArknightsPlinko.Plinko;
using ArknightsPlinko.UI;
using ArknightsPlinko.Visual;

namespace ArknightsPlinko.Tests.PlayMode
{
    public class FullMatchEndToEndPlayModeTests
    {
        private readonly List<Object> _cleanup = new List<Object>();
        private MatchController _activeController;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_activeController != null)
            {
                _activeController.CleanupMatch();
                _activeController = null;
            }

            TimeScaleController.ResetGlobalTime();
            for (int i = 0; i < _cleanup.Count; i++)
            {
                if (_cleanup[i] != null)
                {
                    Object.Destroy(_cleanup[i]);
                }
            }
            _cleanup.Clear();
            yield return null;
        }

        [UnityTest]
        public IEnumerator AutomatedFullMatchAt4x_ReachesVictoryCleanlyAndRestarts()
        {
            MatchSetupSO setup = CreateFastDemoSetup();
            Assert.IsTrue(
                MatchValidator.Validate(setup, out List<string> errors),
                "Demo MatchSetupSO must pass validation: " + string.Join("; ", errors));

            GameObject root = Track(new GameObject("E2EMatchRoot"));

            GameObject leftRigGo = Track(new GameObject("LeftRig"));
            leftRigGo.transform.position = new Vector3(-7.6f, 0f, 0f);
            FactionPlinkoRig leftRig = leftRigGo.AddComponent<FactionPlinkoRig>();

            GameObject rightRigGo = Track(new GameObject("RightRig"));
            rightRigGo.transform.position = new Vector3(7.6f, 0f, 0f);
            FactionPlinkoRig rightRig = rightRigGo.AddComponent<FactionPlinkoRig>();

            GameObject presenterGo = Track(new GameObject("BattlePresenter"));
            BattleScenePresenter presenter = presenterGo.AddComponent<BattleScenePresenter>();

            GameObject battleCamGo = Track(new GameObject("BattleCamera"));
            battleCamGo.transform.position = new Vector3(setup.laneLength * 0.5f, -11.0f, -10f);
            Camera battleCam = battleCamGo.AddComponent<Camera>();
            if (Object.FindObjectOfType<AudioListener>() == null) battleCamGo.AddComponent<AudioListener>();
            battleCam.orthographic = true;
            battleCam.orthographicSize = 4.0f;
            FrontlineCameraController camCtrl = battleCamGo.AddComponent<FrontlineCameraController>();

            MatchController controller = root.AddComponent<MatchController>();
            _activeController = controller;
            controller.ConfigureReferences(setup, leftRig, rightRig, presenter, battleCam, camCtrl, null, null, null);

            Assert.IsTrue(controller.StartMatch(setup), "Valid MatchSetupSO must start cleanly.");
            Assert.AreEqual(MatchPhase.Running, controller.Phase);
            Assert.IsNotNull(controller.EventBus);
            Assert.IsNotNull(controller.Simulation);

            int spawnedUnitsCount = 0;
            int matchEndedCount = 0;
            FactionSide eventWinner = FactionSide.Right;
            controller.EventBus.Subscribe<UnitSpawnedEvent>(_ => spawnedUnitsCount++);
            controller.EventBus.Subscribe<MatchEndedEvent>(evt =>
            {
                matchEndedCount++;
                eventWinner = evt.Winner;
            });

            controller.SetTimeScale(4f);
            Assert.AreEqual(4f, Time.timeScale, 0.001f);
            Assert.AreEqual(TimeScaleController.BaseFixedDeltaTime, Time.fixedDeltaTime, 0.0001f);

            const float realTimeout = 25f;
            float elapsedReal = 0f;
            while (controller.Phase == MatchPhase.Running && elapsedReal < realTimeout)
            {
                elapsedReal += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.AreEqual(MatchPhase.Ended, controller.Phase, "Full match at 4x must reach victory within timeout.");
            Assert.AreEqual(1, matchEndedCount, "MatchEndedEvent must fire exactly once.");
            Assert.Greater(spawnedUnitsCount, 0, "Plinko rigs must drive unit spawns into BattleSimulation.");
            Assert.IsTrue(controller.Simulation.IsEnded, "BattleSimulation must report IsEnded == true.");
            Assert.IsTrue(controller.Simulation.Winner.HasValue, "BattleSimulation must report a winning side.");
            Assert.AreEqual(eventWinner, controller.Simulation.Winner.Value, "Winner in event and simulation must match.");
            Assert.IsTrue(
                controller.Simulation.LeftBase.CurrentHp <= 0f || controller.Simulation.RightBase.CurrentHp <= 0f,
                "At least one base tower must reach 0 HP at match end.");

            // Verify clean RestartMatch resets bases, simulation, visuals, Plinko pools, and timeScale
            controller.RestartMatch();
            Assert.AreEqual(MatchPhase.Running, controller.Phase, "RestartMatch must re-enter Running phase.");
            Assert.IsNotNull(controller.Simulation);
            Assert.IsFalse(controller.Simulation.IsEnded, "Restarted simulation must not be ended.");
            Assert.IsFalse(controller.Simulation.Winner.HasValue, "Restarted simulation must clear winner.");
            Assert.AreEqual(setup.leftFaction.baseMaxHp, controller.Simulation.LeftBase.CurrentHp, 0.001f);
            Assert.AreEqual(setup.rightFaction.baseMaxHp, controller.Simulation.RightBase.CurrentHp, 0.001f);
            Assert.AreEqual(0, controller.Simulation.Units.Count, "RestartMatch must clear active units.");
            Assert.AreEqual(0, controller.Simulation.Projectiles.Count, "RestartMatch must clear active projectiles.");
            Assert.AreEqual(0, presenter.ActiveUnitViewCount, "RestartMatch must clear battle unit visuals.");
            Assert.AreEqual(0, presenter.ActiveProjectileViewCount, "RestartMatch must clear projectile visuals.");
            Assert.AreEqual(0, leftRig.ActiveBallCount, "RestartMatch must recycle all left Plinko balls.");
            Assert.AreEqual(0, rightRig.ActiveBallCount, "RestartMatch must recycle all right Plinko balls.");
            Assert.AreEqual(1f, Time.timeScale, 0.001f, "RestartMatch must reset Time.timeScale to 1x.");

            // Confirm the restarted match ticks cleanly without throwing exceptions
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.AreEqual(MatchPhase.Running, controller.Phase);
        }

        private MatchSetupSO CreateFastDemoSetup()
        {
            MatchSetupSO setup = Track(ScriptableObject.CreateInstance<MatchSetupSO>());
            setup.laneLength = 16f;
            setup.maxUnitsPerSide = 60;
            setup.useFixedSeed = true;
            setup.randomSeed = 20261219;

            PlinkoBoardConfigSO plinko = Track(ScriptableObject.CreateInstance<PlinkoBoardConfigSO>());
            plinko.upperSupplyInterval = 0.4f;
            plinko.upperInitialSupply = 8;
            plinko.lowerLaunchInterval = 0.15f;
            setup.plinkoConfig = plinko;

            setup.leftFaction = CreateDemoFaction("left_demo", "游击纵队(演示)", new Color(0.55f, 0.72f, 0.32f, 1f), 400f, 1.35f);
            setup.rightFaction = CreateDemoFaction("right_demo", "战术佣兵(演示)", new Color(0.92f, 0.62f, 0.22f, 1f), 320f, 1.0f);
            return setup;
        }

        private FactionDefinitionSO CreateDemoFaction(string id, string name, Color col, float baseHp, float powerScale)
        {
            FactionDefinitionSO f = Track(ScriptableObject.CreateInstance<FactionDefinitionSO>());
            f.factionId = id;
            f.factionName = name;
            f.themeColor = col;
            f.baseMaxHp = baseHp;
            f.factionSkill = Track(ScriptableObject.CreateInstance<StatBuffFactionSkillSO>());
            f.roster = new UnitDefinitionSO[4];

            for (int i = 0; i < 4; i++)
            {
                UnitDefinitionSO u = Track(ScriptableObject.CreateInstance<UnitDefinitionSO>());
                u.unitId = id + "_t" + (i + 1);
                u.displayName = u.unitId;
                u.tier = i + 1;
                u.archetype = (UnitArchetype)i;
                u.plinkoBallCost = i < 2 ? 1 : 2;
                u.unlockAtSeconds = i < 2 ? 0f : 3f;
                u.maxHp = 120f * (i + 1) * powerScale;
                u.initialShield = i == 2 ? 80f : 0f;
                u.attackDamage = 35f * (i + 1) * powerScale;
                u.attackInterval = 1.2f;
                u.attackWindupRatio = 0.4f;
                u.attackRange = i == 1 ? 5.5f : 1.8f;
                u.maxTargets = i >= 2 ? 3 : 1;
                u.moveSpeed = 3.2f;
                u.knockbackForce = i >= 2 ? 0.35f : 0.15f;
                u.knockbackResist = i >= 2 ? 0.6f : 0f;
                u.projectileSpeed = i == 1 ? 12f : 0f;
                u.visualScale = 1.0f;
                u.placeholderColor = col;
                f.roster[i] = u;
            }

            return f;
        }

        private T Track<T>(T obj) where T : Object
        {
            _cleanup.Add(obj);
            return obj;
        }
    }
}
