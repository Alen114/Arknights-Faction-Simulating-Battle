using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;
using ArknightsPlinko.Plinko;
using ArknightsPlinko.UI;
using ArknightsPlinko.Visual;

namespace ArknightsPlinko.Editor
{
    public static class MvpSampleAssetsGenerator
    {
        private const string SoRoot = "Assets/_Project/ScriptableObjects";
        private const string ScenePath = "Assets/_Project/Scenes/ArenaMain.unity";
        private const string WhiteSquareSpritePath = "Assets/_Project/Art/Placeholders/WhiteSquare.png";
        private const float BattleLaneOriginX = 0f;
        private const float BattleLaneBaseY = -12f;

        // Verified 4x4 opaque white RGBA PNG (imported with 4 PPU => 1x1 world unit square sprite).
        private static readonly byte[] WhiteSquare4x4PngBytes =
        {
            0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
            0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
            0x00, 0x00, 0x00, 0x04, 0x00, 0x00, 0x00, 0x04,
            0x08, 0x06, 0x00, 0x00, 0x00, 0xA9, 0xF1, 0x9E,
            0x7E, 0x00, 0x00, 0x00, 0x0F, 0x49, 0x44, 0x41,
            0x54, 0x78, 0xDA, 0x63, 0xF8, 0x8F, 0x06, 0x18,
            0x48, 0x17, 0x00, 0x00, 0x78, 0x3C, 0x3F, 0xC1,
            0xE1, 0x95, 0x95, 0xEF, 0x00, 0x00, 0x00, 0x00,
            0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82
        };

        [MenuItem("Tools/Arknights Plinko/2. Generate Sample Assets & ArenaMain Scene")]
        public static void GenerateAll()
        {
            ProjectSettingsBootstrapper.ApplyProjectSettings();
            EnsureDirectories();

            Sprite whiteSquareSprite = EnsureWhiteSquareSpriteAsset();
            if (whiteSquareSprite == null)
            {
                Debug.LogError("[MvpSampleAssetsGenerator] 无法创建或加载占位白块精灵资产：" + WhiteSquareSpritePath + "，已中止生成场景。");
                return;
            }

            PlinkoBoardConfigSO plinkoConfig = CreateOrLoadAsset<PlinkoBoardConfigSO>(SoRoot + "/Plinko/PlinkoConfig_Default.asset");
            plinkoConfig.upperSupplyInterval = 1.6f;
            plinkoConfig.upperInitialSupply = 6;
            plinkoConfig.splitMultiplier = 2;
            plinkoConfig.upperPegRows = 3;
            plinkoConfig.upperPegCols = 8;
            plinkoConfig.upperLaunchSpeed = 7.5f;
            plinkoConfig.launcherSwingAngle = 16f;
            plinkoConfig.launcherSwingSpeed = 2.2f;
            plinkoConfig.lowerLaunchInterval = 0.25f;
            plinkoConfig.lowerPegRows = 2;
            plinkoConfig.lowerPegCols = 7;
            plinkoConfig.lowerLaunchSpeed = 7.8f;
            plinkoConfig.maxActiveBallsPerSide = 60;
            plinkoConfig.maxQueuedBallsPerSide = 80;
            plinkoConfig.ballBounciness = 0.55f;
            plinkoConfig.stuckVelocityThreshold = 0.15f;
            plinkoConfig.stuckDurationSeconds = 0.8f;
            plinkoConfig.ballMaxLifetimeSeconds = 12f;
            plinkoConfig.stuckNudgeImpulse = 1.6f;
            EditorUtility.SetDirty(plinkoConfig);

            StatBuffFactionSkillSO guerrillaSkill = CreateOrLoadAsset<StatBuffFactionSkillSO>(SoRoot + "/Skills/Skill_TacticalOrder.asset");
            guerrillaSkill.skillName = "战术命令";
            guerrillaSkill.ballsRequired = 10;
            guerrillaSkill.stackPercentPerBall = 2f;
            guerrillaSkill.baseDurationSeconds = 5f;
            guerrillaSkill.baseAttackBonusPercent = 20f;
            guerrillaSkill.stackToAttackRatio = 0.5f;
            guerrillaSkill.stackToDurationRatio = 1.0f;
            guerrillaSkill.moveSpeedBonusPercent = 15f;
            EditorUtility.SetDirty(guerrillaSkill);

            StatBuffFactionSkillSO mercSkill = CreateOrLoadAsset<StatBuffFactionSkillSO>(SoRoot + "/Skills/Skill_DroneSupport.asset");
            mercSkill.skillName = "协同支援";
            mercSkill.ballsRequired = 10;
            mercSkill.stackPercentPerBall = 2.5f;
            mercSkill.baseDurationSeconds = 5f;
            mercSkill.baseAttackBonusPercent = 18f;
            mercSkill.stackToAttackRatio = 0.55f;
            mercSkill.stackToDurationRatio = 0.9f;
            mercSkill.moveSpeedBonusPercent = 15f;
            EditorUtility.SetDirty(mercSkill);

            Color olive = new Color(0.56f, 0.72f, 0.30f, 1f);
            Color oliveBright = new Color(0.66f, 0.82f, 0.38f, 1f);
            Color oliveDark = new Color(0.45f, 0.59f, 0.24f, 1f);
            Color patriotCrimson = new Color(0.75f, 0.22f, 0.22f, 1f);

            Color amber = new Color(0.95f, 0.62f, 0.20f, 1f);
            Color amberBright = new Color(1.00f, 0.72f, 0.30f, 1f);
            Color amberDark = new Color(0.78f, 0.50f, 0.16f, 1f);
            Color commanderOrange = new Color(0.95f, 0.45f, 0.15f, 1f);

            FactionDefinitionSO guerrillas = CreateFaction(
                "Faction_Guerrillas_Placeholder.asset",
                "guerrillas", "游击纵队", olive, 2500f, guerrillaSkill,
                new[]
                {
                    CreateUnit("guerrilla_warrior", "游击队战士", 1, UnitArchetype.Melee, 1, 0f, 220f, 0f, 35f, 2.0f, 1.5f, 3, 1.6f, 0.2f, 0.1f, 0f, 1.0f, olive),
                    CreateUnit("guerrilla_sniper", "游击队狙击手", 2, UnitArchetype.Ranged, 1, 0f, 125f, 0f, 40f, 2.8f, 7.7f, 1, 1.1f, 0.1f, 0f, 14f, 0.95f, oliveBright),
                    CreateUnit("guerrilla_shield", "游击队盾卫", 3, UnitArchetype.ShieldTank, 7, 120f, 2500f, 500f, 120f, 3.0f, 1.8f, 5, 1.6f, 0.45f, 0.7f, 0f, 1.25f, oliveDark),
                    CreateUnit("guerrilla_patriot", "爱国者(占位)", 4, UnitArchetype.Boss, 15, 180f, 4000f, 0f, 280f, 2.5f, 2.2f, 5, 2.0f, 0.85f, 0.9f, 0f, 1.55f, patriotCrimson)
                });

            FactionDefinitionSO mercenaries = CreateFaction(
                "Faction_Mercenaries_Placeholder.asset",
                "mercenaries", "战术佣兵", amber, 2500f, mercSkill,
                new[]
                {
                    CreateUnit("merc_hound", "战术猎犬", 1, UnitArchetype.Melee, 1, 0f, 180f, 0f, 32f, 1.5f, 1.3f, 1, 2.4f, 0.15f, 0f, 0f, 0.85f, amber),
                    CreateUnit("merc_crossbow", "战术弩手", 2, UnitArchetype.Ranged, 2, 0f, 170f, 0f, 48f, 2.5f, 7.5f, 1, 1.2f, 0.15f, 0f, 14f, 0.95f, amberBright),
                    CreateUnit("merc_defender", "战术防御者", 3, UnitArchetype.ShieldTank, 8, 120f, 2600f, 600f, 110f, 3.0f, 1.8f, 4, 1.4f, 0.4f, 0.75f, 0f, 1.25f, amberDark),
                    CreateUnit("merc_commander", "佣兵统领(占位)", 4, UnitArchetype.Boss, 15, 180f, 3900f, 200f, 270f, 2.4f, 2.3f, 5, 1.9f, 0.8f, 0.85f, 0f, 1.55f, commanderOrange)
                });

            MatchSetupSO matchSetup = CreateOrLoadAsset<MatchSetupSO>(SoRoot + "/Matches/MatchSetup_Default.asset");
            matchSetup.leftFaction = guerrillas;
            matchSetup.rightFaction = mercenaries;
            matchSetup.plinkoConfig = plinkoConfig;
            matchSetup.laneLength = 40f;
            matchSetup.maxUnitsPerSide = 120;
            matchSetup.useFixedSeed = false;
            matchSetup.randomSeed = 20261219;
            EditorUtility.SetDirty(matchSetup);

            AssetDatabase.SaveAssets();

            if (!MatchValidator.Validate(matchSetup, out List<string> errors))
            {
                Debug.LogError("[MvpSampleAssetsGenerator] 生成的 MatchSetup_Default 校验失败，已中止构建场景：\n- " + string.Join("\n- ", errors));
                return;
            }

            if (BuildArenaScene(matchSetup, whiteSquareSprite))
            {
                Debug.Log("[MvpSampleAssetsGenerator] 已生成 2 套占位阵营资产并构建可运行场景：" + ScenePath);
            }
        }

        private static bool BuildArenaScene(MatchSetupSO matchSetup, Sprite whiteSquareSprite)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Plinko Camera (Upper Half: Y 0.50..1.00, Layers 8..11)
            GameObject plinkoCamGo = new GameObject("PlinkoCamera");
            Camera plinkoCam = plinkoCamGo.AddComponent<Camera>();
            plinkoCam.orthographic = true;
            plinkoCam.orthographicSize = 4.2f;
            plinkoCam.rect = new Rect(0f, 0.50f, 1f, 0.50f);
            plinkoCam.depth = 0f;
            plinkoCam.clearFlags = CameraClearFlags.SolidColor;
            plinkoCam.backgroundColor = new Color(0.11f, 0.13f, 0.16f, 1f);
            plinkoCam.cullingMask =
                (1 << ProjectSettingsBootstrapper.LayerPlinkoBoardLeft)
                | (1 << ProjectSettingsBootstrapper.LayerPlinkoBallLeft)
                | (1 << ProjectSettingsBootstrapper.LayerPlinkoBoardRight)
                | (1 << ProjectSettingsBootstrapper.LayerPlinkoBallRight);
            plinkoCamGo.transform.position = new Vector3(0f, 0.2f, -10f);

            // 2. Battle Camera (Lower Half: Y 0.00..0.50, Layers 12..14) + FrontlineCameraController
            GameObject battleCamGo = new GameObject("BattleCamera");
            battleCamGo.tag = "MainCamera";
            Camera battleCam = battleCamGo.AddComponent<Camera>();
            battleCam.orthographic = true;
            battleCam.orthographicSize = 4.0f;
            battleCam.rect = new Rect(0f, 0.00f, 1f, 0.50f);
            battleCam.depth = 1f;
            battleCam.clearFlags = CameraClearFlags.SolidColor;
            battleCam.backgroundColor = new Color(0.86f, 0.88f, 0.90f, 1f);
            battleCam.cullingMask =
                (1 << ProjectSettingsBootstrapper.LayerBattleBackground)
                | (1 << ProjectSettingsBootstrapper.LayerBattleUnit)
                | (1 << ProjectSettingsBootstrapper.LayerBattleVfx);
            battleCamGo.transform.position = new Vector3(BattleLaneOriginX + matchSetup.laneLength * 0.5f, BattleLaneBaseY + 1.0f, -10f);
            battleCamGo.AddComponent<AudioListener>();
            FrontlineCameraController camCtrl = battleCamGo.AddComponent<FrontlineCameraController>();

            // 3. Chernobog-style Battle Lane Floor Strip & Tile Markers (Layer 12: BattleBackground)
            BuildBattleLaneEnvironment(matchSetup.laneLength, BattleLaneOriginX, BattleLaneBaseY, whiteSquareSprite);

            // 4. Plinko Rigs (Left & Right separated in upper world)
            GameObject leftRigGo = new GameObject("LeftPlinkoRig");
            leftRigGo.transform.position = new Vector3(-7.6f, 0f, 0f);
            FactionPlinkoRig leftRig = leftRigGo.AddComponent<FactionPlinkoRig>();

            GameObject rightRigGo = new GameObject("RightPlinkoRig");
            rightRigGo.transform.position = new Vector3(7.6f, 0f, 0f);
            FactionPlinkoRig rightRig = rightRigGo.AddComponent<FactionPlinkoRig>();

            // 5. Battle Presenter & Floating Damage Popups
            GameObject presenterGo = new GameObject("BattleScenePresenter");
            BattleScenePresenter presenter = presenterGo.AddComponent<BattleScenePresenter>();

            GameObject popupGo = new GameObject("FloatingDamageTextPool");
            FloatingDamageTextPool popups = popupGo.AddComponent<FloatingDamageTextPool>();

            // 6. Overlay HUD Canvas (1920x1080 ScaleWithScreenSize)
            GameObject canvasGo = new GameObject("HudCanvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // Upper-center VS Header (fits inside the center gap between Left/Right Plinko rigs)
            TextMeshProUGUI leftTitle = CreateHudText(canvasGo.transform, "LeftTitle", new Vector2(0.415f, 0.89f), new Vector2(210f, 44f), 26f, TextAlignmentOptions.Center);
            TextMeshProUGUI vsBadge = CreateHudText(canvasGo.transform, "VsBadge", new Vector2(0.50f, 0.89f), new Vector2(88f, 44f), 32f, TextAlignmentOptions.Center);
            vsBadge.text = "VS";
            TextMeshProUGUI rightTitle = CreateHudText(canvasGo.transform, "RightTitle", new Vector2(0.585f, 0.89f), new Vector2(210f, 44f), 26f, TextAlignmentOptions.Center);

            // Mid-screen Dark Status Strip (high-contrast backdrop over light-gray BattleBackground)
            GameObject statusStripGo = new GameObject("BattleStatusStrip");
            statusStripGo.transform.SetParent(canvasGo.transform, false);
            Image statusStripBg = statusStripGo.AddComponent<Image>();
            statusStripBg.color = new Color(0.08f, 0.10f, 0.13f, 0.86f);
            statusStripBg.raycastTarget = false;
            RectTransform statusStripRt = statusStripBg.rectTransform;
            statusStripRt.anchorMin = new Vector2(0f, 0.445f);
            statusStripRt.anchorMax = new Vector2(1f, 0.502f);
            statusStripRt.offsetMin = Vector2.zero;
            statusStripRt.offsetMax = Vector2.zero;

            TextMeshProUGUI leftHp = CreateHudText(statusStripGo.transform, "LeftBaseHp", new Vector2(0.075f, 0.5f), new Vector2(220f, 52f), 40f, TextAlignmentOptions.Left);
            TextMeshProUGUI leftSkill = CreateHudText(statusStripGo.transform, "LeftSkillText", new Vector2(0.28f, 0.5f), new Vector2(480f, 38f), 21f, TextAlignmentOptions.Left);
            TextMeshProUGUI rightSkill = CreateHudText(statusStripGo.transform, "RightSkillText", new Vector2(0.72f, 0.5f), new Vector2(480f, 38f), 21f, TextAlignmentOptions.Right);
            TextMeshProUGUI rightHp = CreateHudText(statusStripGo.transform, "RightBaseHp", new Vector2(0.925f, 0.5f), new Vector2(220f, 52f), 40f, TextAlignmentOptions.Right);

            // Tactical Map Panel + ViewportFrame
            GameObject mapGo = new GameObject("TacticalMap");
            mapGo.transform.SetParent(canvasGo.transform, false);
            Image mapBg = mapGo.AddComponent<Image>();
            mapBg.color = new Color(0.08f, 0.10f, 0.12f, 0.88f);
            mapBg.raycastTarget = false;
            RectTransform mapRt = mapBg.rectTransform;
            mapRt.anchorMin = new Vector2(0.36f, 0.55f);
            mapRt.anchorMax = new Vector2(0.64f, 0.67f);
            mapRt.offsetMin = Vector2.zero;
            mapRt.offsetMax = Vector2.zero;

            GameObject vpGo = new GameObject("ViewportFrame");
            vpGo.transform.SetParent(mapGo.transform, false);
            Image vpImg = vpGo.AddComponent<Image>();
            vpImg.color = new Color(1f, 1f, 1f, 0.22f);
            vpImg.raycastTarget = false;
            RectTransform vpRt = vpImg.rectTransform;
            vpRt.anchorMin = new Vector2(0.25f, 0f);
            vpRt.anchorMax = new Vector2(0.75f, 1f);
            vpRt.offsetMin = Vector2.zero;
            vpRt.offsetMax = Vector2.zero;

            TacticalMapUI mapUi = mapGo.AddComponent<TacticalMapUI>();
            mapUi.ConfigureReferences(mapRt, vpRt);

            // 4 + 4 Lower Plinko Slot Charge / Lock Labels aligned under physical slots
            TextMeshProUGUI[] leftSlots = new TextMeshProUGUI[4];
            TextMeshProUGUI[] rightSlots = new TextMeshProUGUI[4];
            for (int i = 0; i < 4; i++)
            {
                // Left slots: inner Tier 1 (i=0) at x=0.328 to outer Tier 4 (i=3) at x=0.163
                float lx = 0.328f - i * 0.055f;
                leftSlots[i] = CreateHudText(canvasGo.transform, "LeftSlot_" + (i + 1), new Vector2(lx, 0.545f), new Vector2(102f, 26f), 17f, TextAlignmentOptions.Center);
                // Right slots: inner Tier 1 (i=0) at x=0.672 to outer Tier 4 (i=3) at x=0.837
                float rx = 0.672f + i * 0.055f;
                rightSlots[i] = CreateHudText(canvasGo.transform, "RightSlot_" + (i + 1), new Vector2(rx, 0.545f), new Vector2(102f, 26f), 17f, TextAlignmentOptions.Center);
            }

            // Victory Banner (hidden until match ends)
            GameObject victoryRoot = new GameObject("VictoryBanner");
            victoryRoot.transform.SetParent(canvasGo.transform, false);
            Image vicBg = victoryRoot.AddComponent<Image>();
            vicBg.color = new Color(0.05f, 0.06f, 0.08f, 0.78f);
            vicBg.raycastTarget = false;
            vicBg.rectTransform.anchorMin = new Vector2(0.25f, 0.20f);
            vicBg.rectTransform.anchorMax = new Vector2(0.75f, 0.33f);
            vicBg.rectTransform.offsetMin = Vector2.zero;
            vicBg.rectTransform.offsetMax = Vector2.zero;
            TextMeshProUGUI victoryText = CreateHudText(victoryRoot.transform, "VictoryText", new Vector2(0.5f, 0.5f), new Vector2(860f, 92f), 54f, TextAlignmentOptions.Center);
            victoryRoot.SetActive(false);

            MatchHudController hudCtrl = canvasGo.AddComponent<MatchHudController>();
            hudCtrl.ConfigureReferences(leftTitle, rightTitle, leftHp, rightHp, leftSkill, rightSkill, leftSlots, rightSlots, victoryRoot, victoryText);

            // 7. MatchController
            GameObject ctrlGo = new GameObject("MatchController");
            MatchController matchCtrl = ctrlGo.AddComponent<MatchController>();
            matchCtrl.ConfigureReferences(matchSetup, leftRig, rightRig, presenter, battleCam, camCtrl, mapUi, popups, hudCtrl);

            // 8. Debug Control Bar (press H to toggle visibility for clean recording)
            BuildDebugBar(canvasGo.transform, matchCtrl, matchSetup);

            // 9. EventSystem for UI interaction
            GameObject esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<StandaloneInputModule>();

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                Debug.LogError("[MvpSampleAssetsGenerator] 保存场景失败：" + ScenePath);
                return false;
            }

            return true;
        }

        private static void BuildBattleLaneEnvironment(float laneLength, float originX, float baseY, Sprite whiteSquareSprite)
        {
            const int bgLayer = ProjectSettingsBootstrapper.LayerBattleBackground;
            GameObject envRoot = new GameObject("BattleLaneEnvironment");
            envRoot.layer = bgLayer;

            float centerX = originX + laneLength * 0.5f;
            float extendedWidth = laneLength + 6f;

            // Main Chernobog concrete lane surface
            CreateBackgroundRect(
                envRoot.transform, "LaneFloorStrip",
                new Vector3(centerX, baseY, 0f),
                new Vector3(extendedWidth, 2.4f, 1f),
                new Color(0.76f, 0.79f, 0.82f, 1f),
                -30, bgLayer, whiteSquareSprite);

            // Upper & lower industrial concrete curbs framing the walkable lane
            CreateBackgroundRect(
                envRoot.transform, "LaneCurbTop",
                new Vector3(centerX, baseY + 1.26f, 0f),
                new Vector3(extendedWidth, 0.16f, 1f),
                new Color(0.32f, 0.36f, 0.40f, 1f),
                -25, bgLayer, whiteSquareSprite);

            CreateBackgroundRect(
                envRoot.transform, "LaneCurbBottom",
                new Vector3(centerX, baseY - 1.26f, 0f),
                new Vector3(extendedWidth, 0.18f, 1f),
                new Color(0.36f, 0.40f, 0.44f, 1f),
                -25, bgLayer, whiteSquareSprite);

            // Subtle upper backdrop apron behind the parapet
            CreateBackgroundRect(
                envRoot.transform, "LaneBackdropBand",
                new Vector3(centerX, baseY + 2.35f, 0f),
                new Vector3(extendedWidth, 2.0f, 1f),
                new Color(0.81f, 0.84f, 0.87f, 1f),
                -35, bgLayer, whiteSquareSprite);

            // Repeating 2-unit Chernobog floor tiles along x = 0..laneLength
            int tileCount = Mathf.Max(1, Mathf.RoundToInt(laneLength / 2f));
            float tileStep = laneLength / tileCount;
            Color tileLight = new Color(0.82f, 0.85f, 0.87f, 1f);
            Color tileMid = new Color(0.73f, 0.76f, 0.79f, 1f);

            for (int i = 0; i < tileCount; i++)
            {
                float tileX = originX + (i + 0.5f) * tileStep;
                CreateBackgroundRect(
                    envRoot.transform, "FloorTile_" + i,
                    new Vector3(tileX, baseY, 0f),
                    new Vector3(tileStep - 0.10f, 2.12f, 1f),
                    (i % 2 == 0) ? tileLight : tileMid,
                    -20, bgLayer, whiteSquareSprite);
            }

            // Tactical distance ticks every 5 units & emphasized midline marker
            for (float x = 5f; x < laneLength; x += 5f)
            {
                bool isMidline = Mathf.Abs(x - laneLength * 0.5f) < 0.01f;
                CreateBackgroundRect(
                    envRoot.transform, isMidline ? "LaneMidlineMarker" : "DistanceTick_" + Mathf.RoundToInt(x),
                    new Vector3(originX + x, baseY, 0f),
                    new Vector3(isMidline ? 0.14f : 0.06f, 2.24f, 1f),
                    isMidline ? new Color(0.86f, 0.60f, 0.18f, 0.85f) : new Color(0.46f, 0.50f, 0.55f, 0.55f),
                    -15, bgLayer, whiteSquareSprite);
            }

            // Left & right base anchor pads
            CreateBackgroundRect(
                envRoot.transform, "LeftBasePad",
                new Vector3(originX, baseY, 0f),
                new Vector3(1.8f, 2.28f, 1f),
                new Color(0.42f, 0.50f, 0.36f, 0.50f),
                -10, bgLayer, whiteSquareSprite);

            CreateBackgroundRect(
                envRoot.transform, "RightBasePad",
                new Vector3(originX + laneLength, baseY, 0f),
                new Vector3(1.8f, 2.28f, 1f),
                new Color(0.56f, 0.45f, 0.30f, 0.50f),
                -10, bgLayer, whiteSquareSprite);
        }

        private static void CreateBackgroundRect(
            Transform parent, string name, Vector3 position, Vector3 scale, Color color,
            int sortingOrder, int layer, Sprite sprite)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.localScale = scale;
            go.layer = layer;

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = sortingOrder;
        }

        private static void BuildDebugBar(Transform canvasRoot, MatchController controller, MatchSetupSO setup)
        {
            GameObject bar = new GameObject("DebugControlBar");
            bar.transform.SetParent(canvasRoot, false);
            Image bg = bar.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.06f, 0.08f, 0.82f);
            RectTransform rt = bg.rectTransform;
            rt.anchorMin = new Vector2(0.01f, 0.01f);
            rt.anchorMax = new Vector2(0.99f, 0.06f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            HorizontalLayoutGroup layout = bar.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 6f;
            layout.padding = new RectOffset(8, 8, 5, 5);
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;

            // Attach DebugControlBarUI to HudCanvas (always active) so pressing H toggles bar off & back on.
            DebugControlBarUI ui = canvasRoot.gameObject.AddComponent<DebugControlBarUI>();

            List<FactionDefinitionSO> factions = new List<FactionDefinitionSO>
            {
                setup.leftFaction,
                setup.rightFaction
            };

            TMP_Dropdown leftDd = CreateDropdown(bar.transform, "LeftFactionDD");
            TMP_Dropdown rightDd = CreateDropdown(bar.transform, "RightFactionDD");
            Button pauseBtn = CreateButton(bar.transform, "暂停");
            Button s1Btn = CreateButton(bar.transform, "1x");
            Button s2Btn = CreateButton(bar.transform, "2x");
            Button s4Btn = CreateButton(bar.transform, "4x");
            Button restartBtn = CreateButton(bar.transform, "重开");

            Button[] leftSpawns = new Button[4];
            Button[] rightSpawns = new Button[4];
            for (int i = 0; i < 4; i++)
            {
                leftSpawns[i] = CreateButton(bar.transform, "左T" + (i + 1));
            }
            for (int i = 0; i < 4; i++)
            {
                rightSpawns[i] = CreateButton(bar.transform, "右T" + (i + 1));
            }

            ui.ConfigureReferences(
                bar, controller, factions,
                leftDd, rightDd,
                pauseBtn, s1Btn, s2Btn, s4Btn, restartBtn,
                leftSpawns, rightSpawns);
        }

        private static TMP_Dropdown CreateDropdown(Transform parent, string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Image bg = go.AddComponent<Image>();
            bg.color = new Color(0.18f, 0.22f, 0.28f, 1f);
            LayoutElement layoutElem = go.AddComponent<LayoutElement>();
            layoutElem.preferredWidth = 210f;
            layoutElem.flexibleWidth = 1.6f;

            TMP_Dropdown dd = go.AddComponent<TMP_Dropdown>();
            dd.targetGraphic = bg;
            dd.navigation = new Navigation { mode = Navigation.Mode.None };

            TextMeshProUGUI caption = CreateStretchText(go.transform, "Label", 16f, TextAlignmentOptions.Center);
            dd.captionText = caption;

            // Template opens upward above the bottom DebugControlBar
            GameObject template = new GameObject("Template");
            template.transform.SetParent(go.transform, false);
            Image tplBg = template.AddComponent<Image>();
            tplBg.color = new Color(0.12f, 0.14f, 0.18f, 0.96f);
            RectTransform tplRt = tplBg.rectTransform;
            tplRt.anchorMin = new Vector2(0f, 1f);
            tplRt.anchorMax = new Vector2(1f, 1f);
            tplRt.pivot = new Vector2(0.5f, 0f);
            tplRt.anchoredPosition = new Vector2(0f, 2f);
            tplRt.sizeDelta = new Vector2(0f, 96f);

            ScrollRect scrollRect = template.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;

            GameObject viewport = new GameObject("Viewport");
            viewport.transform.SetParent(template.transform, false);
            Image vpBg = viewport.AddComponent<Image>();
            vpBg.color = Color.white; // Non-zero alpha required for UI Mask stencil
            Mask mask = viewport.AddComponent<Mask>();
            mask.showMaskGraphic = false;
            RectTransform vpRt = vpBg.rectTransform;
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.pivot = new Vector2(0f, 1f);
            vpRt.offsetMin = Vector2.zero;
            vpRt.offsetMax = Vector2.zero;

            GameObject content = new GameObject("Content");
            content.transform.SetParent(viewport.transform, false);
            RectTransform contentRt = content.AddComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = new Vector2(0f, 30f);

            GameObject item = new GameObject("Item");
            item.transform.SetParent(content.transform, false);
            Image itemBg = item.AddComponent<Image>();
            itemBg.color = new Color(0.22f, 0.26f, 0.32f, 0.95f);
            RectTransform itemRt = itemBg.rectTransform;
            itemRt.anchorMin = new Vector2(0f, 0.5f);
            itemRt.anchorMax = new Vector2(1f, 0.5f);
            itemRt.pivot = new Vector2(0.5f, 0.5f);
            itemRt.anchoredPosition = Vector2.zero;
            itemRt.sizeDelta = new Vector2(0f, 30f);

            Toggle toggle = item.AddComponent<Toggle>();
            toggle.targetGraphic = itemBg;
            toggle.navigation = new Navigation { mode = Navigation.Mode.None };
            toggle.isOn = true;

            TextMeshProUGUI itemLabel = CreateStretchText(item.transform, "Item Label", 16f, TextAlignmentOptions.Center);

            scrollRect.viewport = vpRt;
            scrollRect.content = contentRt;

            dd.template = tplRt;
            dd.itemText = itemLabel;
            template.SetActive(false);
            return dd;
        }

        private static Button CreateButton(Transform parent, string label)
        {
            GameObject go = new GameObject("Btn_" + label);
            go.transform.SetParent(parent, false);
            Image img = go.AddComponent<Image>();
            img.color = new Color(0.22f, 0.26f, 0.30f, 1f);
            LayoutElement layoutElem = go.AddComponent<LayoutElement>();
            layoutElem.preferredWidth = 86f;
            layoutElem.flexibleWidth = 1f;

            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };

            TextMeshProUGUI txt = CreateStretchText(go.transform, "Label", 18f, TextAlignmentOptions.Center);
            txt.text = label;
            return btn;
        }

        private static TextMeshProUGUI CreateStretchText(Transform parent, string name, float fontSize, TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.fontSize = fontSize;
            tmp.alignment = align;
            tmp.color = Color.white;
            tmp.raycastTarget = false;
            RectTransform rt = tmp.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(4f, 2f);
            rt.offsetMax = new Vector2(-4f, -2f);
            return tmp;
        }

        private static TextMeshProUGUI CreateHudText(Transform parent, string name, Vector2 anchor, Vector2 size, float fontSize, TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.fontSize = fontSize;
            tmp.alignment = align;
            tmp.color = Color.white;
            tmp.raycastTarget = false;
            RectTransform rt = tmp.rectTransform;
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = Vector2.zero;
            return tmp;
        }

        private static FactionDefinitionSO CreateFaction(
            string fileName, string id, string name, Color col, float baseHp, FactionSkillSO skill, UnitDefinitionSO[] roster)
        {
            FactionDefinitionSO f = CreateOrLoadAsset<FactionDefinitionSO>(SoRoot + "/Factions/" + fileName);
            f.factionId = id;
            f.factionName = name;
            f.themeColor = col;
            f.baseMaxHp = baseHp;
            f.factionSkill = skill;
            f.roster = roster;
            EditorUtility.SetDirty(f);
            return f;
        }

        private static UnitDefinitionSO CreateUnit(
            string id, string name, int tier, UnitArchetype arch, int ballCost, float unlockSec,
            float hp, float shield, float atk, float interval, float range, int maxTargets,
            float speed, float kbForce, float kbResist, float projSpeed, float scale, Color col)
        {
            UnitDefinitionSO u = CreateOrLoadAsset<UnitDefinitionSO>(SoRoot + "/Units/Unit_" + id + ".asset");
            u.unitId = id;
            u.displayName = name;
            u.tier = tier;
            u.archetype = arch;
            u.plinkoBallCost = ballCost;
            u.unlockAtSeconds = unlockSec;
            u.maxHp = hp;
            u.initialShield = shield;
            u.attackDamage = atk;
            u.attackInterval = interval;
            u.attackWindupRatio = 0.4f;
            u.attackRange = range;
            u.maxTargets = maxTargets;
            u.moveSpeed = speed;
            u.knockbackForce = kbForce;
            u.knockbackResist = kbResist;
            u.projectileSpeed = projSpeed;
            u.visualScale = scale;
            u.placeholderColor = col;
            EditorUtility.SetDirty(u);
            return u;
        }

        private static Sprite EnsureWhiteSquareSpriteAsset()
        {
            if (!File.Exists(WhiteSquareSpritePath))
            {
                File.WriteAllBytes(WhiteSquareSpritePath, WhiteSquare4x4PngBytes);
                AssetDatabase.ImportAsset(WhiteSquareSpritePath, ImportAssetOptions.ForceSynchronousImport);
            }

            TextureImporter importer = AssetImporter.GetAtPath(WhiteSquareSpritePath) as TextureImporter;
            if (importer != null)
            {
                bool changed = false;
                if (importer.textureType != TextureImporterType.Sprite)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    changed = true;
                }
                if (importer.spriteImportMode != SpriteImportMode.Single)
                {
                    importer.spriteImportMode = SpriteImportMode.Single;
                    changed = true;
                }
                if (Mathf.Abs(importer.spritePixelsPerUnit - 4f) > 0.001f)
                {
                    importer.spritePixelsPerUnit = 4f;
                    changed = true;
                }
                if (importer.filterMode != FilterMode.Point)
                {
                    importer.filterMode = FilterMode.Point;
                    changed = true;
                }
                if (importer.mipmapEnabled)
                {
                    importer.mipmapEnabled = false;
                    changed = true;
                }
                if (!importer.sRGBTexture)
                {
                    importer.sRGBTexture = true;
                    changed = true;
                }
                if (changed)
                {
                    importer.SaveAndReimport();
                }
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(WhiteSquareSpritePath);
        }

        private static T CreateOrLoadAsset<T>(string path) where T : ScriptableObject
        {
            T existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;
            T created = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(created, path);
            return created;
        }

        private static void EnsureDirectories()
        {
            string[] dirs =
            {
                SoRoot + "/Factions",
                SoRoot + "/Units",
                SoRoot + "/Skills",
                SoRoot + "/Plinko",
                SoRoot + "/Matches",
                "Assets/_Project/Scenes",
                "Assets/_Project/Art/Placeholders",
                "Assets/_Project/Art/Environment",
                "Assets/_Project/Art/SpineEnemies",
                "Assets/_Project/Prefabs/Plinko",
                "Assets/_Project/Prefabs/Battle",
                "Assets/_Project/Prefabs/UI"
            };

            for (int i = 0; i < dirs.Length; i++)
            {
                if (!Directory.Exists(dirs[i]))
                {
                    Directory.CreateDirectory(dirs[i]);
                }
            }

            AssetDatabase.Refresh();
        }
    }
}
