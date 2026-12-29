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
            ApplyRecommendedPlinkoDefaults(plinkoConfig);
            EditorUtility.SetDirty(plinkoConfig);

            StatBuffFactionSkillSO guerrillaSkill = CreateOrLoadAsset<StatBuffFactionSkillSO>(SoRoot + "/Skills/Skill_TacticalOrder.asset");
            guerrillaSkill.skillName = "战术命令";
            guerrillaSkill.ballsRequired = 10;
            guerrillaSkill.stackPercentPerBall = 1.6f;
            guerrillaSkill.baseDurationSeconds = 5f;
            guerrillaSkill.baseAttackBonusPercent = 20f;
            guerrillaSkill.stackToAttackRatio = 0.45f;
            guerrillaSkill.stackToDurationRatio = 0.70f;
            guerrillaSkill.moveSpeedBonusPercent = 15f;
            EditorUtility.SetDirty(guerrillaSkill);

            StatBuffFactionSkillSO mercSkill = CreateOrLoadAsset<StatBuffFactionSkillSO>(SoRoot + "/Skills/Skill_DroneSupport.asset");
            mercSkill.skillName = "协同支援";
            mercSkill.ballsRequired = 10;
            mercSkill.stackPercentPerBall = 1.6f;
            mercSkill.baseDurationSeconds = 5f;
            mercSkill.baseAttackBonusPercent = 20f;
            mercSkill.stackToAttackRatio = 0.45f;
            mercSkill.stackToDurationRatio = 0.70f;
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
                    CreateUnit("guerrilla_warrior", "游击队战士", 1, UnitArchetype.Melee, 1, 0f, 230f, 0f, 28f, 2.0f, 1.5f, 2, 1.65f, 0.2f, 0.1f, 0f, 1.0f, olive),
                    CreateUnit("guerrilla_sniper", "游击队狙击手", 2, UnitArchetype.Ranged, 4, 60f, 150f, 0f, 36f, 2.6f, 7.6f, 1, 1.2f, 0.1f, 0f, 14f, 0.95f, oliveBright),
                    CreateUnit("guerrilla_shield", "游击队盾卫", 3, UnitArchetype.ShieldTank, 9, 120f, 1400f, 260f, 78f, 2.8f, 1.8f, 3, 1.4f, 0.42f, 0.7f, 0f, 1.25f, oliveDark),
                    CreateUnit("guerrilla_patriot", "爱国者(占位)", 4, UnitArchetype.Boss, 18, 180f, 2550f, 160f, 236f, 2.4f, 2.2f, 4, 1.75f, 0.85f, 0.9f, 0f, 1.55f, patriotCrimson)
                });

            FactionDefinitionSO mercenaries = CreateFaction(
                "Faction_Mercenaries_Placeholder.asset",
                "mercenaries", "战术佣兵", amber, 2500f, mercSkill,
                new[]
                {
                    CreateUnit("merc_hound", "战术猎犬", 1, UnitArchetype.Melee, 1, 0f, 195f, 0f, 26f, 1.6f, 1.3f, 1, 2.2f, 0.15f, 0f, 0f, 0.85f, amber),
                    CreateUnit("merc_crossbow", "战术弩手", 2, UnitArchetype.Ranged, 4, 60f, 160f, 0f, 38f, 2.55f, 7.5f, 1, 1.25f, 0.15f, 0f, 14f, 0.95f, amberBright),
                    CreateUnit("merc_defender", "战术防御者", 3, UnitArchetype.ShieldTank, 9, 120f, 1420f, 280f, 76f, 2.8f, 1.8f, 3, 1.35f, 0.4f, 0.75f, 0f, 1.25f, amberDark),
                    CreateUnit("merc_commander", "佣兵统领(占位)", 4, UnitArchetype.Boss, 18, 180f, 2500f, 180f, 234f, 2.4f, 2.3f, 4, 1.75f, 0.8f, 0.85f, 0f, 1.55f, commanderOrange)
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

            if (RebuildArenaScene(matchSetup, new List<FactionDefinitionSO> { guerrillas, mercenaries }))
            {
                Debug.Log("[MvpSampleAssetsGenerator] 已生成 2 套占位阵营资产并构建可运行场景：" + ScenePath);
            }
        }

        public static void ApplyRecommendedPlinkoDefaults(PlinkoBoardConfigSO plinkoConfig)
        {
            if (plinkoConfig == null) return;
            plinkoConfig.upperSupplyInterval = 30.0f;
            plinkoConfig.upperInitialSupply = 2;
            plinkoConfig.minBaselineBalls = 1;
            plinkoConfig.maxTotalBallsPerSide = 12;
            plinkoConfig.splitMultiplier = 2;
            plinkoConfig.upperPegRows = 1;
            plinkoConfig.upperPegCols = 10;
            plinkoConfig.upperLaunchSpeed = 8.2f;
            plinkoConfig.upperLaunchSpeedVariance = 1.7f;
            plinkoConfig.upperLaunchBaseAngle = 33f;
            plinkoConfig.launcherSwingAngle = 16f;
            plinkoConfig.launcherSwingSpeed = 1.35f;
            plinkoConfig.lowerLaunchInterval = 0.38f;
            plinkoConfig.lowerPegRows = 1;
            plinkoConfig.lowerPegCols = 9;
            plinkoConfig.lowerLaunchSpeed = 9.5f;
            plinkoConfig.lowerLaunchSpeedVariance = 2.6f;
            plinkoConfig.lowerLaunchBaseAngle = 30f;
            plinkoConfig.maxActiveBallsPerSide = 40;
            plinkoConfig.maxQueuedBallsPerSide = 60;
            plinkoConfig.ballGravityScale = 1.05f;
            plinkoConfig.ballBounciness = 0.48f;
            plinkoConfig.stuckVelocityThreshold = 0.15f;
            plinkoConfig.stuckDurationSeconds = 0.65f;
            plinkoConfig.ballMaxLifetimeSeconds = 11f;
            plinkoConfig.stuckNudgeImpulse = 1.5f;
            EditorUtility.SetDirty(plinkoConfig);
        }

        public static bool RebuildArenaScene(MatchSetupSO matchSetup, List<FactionDefinitionSO> availableFactions = null)
        {
            ProjectSettingsBootstrapper.ApplyProjectSettings();
            EnsureDirectories();
            Sprite whiteSquareSprite = EnsureWhiteSquareSpriteAsset();
            if (whiteSquareSprite == null)
            {
                Debug.LogError("[MvpSampleAssetsGenerator] 无法创建或加载占位白块精灵资产：" + WhiteSquareSpritePath);
                return false;
            }

            List<FactionDefinitionSO> factions = availableFactions;
            if (factions == null || factions.Count == 0)
            {
                factions = new List<FactionDefinitionSO>();
                if (matchSetup.leftFaction != null) factions.Add(matchSetup.leftFaction);
                if (matchSetup.rightFaction != null && !factions.Contains(matchSetup.rightFaction)) factions.Add(matchSetup.rightFaction);
            }

            // Rebuilding legacy templates must not replace the recorded opening matchup.
            var opening = AssetDatabase.LoadAssetAtPath<MatchSetupSO>(EpisodeAssets.FirstPath);
            if (opening != null && matchSetup.episodeNumber == 0) matchSetup = opening;
            return BuildArenaScene(matchSetup, whiteSquareSprite, factions);
        }

        private static bool BuildArenaScene(MatchSetupSO matchSetup, Sprite whiteSquareSprite, List<FactionDefinitionSO> availableFactions)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Load crisp high-res PlinkoUI & official Arknights Environment PNG sprites
            Sprite upperBoardSprite = EnsureCrispSpriteAsset("Assets/_Project/Art/PlinkoUI/BoardPanel.png");
            Sprite lowerBoardSprite = EnsureCrispSpriteAsset("Assets/_Project/Art/PlinkoUI/LowerBoardPanel.png");
            Sprite pegMetalSprite = EnsureCrispSpriteAsset("Assets/_Project/Art/PlinkoUI/PegMetal.png");
            Sprite cannonHubSprite = EnsureCrispSpriteAsset("Assets/_Project/Art/PlinkoUI/CannonHub.png");
            Sprite cannonBarrelSprite = EnsureCrispSpriteAsset("Assets/_Project/Art/PlinkoUI/CannonBarrel.png");
            Sprite hazardRampSprite = EnsureCrispSpriteAsset("Assets/_Project/Art/PlinkoUI/HazardRamp.png");
            Sprite orbGlowSprite = EnsureCrispSpriteAsset("Assets/_Project/Art/PlinkoUI/OrbSoftGlow.png");
            Sprite vsHexSprite = EnsureCrispSpriteAsset("Assets/_Project/Art/PlinkoUI/VsHexBadge.png");

            Sprite corridorSprite = EnsureCrispSpriteAsset("Assets/_Project/Art/ArknightsNative/Stage/ArknightsStageCorridor_Native.png")
                ?? EnsureCrispSpriteAsset("Assets/_Project/Art/Environment/ArknightsStageCorridor.png");
            Sprite consoleSprite = EnsureCrispSpriteAsset("Assets/_Project/Art/ArknightsNative/Stage/ArknightsCenterConsole_Native.png")
                ?? EnsureCrispSpriteAsset("Assets/_Project/Art/Environment/ArknightsCenterConsole.png");

            // Load native official Arknights L-44 Gramophone HD sprites (Left Blue / Right Red), spinning halos, purge shockwaves & attack VFX
            const string gramRoot = "Assets/_Project/Art/ArknightsNative/Gramophone/";
            Sprite leftGramophone = EnsureCrispSpriteAsset(gramRoot + "L44_Gramophone_Blue.png");
            Sprite rightGramophone = EnsureCrispSpriteAsset(gramRoot + "L44_Gramophone_Red.png");
            Sprite blueHaloRing = EnsureCrispSpriteAsset(gramRoot + "L44_HaloRing_Blue.png");
            Sprite redHaloRing = EnsureCrispSpriteAsset(gramRoot + "L44_HaloRing_Red.png");
            Sprite bluePurgeWave = EnsureCrispSpriteAsset(gramRoot + "L44_PurgeWave_Blue.png");
            Sprite redPurgeWave = EnsureCrispSpriteAsset(gramRoot + "L44_PurgeWave_Red.png");
            Texture2D fxAttackTrail77 = EnsureNativeTexture2DAsset(gramRoot + "FX_AttackTrail_77.png", TextureWrapMode.Clamp);
            Sprite fxAttackOrb = EnsureCrispSpriteAsset(gramRoot + "FX_AttackOrb_Star02.png") ?? orbGlowSprite;
            Sprite fxAttackSpark = EnsureCrispSpriteAsset(gramRoot + "FX_AttackSpark_Star06.png");
            Sprite fxAttackHit = EnsureCrispSpriteAsset(gramRoot + "FX_AttackHit_Star19.png");

            // Load native Arknights battle polish assets (official ground shadow, death dissolve shards & noise, crossbow bolts, Boss diamond emblem)
            const string bfxRoot = "Assets/_Project/Art/ArknightsNative/BattleFX/";
            Sprite unitGroundShadow = EnsureCrispSpriteAsset(bfxRoot + "FX_UnitGroundShadow.png");
            Sprite deathShardSprite = EnsureCrispSpriteAsset(bfxRoot + "FX_DeathShard_Star35.png");
            Texture2D deathDissolveNoise = EnsureNativeTexture2DAsset(bfxRoot + "FX_DeathDissolveNoise.png", TextureWrapMode.Repeat);
            Shader deathDissolveShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Shaders/SpineArknightsDeath.shader");
            Sprite crossbowBoltSprite = EnsureCrispSpriteAsset(bfxRoot + "FX_Projectile_Crossbow.png");

            // Load native Arknights entity projectiles, trails & multi-layer hit impact VFX
            Sprite classicArrowSprite = EnsureCrispSpriteAsset(bfxRoot + "FX_Projectile_ClassicArrow.png");
            Sprite tacticalArrowSprite = EnsureCrispSpriteAsset(bfxRoot + "FX_Projectile_Arrow.png");
            Sprite mortarShellSprite = EnsureCrispSpriteAsset(bfxRoot + "FX_Projectile_MortarShell.png");
            Texture2D fxTrailSmoothTex = EnsureNativeTexture2DAsset(bfxRoot + "FX_Trail_Smooth.png", TextureWrapMode.Clamp);
            Texture2D fxTrailMortarTex = EnsureNativeTexture2DAsset(bfxRoot + "FX_Trail_Mortar.png", TextureWrapMode.Clamp);
            Texture2D fxTrailArtsTex = EnsureNativeTexture2DAsset(bfxRoot + "FX_Trail_Arts.png", TextureWrapMode.Clamp);
            Sprite fxHitMeleeSlash = EnsureCrispSpriteAsset(bfxRoot + "FX_Hit_MeleeSlash.png");
            Sprite fxHitPhysicalBurst = EnsureCrispSpriteAsset(bfxRoot + "FX_Hit_PhysicalBurst.png");
            Sprite fxHitArrowStar = EnsureCrispSpriteAsset(bfxRoot + "FX_Hit_ArrowStar.png");
            Sprite fxHitShockRing = EnsureCrispSpriteAsset(bfxRoot + "FX_Hit_ShockRing.png");
            Sprite fxHitBlastSpark = EnsureCrispSpriteAsset(bfxRoot + "FX_Hit_BlastSpark.png");
            Sprite fxHitBlastSmoke = EnsureCrispSpriteAsset(bfxRoot + "FX_Hit_BlastSmoke.png");

            // 1. Plinko camera above the battle viewport
            GameObject plinkoCamGo = new GameObject("PlinkoCamera");
            Camera plinkoCam = plinkoCamGo.AddComponent<Camera>();
            plinkoCam.orthographic = true;
            plinkoCam.orthographicSize = 2.52f;
            plinkoCam.rect = new Rect(0f, PlinkoLayout.BattleHeight, 1f, PlinkoLayout.BoardHeight);
            plinkoCam.depth = 0f;
            plinkoCam.clearFlags = CameraClearFlags.SolidColor;
            plinkoCam.backgroundColor = new Color(0.06f, 0.08f, 0.10f, 1f);
            plinkoCam.cullingMask =
                (1 << ProjectSettingsBootstrapper.LayerPlinkoBoardLeft)
                | (1 << ProjectSettingsBootstrapper.LayerPlinkoBallLeft)
                | (1 << ProjectSettingsBootstrapper.LayerPlinkoBoardRight)
                | (1 << ProjectSettingsBootstrapper.LayerPlinkoBallRight);
            plinkoCamGo.transform.position = new Vector3(0f, 0f, -10f);
            ResponsivePlinkoCamera respCam = plinkoCamGo.AddComponent<ResponsivePlinkoCamera>();
            respCam.Configure(23.4f, 2.52f);

            // 2. Battle camera fills the rest of the screen
            GameObject battleCamGo = new GameObject("BattleCamera");
            battleCamGo.tag = "MainCamera";
            Camera battleCam = battleCamGo.AddComponent<Camera>();
            battleCam.orthographic = true;
            battleCam.orthographicSize = 3.65f;
            battleCam.rect = new Rect(0f, 0f, 1f, PlinkoLayout.BattleHeight);
            battleCam.depth = 1f;
            battleCam.clearFlags = CameraClearFlags.SolidColor;
            battleCam.backgroundColor = new Color(0.73f, 0.76f, 0.79f, 1f);
            battleCam.cullingMask =
                (1 << ProjectSettingsBootstrapper.LayerBattleBackground)
                | (1 << ProjectSettingsBootstrapper.LayerBattleUnit)
                | (1 << ProjectSettingsBootstrapper.LayerBattleVfx);
            battleCamGo.transform.position = new Vector3(BattleLaneOriginX + matchSetup.laneLength * 0.5f, BattleLaneBaseY + 1.15f, -10f);
            battleCamGo.AddComponent<AudioListener>();
            FrontlineCameraController camCtrl = battleCamGo.AddComponent<FrontlineCameraController>();

            // 2B. Live Panoramic TacticalMapCamera rendering entire battle lane into TacticalMap RawImage
            GameObject mapCamGo = new GameObject("TacticalMapCamera");
            Camera tacticalCam = mapCamGo.AddComponent<Camera>();
            tacticalCam.orthographic = true;
            tacticalCam.orthographicSize = 4.4f;
            tacticalCam.depth = -2f;
            tacticalCam.clearFlags = CameraClearFlags.SolidColor;
            tacticalCam.backgroundColor = new Color(0.73f, 0.76f, 0.79f, 1f);
            tacticalCam.cullingMask =
                (1 << ProjectSettingsBootstrapper.LayerBattleBackground)
                | (1 << ProjectSettingsBootstrapper.LayerBattleUnit)
                | (1 << ProjectSettingsBootstrapper.LayerBattleVfx);
            mapCamGo.transform.position = new Vector3(BattleLaneOriginX + matchSetup.laneLength * 0.5f, BattleLaneBaseY + 0.85f, -10f);

            // 3. Official Arknights Rhodes Island Training Stage Corridor (Layer 12: BattleBackground)
            BuildBattleLaneEnvironment(matchSetup.laneLength, BattleLaneOriginX, BattleLaneBaseY, corridorSprite, consoleSprite, whiteSquareSprite);

            // 4. Plinko Rigs (Left & Right positioned cleanly edge-to-edge, leaving X=[-3.8..+3.8] for center VS + TacticalMap)
            GameObject leftRigGo = new GameObject("LeftPlinkoRig");
            leftRigGo.transform.position = new Vector3(-7.75f, 0f, 0f);
            FactionPlinkoRig leftRig = leftRigGo.AddComponent<FactionPlinkoRig>();
            leftRig.ConfigureVisualSprites(upperBoardSprite, lowerBoardSprite, pegMetalSprite, cannonHubSprite, cannonBarrelSprite, hazardRampSprite, orbGlowSprite);

            GameObject rightRigGo = new GameObject("RightPlinkoRig");
            rightRigGo.transform.position = new Vector3(7.75f, 0f, 0f);
            FactionPlinkoRig rightRig = rightRigGo.AddComponent<FactionPlinkoRig>();
            rightRig.ConfigureVisualSprites(upperBoardSprite, lowerBoardSprite, pegMetalSprite, cannonHubSprite, cannonBarrelSprite, hazardRampSprite, orbGlowSprite);

            // 5. Battle Presenter (Official Native Blue/Red L-44 Gramophones + Spinning Halos + Synchronized Purge Shockwaves + 3-Stage Death Dissolve)
            GameObject presenterGo = new GameObject("BattleScenePresenter");
            BattleScenePresenter presenter = presenterGo.AddComponent<BattleScenePresenter>();
            presenter.ConfigureGramophoneAssets(
                leftGramophone, rightGramophone,
                blueHaloRing, redHaloRing,
                bluePurgeWave, redPurgeWave,
                fxAttackTrail77, fxAttackOrb, fxAttackSpark, fxAttackHit);
            presenter.ConfigureBattlePolishAssets(
                unitGroundShadow, deathShardSprite, deathDissolveNoise,
                deathDissolveShader, crossbowBoltSprite);
            presenter.ConfigureBallisticsAndHitAssets(
                classicArrowSprite, tacticalArrowSprite, mortarShellSprite,
                fxTrailSmoothTex, fxTrailMortarTex, fxTrailArtsTex,
                fxHitMeleeSlash, fxHitPhysicalBurst, fxHitArrowStar,
                fxHitShockRing, fxHitBlastSpark, fxHitBlastSmoke);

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

            // 6A. Upper Plinko Slot Labels (dynamically projected by PlinkoHudAnchorSync so they NEVER drift or clip!)
            RectTransform[] leftUpperRects = new RectTransform[3];
            RectTransform[] rightUpperRects = new RectTransform[3];
            leftUpperRects[0] = BuildUpperSlotOverlayLabel(canvasGo.transform, "LeftUpperLabel_Skill", new Vector2(0.068f, 0.794f), "技能  <size=11>SKILL</size>");
            leftUpperRects[1] = BuildUpperSlotOverlayLabel(canvasGo.transform, "LeftUpperLabel_Split", new Vector2(0.151f, 0.794f), "分裂  <size=11>SPLIT</size>");
            leftUpperRects[2] = BuildUpperSlotOverlayLabel(canvasGo.transform, "LeftUpperLabel_Unit", new Vector2(0.255f, 0.794f), "兵种  <size=11>UNIT</size>");

            rightUpperRects[0] = BuildUpperSlotOverlayLabel(canvasGo.transform, "RightUpperLabel_Skill", new Vector2(0.932f, 0.794f), "<size=11>SKILL</size>  技能");
            rightUpperRects[1] = BuildUpperSlotOverlayLabel(canvasGo.transform, "RightUpperLabel_Split", new Vector2(0.849f, 0.794f), "<size=11>SPLIT</size>  分裂");
            rightUpperRects[2] = BuildUpperSlotOverlayLabel(canvasGo.transform, "RightUpperLabel_Unit", new Vector2(0.745f, 0.794f), "<size=11>UNIT</size>  兵种");

            TextMeshProUGUI leftSupply = BuildPillBadge(canvasGo.transform, "LeftSupplyBadge", new Vector2(0.064f, 0.962f), new Vector2(142f, 26f), 14f, new Color(0.08f, 0.10f, 0.13f, 0.90f));
            TextMeshProUGUI rightSupply = BuildPillBadge(canvasGo.transform, "RightSupplyBadge", new Vector2(0.936f, 0.962f), new Vector2(142f, 26f), 14f, new Color(0.08f, 0.10f, 0.13f, 0.90f));

            // 6B. Compact Center Dark Tactical VS Panel (X: 0.342..0.658, Y: 0.760..0.992) fitting cleanly inside 38% upper band
            GameObject vsPanel = CreateFramedTacticalPanel(canvasGo.transform, "CenterVsPanel", new Vector2(0.342f, 0.760f), new Vector2(0.658f, 0.992f), new Color(0.055f, 0.072f, 0.095f, 0.97f), new Color(0.20f, 0.26f, 0.33f, 0.85f));
            Image leftFlagshipImg = BuildFlagshipPortraitBox(vsPanel.transform, "LeftFlagshipBox", new Vector2(0.045f, 0.27f), new Vector2(0.405f, 0.93f), false, new Color(0.18f, 0.78f, 1.00f, 0.85f));
            Image rightFlagshipImg = BuildFlagshipPortraitBox(vsPanel.transform, "RightFlagshipBox", new Vector2(0.595f, 0.27f), new Vector2(0.955f, 0.93f), true, new Color(0.98f, 0.26f, 0.24f, 0.85f));

            TextMeshProUGUI leftSubTag = CreateHudText(vsPanel.transform, "LeftSubTag", new Vector2(0.225f, 0.205f), new Vector2(210f, 14f), 9.5f, TextAlignmentOptions.Center);
            leftSubTag.color = new Color(0.50f, 0.60f, 0.70f, 0.82f);
            leftSubTag.text = "SECTOR // L-01";
            TextMeshProUGUI rightSubTag = CreateHudText(vsPanel.transform, "RightSubTag", new Vector2(0.775f, 0.205f), new Vector2(210f, 14f), 9.5f, TextAlignmentOptions.Center);
            rightSubTag.color = new Color(0.50f, 0.60f, 0.70f, 0.82f);
            rightSubTag.text = "SECTOR // R-02";

            TextMeshProUGUI leftTitle = CreateHudText(vsPanel.transform, "LeftTitle", new Vector2(0.225f, 0.10f), new Vector2(230f, 28f), 17f, TextAlignmentOptions.Center);
            leftTitle.fontStyle = FontStyles.Bold;
            TextMeshProUGUI rightTitle = CreateHudText(vsPanel.transform, "RightTitle", new Vector2(0.775f, 0.10f), new Vector2(230f, 28f), 17f, TextAlignmentOptions.Center);
            rightTitle.fontStyle = FontStyles.Bold;

            // Sleek Metallic Hexagonal VS Emblem
            GameObject vsHex = CreateUiPanel(vsPanel.transform, "VsHexBadge", new Vector2(0.434f, 0.44f), new Vector2(0.566f, 0.77f), Color.white);
            Image vsHexImg = vsHex.GetComponent<Image>();
            if (vsHexSprite != null)
            {
                vsHexImg.sprite = vsHexSprite;
                vsHexImg.preserveAspect = true;
            }
            else
            {
                vsHexImg.color = new Color(0.14f, 0.18f, 0.24f, 1f);
            }
            TextMeshProUGUI vsBadge = CreateHudText(vsHex.transform, "VsBadge", new Vector2(0.5f, 0.5f), new Vector2(64f, 36f), 19f, TextAlignmentOptions.Center);
            vsBadge.fontStyle = FontStyles.Bold;
            vsBadge.color = new Color(0.96f, 0.90f, 0.74f, 1f);
            vsBadge.text = "VS";

            // 6C. Compact Center Live Panoramic Tactical Map Box (X: 0.342..0.658, Y: 0.626..0.754)
            GameObject mapOuter = CreateFramedTacticalPanel(canvasGo.transform, "TacticalMapOuter", new Vector2(0.342f, 0.626f), new Vector2(0.658f, 0.754f), new Color(0.055f, 0.072f, 0.095f, 0.97f), new Color(0.20f, 0.26f, 0.33f, 0.85f));
            Image liveDotImg = CreateUiPanel(mapOuter.transform, "LiveDot", new Vector2(0.030f, 0.845f), new Vector2(0.044f, 0.915f), new Color(0.24f, 0.90f, 0.54f, 1f)).GetComponent<Image>();
            TextMeshProUGUI mapLabel = CreateHudText(mapOuter.transform, "MapHeader", new Vector2(0.20f, 0.880f), new Vector2(200f, 16f), 10.5f, TextAlignmentOptions.Left);
            mapLabel.color = new Color(0.66f, 0.74f, 0.82f, 0.92f);
            mapLabel.fontStyle = FontStyles.Bold;
            mapLabel.text = "TACTICAL MAP  //  LIVE";

            GameObject mapGo = CreateUiPanel(mapOuter.transform, "TacticalMap", new Vector2(0.025f, 0.08f), new Vector2(0.975f, 0.77f), new Color(0.14f, 0.16f, 0.19f, 0.96f));
            RectTransform mapRt = mapGo.GetComponent<RectTransform>();

            // Real-time panoramic battlefield feed RawImage
            GameObject liveFeedGo = new GameObject("LiveBattleFeed");
            liveFeedGo.transform.SetParent(mapGo.transform, false);
            RawImage liveRaw = liveFeedGo.AddComponent<RawImage>();
            liveRaw.raycastTarget = false;
            liveRaw.color = Color.white;
            RectTransform liveRt = liveRaw.rectTransform;
            liveRt.anchorMin = Vector2.zero;
            liveRt.anchorMax = Vector2.one;
            liveRt.offsetMin = Vector2.zero;
            liveRt.offsetMax = Vector2.zero;

            GameObject vpGo = CreateUiPanel(mapGo.transform, "ViewportFrame", new Vector2(0.25f, 0f), new Vector2(0.75f, 1f), new Color(0.78f, 0.92f, 1f, 0.16f));
            RectTransform vpRt = vpGo.GetComponent<RectTransform>();
            CreateUiPanel(vpGo.transform, "VpTopBorder", new Vector2(0f, 0.95f), new Vector2(1f, 1f), new Color(0.85f, 0.95f, 1f, 0.72f));
            CreateUiPanel(vpGo.transform, "VpBottomBorder", new Vector2(0f, 0f), new Vector2(1f, 0.05f), new Color(0.85f, 0.95f, 1f, 0.72f));

            TacticalMapUI mapUi = mapGo.AddComponent<TacticalMapUI>();
            mapUi.ConfigureReferences(mapRt, vpRt, liveRaw, tacticalCam);

            // 6D. 4 + 4 Lower Plinko Slot Charge Pill Badges + Dynamic Centered LOCKED XX% Overlays (world-projected by PlinkoHudAnchorSync)
            TextMeshProUGUI[] leftSlots = new TextMeshProUGUI[4];
            TextMeshProUGUI[] rightSlots = new TextMeshProUGUI[4];
            RectTransform[] leftLowerRects = new RectTransform[4];
            RectTransform[] rightLowerRects = new RectTransform[4];
            for (int i = 0; i < 4; i++)
            {
                float lx = 0.289f - i * 0.078f;
                leftSlots[i] = BuildPillBadge(canvasGo.transform, "LeftSlot_" + (i + 1), new Vector2(lx, 0.642f), new Vector2(78f, 20f), 13f, new Color(0.055f, 0.072f, 0.095f, 0.92f));
                leftLowerRects[i] = leftSlots[i].transform.parent.GetComponent<RectTransform>();
                float rx = 0.711f + i * 0.078f;
                rightSlots[i] = BuildPillBadge(canvasGo.transform, "RightSlot_" + (i + 1), new Vector2(rx, 0.642f), new Vector2(78f, 20f), 13f, new Color(0.055f, 0.072f, 0.095f, 0.92f));
                rightLowerRects[i] = rightSlots[i].transform.parent.GetComponent<RectTransform>();
            }

            TextMeshProUGUI leftLockOverlay = BuildLockWallOverlayText(canvasGo.transform, "LeftLockWallOverlay");
            TextMeshProUGUI rightLockOverlay = BuildLockWallOverlayText(canvasGo.transform, "RightLockWallOverlay");

            // World-to-screen anchor synchronizer locking every Plinko label & sliding lock wall text onto its exact world spot
            PlinkoHudAnchorSync anchorSync = canvasGo.AddComponent<PlinkoHudAnchorSync>();
            anchorSync.ConfigureReferences(
                plinkoCam, leftRig, rightRig,
                leftUpperRects, rightUpperRects,
                leftLowerRects, rightLowerRects,
                leftSupply.transform.parent.GetComponent<RectTransform>(),
                rightSupply.transform.parent.GetComponent<RectTransform>(),
                leftLockOverlay, rightLockOverlay);

            // 6E. Minimalist High-End Rhodes Tactical HUD Cards floating cleanly on the tall grey upper wall (Y: 0.542..0.614)
            GameObject leftCard = CreateFramedTacticalPanel(canvasGo.transform, "LeftHudCard", new Vector2(0.012f, 0.542f), new Vector2(0.288f, 0.614f), new Color(0.055f, 0.072f, 0.095f, 0.94f), new Color(0.20f, 0.26f, 0.33f, 0.85f));
            Image leftAccent = CreateUiPanel(leftCard.transform, "AccentStrip", new Vector2(0f, 0.93f), new Vector2(1f, 1f), new Color(0.16f, 0.80f, 1f, 1f)).GetComponent<Image>();
            CreateUiPanel(leftCard.transform, "HpDivider", new Vector2(0.355f, 0.18f), new Vector2(0.358f, 0.84f), new Color(0.24f, 0.30f, 0.38f, 0.72f));
            TextMeshProUGUI leftHp = CreateHudText(leftCard.transform, "LeftBaseHp", new Vector2(0.18f, 0.55f), new Vector2(165f, 48f), 36f, TextAlignmentOptions.Center);
            leftHp.fontStyle = FontStyles.Bold;
            BuildCardBaseHpBar(leftCard.transform, false, new Color(0.18f, 0.80f, 1.00f, 1f), out RectTransform leftHpFill, out RectTransform leftHpTrail, out GameObject leftNotch);
            TextMeshProUGUI leftSkill = CreateHudText(leftCard.transform, "LeftSkillText", new Vector2(0.60f, 0.52f), new Vector2(235f, 54f), 15f, TextAlignmentOptions.Left);
            leftSkill.enableWordWrapping = true;
            Image[] leftSegments = BuildVerticalSkillSegmentBar(leftCard.transform, "LeftSkillSegments", new Vector2(0.865f, 0.16f), new Vector2(0.960f, 0.86f));

            GameObject rightCard = CreateFramedTacticalPanel(canvasGo.transform, "RightHudCard", new Vector2(0.712f, 0.542f), new Vector2(0.988f, 0.614f), new Color(0.055f, 0.072f, 0.095f, 0.94f), new Color(0.20f, 0.26f, 0.33f, 0.85f));
            Image rightAccent = CreateUiPanel(rightCard.transform, "AccentStrip", new Vector2(0f, 0.93f), new Vector2(1f, 1f), new Color(0.98f, 0.24f, 0.26f, 1f)).GetComponent<Image>();
            CreateUiPanel(rightCard.transform, "HpDivider", new Vector2(0.642f, 0.18f), new Vector2(0.645f, 0.84f), new Color(0.24f, 0.30f, 0.38f, 0.72f));
            TextMeshProUGUI rightHp = CreateHudText(rightCard.transform, "RightBaseHp", new Vector2(0.82f, 0.55f), new Vector2(165f, 48f), 36f, TextAlignmentOptions.Center);
            rightHp.fontStyle = FontStyles.Bold;
            BuildCardBaseHpBar(rightCard.transform, true, new Color(0.98f, 0.26f, 0.24f, 1f), out RectTransform rightHpFill, out RectTransform rightHpTrail, out GameObject rightNotch);
            TextMeshProUGUI rightSkill = CreateHudText(rightCard.transform, "RightSkillText", new Vector2(0.40f, 0.52f), new Vector2(235f, 54f), 15f, TextAlignmentOptions.Right);
            rightSkill.enableWordWrapping = true;
            Image[] rightSegments = BuildVerticalSkillSegmentBar(rightCard.transform, "RightSkillSegments", new Vector2(0.040f, 0.16f), new Vector2(0.135f, 0.86f));

            // 6F. Refined Obsidian-Gold Victory Banner (centered in the expanded 62% battle canvas)
            GameObject victoryRoot = CreateUiPanel(canvasGo.transform, "VictoryBanner", new Vector2(0.18f, 0.26f), new Vector2(0.82f, 0.39f), new Color(0.05f, 0.065f, 0.09f, 0.90f));
            CreateUiPanel(victoryRoot.transform, "GoldTopLine", new Vector2(0f, 0.96f), new Vector2(1f, 1f), new Color(0.92f, 0.76f, 0.38f, 0.95f));
            CreateUiPanel(victoryRoot.transform, "GoldBottomLine", new Vector2(0f, 0f), new Vector2(1f, 0.04f), new Color(0.92f, 0.76f, 0.38f, 0.95f));
            TextMeshProUGUI victoryText = CreateHudText(victoryRoot.transform, "VictoryText", new Vector2(0.5f, 0.5f), new Vector2(960f, 92f), 50f, TextAlignmentOptions.Center);
            victoryText.fontStyle = FontStyles.Bold;
            victoryText.color = new Color(0.98f, 0.95f, 0.86f, 1f);
            victoryRoot.SetActive(false);

            MatchHudController hudCtrl = canvasGo.AddComponent<MatchHudController>();
            hudCtrl.ConfigureReferences(leftTitle, rightTitle, leftHp, rightHp, leftSkill, rightSkill, leftSlots, rightSlots, victoryRoot, victoryText);
            hudCtrl.ConfigureEnhancedReferences(leftSupply, rightSupply, leftSegments, rightSegments, leftFlagshipImg, rightFlagshipImg, leftAccent, rightAccent);
            hudCtrl.ConfigureTelemetryReferences(leftHpFill, leftHpTrail, leftNotch, rightHpFill, rightHpTrail, rightNotch, liveDotImg);

            // 7. MatchController
            GameObject ctrlGo = new GameObject("MatchController");
            MatchController matchCtrl = ctrlGo.AddComponent<MatchController>();
            matchCtrl.ConfigureReferences(matchSetup, leftRig, rightRig, presenter, battleCam, camCtrl, mapUi, popups, hudCtrl);

            // 8. Debug Control Bar (press H to toggle visibility for clean recording)
            BuildDebugBar(canvasGo.transform, matchCtrl, availableFactions);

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

        private static GameObject CreateUiPanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Image img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            RectTransform rt = img.rectTransform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return go;
        }

        private static GameObject CreateFramedTacticalPanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Color fillColor, Color borderColor)
        {
            GameObject outer = CreateUiPanel(parent, name, anchorMin, anchorMax, borderColor);
            GameObject inner = new GameObject("InnerFill");
            inner.transform.SetParent(outer.transform, false);
            Image img = inner.AddComponent<Image>();
            img.color = fillColor;
            img.raycastTarget = false;
            RectTransform rt = img.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(1.5f, 1.5f);
            rt.offsetMax = new Vector2(-1.5f, -1.5f);
            return inner;
        }

        private static void BuildCardBaseHpBar(
            Transform cardParent, bool rightAnchored, Color fillColor,
            out RectTransform fillRt, out RectTransform trailRt, out GameObject purgeNotch)
        {
            GameObject well = CreateUiPanel(cardParent, "CardHpWell", new Vector2(0.01f, 0.02f), new Vector2(0.99f, 0.11f), new Color(0.14f, 0.17f, 0.22f, 0.92f));
            GameObject trail = CreateUiPanel(well.transform, "CardHpTrail", new Vector2(0f, 0f), new Vector2(1f, 1f), new Color(1.00f, 0.84f, 0.44f, 0.90f));
            GameObject fill = CreateUiPanel(well.transform, "CardHpFill", new Vector2(0f, 0f), new Vector2(1f, 1f), fillColor);
            fillRt = fill.GetComponent<RectTransform>();
            trailRt = trail.GetComponent<RectTransform>();

            // Subtle golden 500-HP emergency purge threshold marker (20% from empty end)
            float notchX = rightAnchored ? 0.80f : 0.20f;
            purgeNotch = CreateUiPanel(well.transform, "CardPurgeNotch", new Vector2(notchX - 0.004f, -0.25f), new Vector2(notchX + 0.004f, 1.35f), new Color(1.00f, 0.84f, 0.32f, 0.95f));
        }

        private static Image BuildFlagshipPortraitBox(
            Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
            bool mirrorHorizontal, Color accentColor)
        {
            GameObject frame = CreateFramedTacticalPanel(parent, name, anchorMin, anchorMax, new Color(0.09f, 0.12f, 0.16f, 1f), new Color(0.24f, 0.31f, 0.39f, 0.90f));
            CreateUiPanel(frame.transform, "BottomAccent", new Vector2(0f, 0f), new Vector2(1f, 0.045f), accentColor);
            GameObject iconGo = new GameObject("Icon");
            iconGo.transform.SetParent(frame.transform, false);
            Image img = iconGo.AddComponent<Image>();
            img.raycastTarget = false;
            img.preserveAspect = true;
            RectTransform rt = img.rectTransform;
            rt.anchorMin = new Vector2(0.06f, 0.07f);
            rt.anchorMax = new Vector2(0.94f, 0.94f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.localScale = new Vector3(mirrorHorizontal ? -1f : 1f, 1f, 1f);
            return img;
        }

        private static RectTransform BuildUpperSlotOverlayLabel(Transform parent, string name, Vector2 anchor, string text)
        {
            TextMeshProUGUI tmp = CreateHudText(parent, name, anchor, new Vector2(156f, 26f), 15f, TextAlignmentOptions.Center);
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = new Color(0.16f, 0.20f, 0.24f, 0.92f);
            tmp.text = text;
            return tmp.rectTransform;
        }

        private static TextMeshProUGUI BuildLockWallOverlayText(Transform parent, string name)
        {
            TextMeshProUGUI tmp = CreateHudText(parent, name, new Vector2(0.15f, 0.70f), new Vector2(180f, 58f), 20f, TextAlignmentOptions.Center);
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = new Color(0.90f, 0.94f, 0.98f, 0.92f);
            tmp.outlineWidth = 0.20f;
            tmp.outlineColor = new Color32(10, 14, 20, 220);
            tmp.text = "LOCKED\n<size=14><color=#F5B841>0%</color></size>";
            return tmp;
        }

        private static TextMeshProUGUI BuildPillBadge(Transform parent, string name, Vector2 anchor, Vector2 size, float fontSize, Color bgColor)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Image bg = go.AddComponent<Image>();
            bg.color = bgColor;
            bg.raycastTarget = false;
            RectTransform rt = bg.rectTransform;
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.sizeDelta = size;
            rt.anchoredPosition = Vector2.zero;

            TextMeshProUGUI txt = CreateHudText(go.transform, "Text", new Vector2(0.5f, 0.5f), size, fontSize, TextAlignmentOptions.Center);
            txt.fontStyle = FontStyles.Bold;
            return txt;
        }

        private static Image[] BuildVerticalSkillSegmentBar(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax)
        {
            GameObject holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            RectTransform rt = holder.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            // 10 crisp vertical stacked horizontal micro-bars matching the reference video battery gauge (bottom-to-top fill)
            Image[] segments = new Image[10];
            for (int i = 0; i < 10; i++)
            {
                float y0 = i * 0.10f + 0.015f;
                float y1 = (i + 1) * 0.10f - 0.015f;
                GameObject seg = new GameObject("Seg_" + i);
                seg.transform.SetParent(holder.transform, false);
                Image img = seg.AddComponent<Image>();
                img.color = new Color(0.20f, 0.23f, 0.27f, 0.9f);
                img.raycastTarget = false;
                RectTransform srt = img.rectTransform;
                srt.anchorMin = new Vector2(0f, y0);
                srt.anchorMax = new Vector2(1f, y1);
                srt.offsetMin = Vector2.zero;
                srt.offsetMax = Vector2.zero;
                segments[i] = img;
            }
            return segments;
        }

        private static void BuildBattleLaneEnvironment(
            float laneLength, float originX, float baseY,
            Sprite corridorSprite, Sprite consoleSprite, Sprite whiteSquareSprite)
        {
            const int bgLayer = ProjectSettingsBootstrapper.LayerBattleBackground;
            GameObject envRoot = new GameObject("BattleLaneEnvironment");
            envRoot.layer = bgLayer;

            float centerX = originX + laneLength * 0.5f;
            float extendedWidth = laneLength + 18f;

            const float floorZ = 0.0f;

            // Tall clean Rhodes Island concrete architectural upper wall + dark industrial lower apron (zero tile stretching!)
            CreateBackgroundRect(
                envRoot.transform, "UpperWallApron",
                new Vector3(centerX, baseY + 4.95f, floorZ),
                new Vector3(extendedWidth, 5.2f, 1f),
                new Color(0.725f, 0.750f, 0.778f, 1f),
                -45, bgLayer, whiteSquareSprite);

            // Subtle architectural concrete expansion seam lines along the tall upper wall
            CreateBackgroundRect(
                envRoot.transform, "UpperWallSeamTop",
                new Vector3(centerX, baseY + 4.18f, floorZ),
                new Vector3(extendedWidth, 0.04f, 1f),
                new Color(0.58f, 0.62f, 0.66f, 0.65f),
                -26, bgLayer, whiteSquareSprite);
            CreateBackgroundRect(
                envRoot.transform, "UpperWallSeamMid",
                new Vector3(centerX, baseY + 2.86f, floorZ),
                new Vector3(extendedWidth, 0.035f, 1f),
                new Color(0.58f, 0.62f, 0.66f, 0.55f),
                -26, bgLayer, whiteSquareSprite);

            CreateBackgroundRect(
                envRoot.transform, "LowerDeckApron",
                new Vector3(centerX, baseY - 3.75f, floorZ),
                new Vector3(extendedWidth, 3.4f, 1f),
                new Color(0.15f, 0.18f, 0.21f, 1f),
                -45, bgLayer, whiteSquareSprite);

            if (corridorSprite != null)
            {
                // Tile genuine official Arknights Rhodes Island Training Stage corridor at true 1:1 undistorted tile aspect (12.8u x 7.2u)
                const float segW = 12.8f;
                const float segH = 7.2f;
                Bounds cb = corridorSprite.bounds;
                float scaleX = segW / Mathf.Max(0.01f, cb.size.x);
                float scaleY = segH / Mathf.Max(0.01f, cb.size.y);

                float startX = originX - segW * 0.5f;
                float endX = originX + laneLength + segW * 0.5f;
                int segIndex = 0;
                for (float sx = startX; sx < endX; sx += segW)
                {
                    GameObject segGo = new GameObject("ArknightsCorridorSeg_" + segIndex);
                    segGo.transform.SetParent(envRoot.transform, false);
                    segGo.transform.position = new Vector3(sx + segW * 0.5f, baseY + 0.68f, floorZ);
                    segGo.transform.localScale = new Vector3(scaleX, scaleY, 1f);
                    segGo.layer = bgLayer;
                    SpriteRenderer sr = segGo.AddComponent<SpriteRenderer>();
                    sr.sprite = corridorSprite;
                    sr.color = Color.white;
                    sr.sortingOrder = -30;
                    segIndex++;
                }

                // Iconic Rhodes Island Center Tactical Console mounted cleanly on the tall upper wall at lane midpoint (never overlapping HUD cards)
                if (consoleSprite != null)
                {
                    Bounds mb = consoleSprite.bounds;
                    float targetH = 2.05f;
                    float mScale = targetH / Mathf.Max(0.01f, mb.size.y);
                    GameObject consoleGo = new GameObject("ArknightsCenterConsole");
                    consoleGo.transform.SetParent(envRoot.transform, false);
                    consoleGo.transform.position = new Vector3(centerX, baseY + 3.05f, floorZ - 0.1f);
                    consoleGo.transform.localScale = new Vector3(mScale, mScale, 1f);
                    consoleGo.layer = bgLayer;
                    SpriteRenderer csr = consoleGo.AddComponent<SpriteRenderer>();
                    csr.sprite = consoleSprite;
                    csr.color = new Color(0.93f, 0.95f, 0.98f, 0.92f);
                    csr.sortingOrder = -22;
                }
            }
            else
            {
                // Fallback if PNG assets have not been generated yet
                CreateBackgroundRect(
                    envRoot.transform, "LaneFloorFallback",
                    new Vector3(centerX, baseY + 0.05f, floorZ),
                    new Vector3(extendedWidth, 3.1f, 1f),
                    new Color(0.86f, 0.89f, 0.91f, 1f),
                    -30, bgLayer, whiteSquareSprite);
            }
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

        private static void BuildDebugBar(Transform canvasRoot, MatchController controller, List<FactionDefinitionSO> availableFactions)
        {
            GameObject bar = new GameObject("DebugControlBar");
            bar.transform.SetParent(canvasRoot, false);
            Image bg = bar.AddComponent<Image>();
            bg.color = new Color(0.045f, 0.058f, 0.080f, 0.90f);
            RectTransform rt = bg.rectTransform;
            rt.anchorMin = new Vector2(0.01f, 0.008f);
            rt.anchorMax = new Vector2(0.99f, 0.054f);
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

            List<FactionDefinitionSO> factions = availableFactions != null
                ? new List<FactionDefinitionSO>(availableFactions)
                : new List<FactionDefinitionSO>();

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
            bar.SetActive(false);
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
            img.color = new Color(0.14f, 0.17f, 0.22f, 1f);
            LayoutElement layoutElem = go.AddComponent<LayoutElement>();
            layoutElem.preferredWidth = 86f;
            layoutElem.flexibleWidth = 1f;

            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };

            TextMeshProUGUI txt = CreateStretchText(go.transform, "Label", 16f, TextAlignmentOptions.Center);
            txt.fontStyle = FontStyles.Bold;
            txt.color = new Color(0.90f, 0.93f, 0.97f, 1f);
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

        private static Sprite EnsureCrispSpriteAsset(string assetPath)
        {
            if (!File.Exists(assetPath)) return null;
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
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
                if (importer.mipmapEnabled)
                {
                    importer.mipmapEnabled = false;
                    changed = true;
                }
                if (importer.filterMode != FilterMode.Bilinear)
                {
                    importer.filterMode = FilterMode.Bilinear;
                    changed = true;
                }
                if (importer.textureCompression != TextureImporterCompression.Uncompressed)
                {
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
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
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static Texture2D EnsureNativeTexture2DAsset(string texPath, TextureWrapMode wrapMode)
        {
            if (!File.Exists(texPath)) return null;
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(texPath) as TextureImporter;
            if (importer != null)
            {
                bool changed = false;
                if (importer.textureType != TextureImporterType.Default)
                {
                    importer.textureType = TextureImporterType.Default;
                    changed = true;
                }
                if (!importer.alphaIsTransparency)
                {
                    importer.alphaIsTransparency = true;
                    changed = true;
                }
                if (importer.mipmapEnabled)
                {
                    importer.mipmapEnabled = false;
                    changed = true;
                }
                if (importer.filterMode != FilterMode.Bilinear)
                {
                    importer.filterMode = FilterMode.Bilinear;
                    changed = true;
                }
                if (importer.wrapMode != wrapMode)
                {
                    importer.wrapMode = wrapMode;
                    changed = true;
                }
                if (importer.textureCompression != TextureImporterCompression.Uncompressed)
                {
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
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
            return AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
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
                "Assets/_Project/Art/ArknightsNative/Gramophone",
                "Assets/_Project/Art/ArknightsNative/BattleFX",
                "Assets/_Project/Art/ArknightsNative/Stage",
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
