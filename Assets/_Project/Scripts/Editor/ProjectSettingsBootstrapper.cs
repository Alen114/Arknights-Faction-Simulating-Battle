using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ArknightsPlinko.Editor
{
    [InitializeOnLoad]
    public static class ProjectSettingsBootstrapper
    {
        public const int LayerPlinkoBoardLeft = 8;
        public const int LayerPlinkoBallLeft = 9;
        public const int LayerPlinkoBoardRight = 10;
        public const int LayerPlinkoBallRight = 11;
        public const int LayerBattleBackground = 12;
        public const int LayerBattleUnit = 13;
        public const int LayerBattleVfx = 14;

        private const string SpineDefineSymbol = "SPINE_38_ENABLED";

        private static readonly Dictionary<int, string> RequiredLayers = new Dictionary<int, string>
        {
            { LayerPlinkoBoardLeft, "PlinkoBoardLeft" },
            { LayerPlinkoBallLeft, "PlinkoBallLeft" },
            { LayerPlinkoBoardRight, "PlinkoBoardRight" },
            { LayerPlinkoBallRight, "PlinkoBallRight" },
            { LayerBattleBackground, "BattleBackground" },
            { LayerBattleUnit, "BattleUnit" },
            { LayerBattleVfx, "BattleVfx" }
        };

        static ProjectSettingsBootstrapper()
        {
            SyncSpineDefineSymbol();
        }

        [MenuItem("Tools/Arknights Plinko/1. Apply Project Layers & Physics")]
        public static void ApplyProjectSettings()
        {
            ConfigureLayers();
            ConfigurePhysics2DMatrix();
            ConfigureTimeAndColorSpace();
            SyncSpineDefineSymbol();
            AssetDatabase.SaveAssets();
            Debug.Log("[ArknightsPlinko] 已完成 Layer 8-14、Physics2D 隔离矩阵、Gamma 色彩空间与 FixedTimestep=0.02s 配置。");
        }

        public static void ConfigureLayers()
        {
            UnityEngine.Object[] tagManagerAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (tagManagerAssets == null || tagManagerAssets.Length == 0)
            {
                Debug.LogError("[ArknightsPlinko] 无法加载 ProjectSettings/TagManager.asset。");
                return;
            }

            SerializedObject serializedTagManager = new SerializedObject(tagManagerAssets[0]);
            SerializedProperty layersProp = serializedTagManager.FindProperty("layers");
            if (layersProp == null || !layersProp.isArray)
            {
                return;
            }

            foreach (KeyValuePair<int, string> kvp in RequiredLayers)
            {
                if (kvp.Key < layersProp.arraySize)
                {
                    layersProp.GetArrayElementAtIndex(kvp.Key).stringValue = kvp.Value;
                }
            }

            serializedTagManager.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void ConfigurePhysics2DMatrix()
        {
            int[] managedLayers =
            {
                LayerPlinkoBoardLeft,
                LayerPlinkoBallLeft,
                LayerPlinkoBoardRight,
                LayerPlinkoBallRight,
                LayerBattleBackground,
                LayerBattleUnit,
                LayerBattleVfx
            };

            for (int i = 0; i < managedLayers.Length; i++)
            {
                int layerA = managedLayers[i];
                for (int layerB = 0; layerB < 32; layerB++)
                {
                    Physics2D.IgnoreLayerCollision(layerA, layerB, true);
                }
            }

            Physics2D.IgnoreLayerCollision(LayerPlinkoBoardLeft, LayerPlinkoBallLeft, false);
            Physics2D.IgnoreLayerCollision(LayerPlinkoBallLeft, LayerPlinkoBallLeft, false);
            Physics2D.IgnoreLayerCollision(LayerPlinkoBoardRight, LayerPlinkoBallRight, false);
            Physics2D.IgnoreLayerCollision(LayerPlinkoBallRight, LayerPlinkoBallRight, false);
        }

        public static void ConfigureTimeAndColorSpace()
        {
            PlayerSettings.colorSpace = ColorSpace.Gamma;
            Time.fixedDeltaTime = 0.02f;
            Time.maximumDeltaTime = 0.06f;

            UnityEngine.Object[] timeManagerAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TimeManager.asset");
            if (timeManagerAssets != null && timeManagerAssets.Length > 0)
            {
                SerializedObject so = new SerializedObject(timeManagerAssets[0]);
                SerializedProperty fixedProp = so.FindProperty("Fixed Timestep");
                SerializedProperty maxProp = so.FindProperty("Maximum Allowed Timestep");
                if (fixedProp != null) fixedProp.floatValue = 0.02f;
                if (maxProp != null) maxProp.floatValue = 0.06f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        public static void SyncSpineDefineSymbol()
        {
            bool hasSpineRuntime = Directory.Exists(Path.Combine(Application.dataPath, "Spine", "Runtime"));
            BuildTargetGroup targetGroup = EditorUserBuildSettings.selectedBuildTargetGroup;
            if (targetGroup == BuildTargetGroup.Unknown)
            {
                targetGroup = BuildTargetGroup.Standalone;
            }

            string rawDefines = PlayerSettings.GetScriptingDefineSymbolsForGroup(targetGroup) ?? string.Empty;
            List<string> defines = rawDefines
                .Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(d => d.Trim())
                .Distinct()
                .ToList();

            bool currentlyDefined = defines.Contains(SpineDefineSymbol);
            if (hasSpineRuntime && !currentlyDefined)
            {
                defines.Add(SpineDefineSymbol);
                PlayerSettings.SetScriptingDefineSymbolsForGroup(targetGroup, string.Join(";", defines));
            }
            else if (!hasSpineRuntime && currentlyDefined)
            {
                defines.Remove(SpineDefineSymbol);
                PlayerSettings.SetScriptingDefineSymbolsForGroup(targetGroup, string.Join(";", defines));
            }
        }
    }
}
