using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using Spine;
using Spine.Unity;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;
using ArknightsPlinko.Editor;
using ArknightsPlinko.UI;

namespace ArknightsPlinko.Editor.Spine38
{
    public static class SpineFactionAutoBuilder
    {
        private const string SpineEnemiesRoot = "Assets/_Project/Art/SpineEnemies";
        private const string SoRoot = "Assets/_Project/ScriptableObjects";
        private const string SpineMapsDir = SoRoot + "/SpineMaps";
        private const string UnitsDir = SoRoot + "/Units";
        private const string FactionsDir = SoRoot + "/Factions";
        private const string SkillsDir = SoRoot + "/Skills";
        private const string MatchesDir = SoRoot + "/Matches";
        private const string PlinkoDir = SoRoot + "/Plinko";
        private const string ScenePath = "Assets/_Project/Scenes/ArenaMain.unity";

        private sealed class EnemyMetaDto
        {
            public string enemy_id;
            public string name;
            public string enemy_level;
            public string apply_way;
            public string max_hp;
            public string atk;
            public string move_speed;
            public string attack_interval;
            public string range_radius;
        }

        private sealed class EnemyBuildRecord
        {
            public string EnemyId;
            public string DisplayName;
            public SpineAnimationMapSO MapAsset;
            public UnitDefinitionSO UnitAsset;
            public SpineAnimationSelection Selection;
        }

        [MenuItem("Tools/Arknights Plinko/4. Auto-Build Imported Spine Factions")]
        public static void AutoBuildAllImportedSpineFactions()
        {
            if (!Directory.Exists(SpineEnemiesRoot))
            {
                Debug.LogError("[SpineFactionAutoBuilder] 找不到目录：" + SpineEnemiesRoot);
                return;
            }

            SpineAssetNormalizer.NormalizeAllSpineAssets();
            EnsureDirectories();

            Dictionary<string, EnemyBuildRecord> records = ScanAndGenerateUnitAssets();
            if (records.Count == 0)
            {
                Debug.LogWarning("[SpineFactionAutoBuilder] 未在 " + SpineEnemiesRoot + " 下找到任何 *_SkeletonData.asset。请先确保已导入 spine-unity 3.8 并对 SpineEnemies 文件夹执行一次 Reimport。");
                return;
            }

            PlinkoBoardConfigSO plinkoConfig = CreateOrLoadAsset<PlinkoBoardConfigSO>(PlinkoDir + "/PlinkoConfig_Default.asset");

            Color reunionCrimson = new Color(0.84f, 0.25f, 0.22f, 1f);
            Color kazimierzGold = new Color(0.95f, 0.72f, 0.22f, 1f);

            FactionDefinitionSO reunionFaction = TryBuildReunionFaction(records, reunionCrimson);
            FactionDefinitionSO kazimierzFaction = TryBuildKazimierzFaction(records, kazimierzGold);

            AssetDatabase.SaveAssets();

            if (reunionFaction != null && kazimierzFaction != null)
            {
                MatchSetupSO defaultSetup = CreateOrLoadAsset<MatchSetupSO>(MatchesDir + "/MatchSetup_Default.asset");
                defaultSetup.leftFaction = reunionFaction;
                defaultSetup.rightFaction = kazimierzFaction;
                if (defaultSetup.plinkoConfig == null) defaultSetup.plinkoConfig = plinkoConfig;
                if (defaultSetup.laneLength <= 0f) defaultSetup.laneLength = 40f;
                if (defaultSetup.maxUnitsPerSide <= 0) defaultSetup.maxUnitsPerSide = 120;
                EditorUtility.SetDirty(defaultSetup);
                AssetDatabase.SaveAssets();

                if (!MatchValidator.Validate(defaultSetup, out List<string> errors))
                {
                    Debug.LogError("[SpineFactionAutoBuilder] MatchSetup_Default 校验失败：\n- " + string.Join("\n- ", errors));
                    return;
                }

                UpdateArenaMainScene(defaultSetup, reunionFaction, kazimierzFaction);
            }

            Debug.Log("[SpineFactionAutoBuilder] 自动装配完成！共扫描生成 " + records.Count + " 个 Spine 3.8 敌怪映射与兵种资产。"
                + (reunionFaction != null && kazimierzFaction != null
                    ? "已将「整合运动本队 VS 卡西米尔骑士团」设为默认对局并同步到 ArenaMain.unity 下拉切换框，直接按 Play 即可开打！"
                    : "（未检测到完整的整合运动/卡西米尔 8 个首发敌怪 ID，仅完成了所有已导入敌怪的映射与兵种生成。）"));
        }

        private static Dictionary<string, EnemyBuildRecord> ScanAndGenerateUnitAssets()
        {
            Dictionary<string, EnemyBuildRecord> records = new Dictionary<string, EnemyBuildRecord>(StringComparer.OrdinalIgnoreCase);
            string[] subDirs = Directory.GetDirectories(SpineEnemiesRoot);

            for (int i = 0; i < subDirs.Length; i++)
            {
                string dirPath = subDirs[i].Replace("\\", "/");
                string folderName = Path.GetFileName(dirPath);
                if (string.IsNullOrEmpty(folderName) || folderName.StartsWith("_")) continue;

                string[] skelGuids = AssetDatabase.FindAssets("t:SkeletonDataAsset", new[] { dirPath });
                if (skelGuids == null || skelGuids.Length == 0) continue;

                string skelAssetPath = AssetDatabase.GUIDToAssetPath(skelGuids[0]);
                SkeletonDataAsset skelDataAsset = AssetDatabase.LoadAssetAtPath<SkeletonDataAsset>(skelAssetPath);
                if (skelDataAsset == null) continue;

                SkeletonData skelData = skelDataAsset.GetSkeletonData(true);
                if (skelData == null)
                {
                    Debug.LogWarning("[SpineFactionAutoBuilder] 无法解析 SkeletonData：" + skelAssetPath);
                    continue;
                }

                List<string> animNames = new List<string>();
                if (skelData.Animations != null)
                {
                    for (int a = 0; a < skelData.Animations.Count; a++)
                    {
                        Spine.Animation anim = skelData.Animations.Items[a];
                        if (anim != null && !string.IsNullOrEmpty(anim.Name))
                        {
                            animNames.Add(anim.Name);
                        }
                    }
                }

                SpineAnimationSelection selection = SpineAnimationNameMatcher.Resolve(animNames);
                string detectedEvent = DetectAttackImpactEventName(skelData, selection.Attack);

                SpineAnimationMapSO mapAsset = CreateOrLoadAsset<SpineAnimationMapSO>(SpineMapsDir + "/SpineMap_" + folderName + ".asset");
                mapAsset.skeletonDataAsset = skelDataAsset;
                mapAsset.idleAnimation = selection.Idle;
                mapAsset.moveAnimation = selection.Move;
                mapAsset.attackAnimation = selection.Attack;
                mapAsset.dieAnimation = selection.Die;
                mapAsset.impactEventName = detectedEvent;
                mapAsset.defaultFacesLeft = false;
                EditorUtility.SetDirty(mapAsset);

                EnemyMetaDto meta = ReadEnemyMeta(dirPath);
                UnitDefinitionSO unitAsset = CreateOrUpdateUnitFromMeta(folderName, meta, mapAsset);

                records[folderName] = new EnemyBuildRecord
                {
                    EnemyId = folderName,
                    DisplayName = unitAsset.displayName,
                    MapAsset = mapAsset,
                    UnitAsset = unitAsset,
                    Selection = selection
                };

                Debug.Log("[SpineFactionAutoBuilder] " + folderName + " (" + unitAsset.displayName + ") -> Idle="
                    + selection.Idle + ", Move=" + selection.Move + ", Attack=" + selection.Attack + ", Die="
                    + (string.IsNullOrEmpty(selection.Die) ? "<None>" : selection.Die) + ", Event=" + detectedEvent);
            }

            return records;
        }

        private static FactionDefinitionSO TryBuildReunionFaction(Dictionary<string, EnemyBuildRecord> records, Color themeColor)
        {
            if (!records.TryGetValue("enemy_1002_nsabr", out EnemyBuildRecord t1)
                || !records.TryGetValue("enemy_1003_ncbow", out EnemyBuildRecord t2)
                || !records.TryGetValue("enemy_1006_shield", out EnemyBuildRecord t3)
                || !records.TryGetValue("enemy_1503_talula", out EnemyBuildRecord t4))
            {
                return null;
            }

            ApplyBalancedStats(t1.UnitAsset, "士兵", 1, UnitArchetype.Melee, 1, 0f, 230f, 0f, 34f, 1.9f, 1.5f, 2, 1.7f, 0.2f, 0.1f, 0f, 0.50f, themeColor);
            ApplyBalancedStats(t2.UnitAsset, "弩手", 2, UnitArchetype.Ranged, 1, 0f, 145f, 0f, 40f, 2.5f, 7.4f, 1, 1.2f, 0.12f, 0f, 14f, 0.50f, themeColor * 1.1f);
            ApplyBalancedStats(t3.UnitAsset, "重装防御者", 3, UnitArchetype.ShieldTank, 7, 60f, 2200f, 550f, 115f, 2.8f, 1.8f, 4, 1.35f, 0.45f, 0.72f, 0f, 0.56f, themeColor * 0.85f);
            ApplyBalancedStats(t4.UnitAsset, "塔露拉", 4, UnitArchetype.Boss, 15, 110f, 3900f, 250f, 275f, 2.4f, 2.5f, 5, 1.85f, 0.85f, 0.88f, 0f, 0.65f, new Color(0.95f, 0.30f, 0.20f, 1f));

            StatBuffFactionSkillSO skill = CreateOrLoadAsset<StatBuffFactionSkillSO>(SkillsDir + "/Skill_ReunionAssault.asset");
            skill.skillName = "整合突击";
            skill.ballsRequired = 10;
            skill.stackPercentPerBall = 2.2f;
            skill.baseDurationSeconds = 5f;
            skill.baseAttackBonusPercent = 22f;
            skill.stackToAttackRatio = 0.5f;
            skill.stackToDurationRatio = 0.95f;
            skill.moveSpeedBonusPercent = 18f;
            EditorUtility.SetDirty(skill);

            FactionDefinitionSO faction = CreateOrLoadAsset<FactionDefinitionSO>(FactionsDir + "/Faction_Reunion_Spine.asset");
            faction.factionId = "reunion_main";
            faction.factionName = "整合运动本队";
            faction.themeColor = themeColor;
            faction.baseMaxHp = 2500f;
            faction.factionSkill = skill;
            faction.roster = new[] { t1.UnitAsset, t2.UnitAsset, t3.UnitAsset, t4.UnitAsset };
            EditorUtility.SetDirty(faction);
            return faction;
        }

        private static FactionDefinitionSO TryBuildKazimierzFaction(Dictionary<string, EnemyBuildRecord> records, Color themeColor)
        {
            if (!records.TryGetValue("enemy_1099_nbkght", out EnemyBuildRecord t1)
                || !records.TryGetValue("enemy_1179_aruarw", out EnemyBuildRecord t2)
                || !records.TryGetValue("enemy_1102_sdkght", out EnemyBuildRecord t3)
                || !records.TryGetValue("enemy_1524_bldkgt", out EnemyBuildRecord t4))
            {
                return null;
            }

            ApplyBalancedStats(t1.UnitAsset, "无名独立骑士", 1, UnitArchetype.Melee, 1, 0f, 250f, 0f, 36f, 2.0f, 1.5f, 2, 1.75f, 0.22f, 0.12f, 0f, 0.50f, themeColor);
            ApplyBalancedStats(t2.UnitAsset, "无胄盟弩手", 2, UnitArchetype.Ranged, 2, 0f, 175f, 0f, 48f, 2.4f, 7.6f, 1, 1.25f, 0.15f, 0f, 15f, 0.50f, themeColor * 1.08f);
            ApplyBalancedStats(t3.UnitAsset, "持盾独立骑士", 3, UnitArchetype.ShieldTank, 7, 60f, 2300f, 600f, 110f, 2.8f, 1.8f, 4, 1.30f, 0.42f, 0.75f, 0f, 0.56f, themeColor * 0.85f);
            ApplyBalancedStats(t4.UnitAsset, "血骑士", 4, UnitArchetype.Boss, 15, 110f, 4100f, 350f, 285f, 2.5f, 2.2f, 5, 1.80f, 0.85f, 0.90f, 0f, 0.66f, new Color(0.95f, 0.22f, 0.32f, 1f));

            StatBuffFactionSkillSO skill = CreateOrLoadAsset<StatBuffFactionSkillSO>(SkillsDir + "/Skill_KnightGlory.asset");
            skill.skillName = "骑士荣光";
            skill.ballsRequired = 10;
            skill.stackPercentPerBall = 2.2f;
            skill.baseDurationSeconds = 5f;
            skill.baseAttackBonusPercent = 20f;
            skill.stackToAttackRatio = 0.55f;
            skill.stackToDurationRatio = 0.95f;
            skill.moveSpeedBonusPercent = 20f;
            EditorUtility.SetDirty(skill);

            FactionDefinitionSO faction = CreateOrLoadAsset<FactionDefinitionSO>(FactionsDir + "/Faction_Kazimierz_Spine.asset");
            faction.factionId = "kazimierz_knights";
            faction.factionName = "卡西米尔骑士团";
            faction.themeColor = themeColor;
            faction.baseMaxHp = 2500f;
            faction.factionSkill = skill;
            faction.flagshipSprite = EnsureLogoSprite(SpineEnemiesRoot + "/_CampLogos/logo_kazimierz.png");
            faction.roster = new[] { t1.UnitAsset, t2.UnitAsset, t3.UnitAsset, t4.UnitAsset };
            EditorUtility.SetDirty(faction);
            return faction;
        }

        private static void UpdateArenaMainScene(MatchSetupSO defaultSetup, FactionDefinitionSO leftSpineFaction, FactionDefinitionSO rightSpineFaction)
        {
            if (!File.Exists(ScenePath))
            {
                Debug.LogWarning("[SpineFactionAutoBuilder] 未找到场景 " + ScenePath + "，请先运行菜单 2 生成 ArenaMain.unity。");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            MatchController controller = UnityEngine.Object.FindObjectOfType<MatchController>();
            if (controller != null)
            {
                SerializedObject ctrlSo = new SerializedObject(controller);
                SerializedProperty setupProp = ctrlSo.FindProperty("defaultMatchSetup");
                if (setupProp != null) setupProp.objectReferenceValue = defaultSetup;
                ctrlSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(controller);
            }

            DebugControlBarUI debugBar = UnityEngine.Object.FindObjectOfType<DebugControlBarUI>();
            if (debugBar != null)
            {
                List<FactionDefinitionSO> allFactions = new List<FactionDefinitionSO>
                {
                    leftSpineFaction,
                    rightSpineFaction
                };

                string[] factionGuids = AssetDatabase.FindAssets("t:FactionDefinitionSO", new[] { FactionsDir });
                for (int i = 0; i < factionGuids.Length; i++)
                {
                    FactionDefinitionSO f = AssetDatabase.LoadAssetAtPath<FactionDefinitionSO>(AssetDatabase.GUIDToAssetPath(factionGuids[i]));
                    if (f != null && !allFactions.Contains(f))
                    {
                        allFactions.Add(f);
                    }
                }

                SerializedObject barSo = new SerializedObject(debugBar);
                SerializedProperty listProp = barSo.FindProperty("availableFactions");
                if (listProp != null && listProp.isArray)
                {
                    listProp.arraySize = allFactions.Count;
                    for (int i = 0; i < allFactions.Count; i++)
                    {
                        listProp.GetArrayElementAtIndex(i).objectReferenceValue = allFactions[i];
                    }
                    barSo.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(debugBar);
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                Debug.LogError("[SpineFactionAutoBuilder] 保存场景失败：" + ScenePath);
            }
        }

        private static UnitDefinitionSO CreateOrUpdateUnitFromMeta(string enemyId, EnemyMetaDto meta, SpineAnimationMapSO mapAsset)
        {
            UnitDefinitionSO unit = CreateOrLoadAsset<UnitDefinitionSO>(UnitsDir + "/Unit_" + enemyId + ".asset");
            string name = meta != null && !string.IsNullOrEmpty(meta.name) ? meta.name : enemyId;
            string level = meta != null ? (meta.enemy_level ?? string.Empty) : string.Empty;

            float rawHp = ParseFloat(meta != null ? meta.max_hp : null, 2500f);
            float rawAtk = ParseFloat(meta != null ? meta.atk : null, 300f);
            float rawMove = ParseFloat(meta != null ? meta.move_speed : null, 0.8f);
            float rawInterval = ParseFloat(meta != null ? meta.attack_interval : null, 2.2f);
            float rawRange = ParseFloat(meta != null ? meta.range_radius : null, 0f);

            bool isBoss = string.Equals(level, "BOSS", StringComparison.OrdinalIgnoreCase);
            bool isElite = string.Equals(level, "ELITE", StringComparison.OrdinalIgnoreCase);
            bool applyRanged = meta != null && string.Equals(meta.apply_way, "RANGED", StringComparison.OrdinalIgnoreCase);
            bool isRanged = (applyRanged || rawRange >= 1.5f) && !isBoss;
            bool isShield = name.Contains("盾") || name.Contains("重装") || name.Contains("防御者");

            UnitArchetype arch = isBoss
                ? UnitArchetype.Boss
                : isShield
                    ? UnitArchetype.ShieldTank
                    : isRanged
                        ? UnitArchetype.Ranged
                        : UnitArchetype.Melee;

            int tier = isBoss ? 4 : isElite ? 3 : isRanged ? 2 : 1;
            int cost = tier == 4 ? 15 : tier == 3 ? 7 : tier == 2 ? 2 : 1;
            float unlock = tier == 4 ? 110f : tier == 3 ? 60f : 0f;

            // Normalize raw Arknights numbers into the 2500-HP base simulator scale while preserving relative traits
            float simHp = Mathf.Clamp(rawHp * (isBoss ? 0.10f : isElite ? 0.22f : 0.12f), 140f, 4500f);
            float simShield = isShield ? Mathf.Round(simHp * 0.25f) : (isBoss ? 250f : 0f);
            float simAtk = Mathf.Clamp(rawAtk * (isBoss ? 0.18f : isElite ? 0.16f : 0.14f), 28f, 320f);
            float simInterval = Mathf.Clamp(rawInterval, 1.0f, 4.0f);
            float simRange = isRanged ? Mathf.Clamp(rawRange * 2.5f, 5.5f, 9.0f) : (isBoss && rawRange > 0f ? Mathf.Clamp(rawRange, 2.0f, 3.5f) : 1.6f);
            float simSpeed = Mathf.Clamp(rawMove * 1.9f, 1.0f, 2.6f);
            float simScale = isBoss ? 0.65f : isElite ? 0.56f : 0.50f;

            ApplyBalancedStats(
                unit, name, tier, arch, cost, unlock,
                Mathf.Round(simHp), simShield, Mathf.Round(simAtk), simInterval, simRange,
                isBoss ? 5 : isElite ? 3 : 1,
                simSpeed, isBoss ? 0.8f : isElite ? 0.4f : 0.18f, isBoss ? 0.88f : isShield ? 0.72f : 0.1f,
                isRanged ? 14f : 0f, simScale, Color.white);

            unit.unitId = enemyId;
            unit.spineAnimationMap = mapAsset;
            EditorUtility.SetDirty(unit);
            return unit;
        }

        private static void ApplyBalancedStats(
            UnitDefinitionSO u, string displayName, int tier, UnitArchetype arch, int ballCost, float unlockSec,
            float hp, float shield, float atk, float interval, float range, int maxTargets,
            float speed, float kbForce, float kbResist, float projSpeed, float visualScale, Color placeholderColor)
        {
            u.displayName = displayName;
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
            u.visualScale = visualScale;
            u.placeholderColor = placeholderColor;
            EditorUtility.SetDirty(u);
        }

        private static string DetectAttackImpactEventName(SkeletonData data, string attackAnimName)
        {
            if (data != null && !string.IsNullOrEmpty(attackAnimName))
            {
                Spine.Animation anim = data.FindAnimation(attackAnimName);
                if (anim != null && anim.Timelines != null)
                {
                    foreach (Timeline timeline in anim.Timelines)
                    {
                        EventTimeline evtTimeline = timeline as EventTimeline;
                        if (evtTimeline == null || evtTimeline.Events == null) continue;
                        for (int i = 0; i < evtTimeline.Events.Length; i++)
                        {
                            if (evtTimeline.Events[i] != null
                                && evtTimeline.Events[i].Data != null
                                && !string.IsNullOrEmpty(evtTimeline.Events[i].Data.Name))
                            {
                                return evtTimeline.Events[i].Data.Name;
                            }
                        }
                    }
                }
            }
            return "OnAttack";
        }

        private static EnemyMetaDto ReadEnemyMeta(string enemyDir)
        {
            string metaPath = enemyDir + "/enemy_meta.json";
            if (!File.Exists(metaPath)) return null;
            try
            {
                string raw = File.ReadAllText(metaPath);
                return new EnemyMetaDto
                {
                    enemy_id = ExtractJsonScalar(raw, "enemy_id"),
                    name = ExtractJsonScalar(raw, "name"),
                    enemy_level = ExtractJsonScalar(raw, "enemy_level"),
                    apply_way = ExtractJsonScalar(raw, "apply_way"),
                    max_hp = ExtractJsonScalar(raw, "max_hp"),
                    atk = ExtractJsonScalar(raw, "atk"),
                    move_speed = ExtractJsonScalar(raw, "move_speed"),
                    attack_interval = ExtractJsonScalar(raw, "attack_interval"),
                    range_radius = ExtractJsonScalar(raw, "range_radius")
                };
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static string ExtractJsonScalar(string json, string fieldName)
        {
            if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(fieldName)) return string.Empty;
            string pattern = "\"" + Regex.Escape(fieldName) + "\"\\s*:\\s*(?:\"([^\"]*)\"|([-+]?[0-9]+(?:\\.[0-9]+)?))";
            Match m = Regex.Match(json, pattern);
            if (!m.Success) return string.Empty;
            return m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
        }

        private static Sprite EnsureLogoSprite(string assetPath)
        {
            if (!File.Exists(assetPath)) return null;
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static float ParseFloat(string raw, float fallback)
        {
            if (string.IsNullOrEmpty(raw)) return fallback;
            return float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)
                ? parsed
                : fallback;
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
            string[] dirs = { SpineMapsDir, UnitsDir, FactionsDir, SkillsDir, MatchesDir, PlinkoDir };
            for (int i = 0; i < dirs.Length; i++)
            {
                if (!Directory.Exists(dirs[i])) Directory.CreateDirectory(dirs[i]);
            }
            AssetDatabase.Refresh();
        }
    }
}
