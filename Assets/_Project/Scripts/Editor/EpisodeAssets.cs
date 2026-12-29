using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;
using ArknightsPlinko.UI;
using Object = UnityEngine.Object;

namespace ArknightsPlinko.Editor
{
    // Each episode owns its mutable graph. Only references outside Data (art, audio,
    // SkeletonDataAsset, etc.) are intentionally shared with the source.
    [InitializeOnLoad]
    public static class EpisodeAssets
    {
        public const string Root = "Assets/_Project/ScriptableObjects/Resources/Episodes";
        public const string FirstPath = Root + "/EP01/MatchSetup_EP01.asset";
        private const string Legacy = "Assets/_Project/ScriptableObjects/Matches/MatchSetup_Default.asset";
        private const string Menu = "Tools/Arknights Plinko/Episodes/";

        static EpisodeAssets()
        {
            DebugControlBarUI.SaveEpisode = SaveNext;
        }

        [MenuItem(Menu + "另存为新一期 (当前对局或选中配置)")]
        public static void SaveCurrent()
        {
            var controller = Object.FindObjectOfType<MatchController>();
            var source = Application.isPlaying && controller != null ? controller.PlayingSetup : Selection.activeObject as MatchSetupSO;
            if (source == null && controller != null) source = controller.DefaultSetup;
            if (source == null) source = AssetDatabase.LoadAssetAtPath<MatchSetupSO>(FirstPath);
            if (source == null) source = AssetDatabase.LoadAssetAtPath<MatchSetupSO>(Legacy);
            var saved = SaveNext(source);
            if (Application.isPlaying && controller != null && saved != null)
                controller.StartMatch(saved);
        }

        public static MatchSetupSO SaveNext(MatchSetupSO source)
        {
            int next = 1;
            if (AssetDatabase.IsValidFolder(Root))
            {
                foreach (string directory in AssetDatabase.GetSubFolders(Root))
                {
                    string name = Path.GetFileName(directory);
                    if (name.StartsWith("EP") && int.TryParse(name.Substring(2), out int number))
                        next = Math.Max(next, number + 1);
                }
            }
            var saved = Create(source, next);
            Selection.activeObject = saved;
            EditorGUIUtility.PingObject(saved);
            Debug.Log("已独立保存 " + saved.EpisodeLabel + "  " + AssetDatabase.GetAssetPath(saved), saved);
            return saved;
        }

        // Also used once during migration. Never update an existing episode in place.
        public static MatchSetupSO Create(MatchSetupSO source, int number)
        {
            if (number < 1) throw new ArgumentOutOfRangeException(nameof(number));
            if (!MatchValidator.Validate(source, out var errors))
                throw new ArgumentException(string.Join("\n", errors));
            string id = "EP" + number.ToString("D2");
            EnsureFolder(Root);
            string folder = Root + "/" + id;
            if (Directory.Exists(folder) || File.Exists(folder) || AssetDatabase.IsValidFolder(folder))
                throw new IOException(folder + " 已存在，请另存新一期。");
            string guid = AssetDatabase.CreateFolder(Root, id);
            if (string.IsNullOrEmpty(guid) || AssetDatabase.GUIDToAssetPath(guid) != folder)
                throw new IOException("无法创建 " + folder);

            try
            {
                var match = Object.Instantiate(source);
                match.name = "MatchSetup_" + id;
                match.episodeNumber = number;
                match.episodeTitle = "";
                match.leftFaction = new SideCopy(folder, "Left").Copy(source.leftFaction);
                match.rightFaction = new SideCopy(folder, "Right").Copy(source.rightFaction);
                match.plinkoConfig = Object.Instantiate(source.plinkoConfig);
                match.plinkoConfig.name = "Plinko_" + id;
                Write(match.plinkoConfig, folder);
                if (!MatchValidator.Validate(match, out var result))
                    throw new InvalidOperationException(string.Join("\n", result));
                Write(match, folder);
                return match;
            }
            catch
            {
                // Roll back only the directory just created by this invocation.
                if (AssetDatabase.AssetPathToGUID(folder) == guid) AssetDatabase.DeleteAsset(folder);
                throw;
            }
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = path.Substring(0, path.LastIndexOf('/'));
            EnsureFolder(parent);
            if (string.IsNullOrEmpty(AssetDatabase.CreateFolder(parent, Path.GetFileName(path))))
                throw new IOException("无法创建 " + path);
        }

        private static void Write(ScriptableObject asset, string folder)
        {
            string path = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + asset.name + ".asset");
            AssetDatabase.CreateAsset(asset, path);
            if (!AssetDatabase.Contains(asset)) throw new IOException("无法写入 " + path);
        }

        private sealed class SideCopy
        {
            private readonly string folder;
            private readonly Dictionary<ScriptableObject, ScriptableObject> copies =
                new Dictionary<ScriptableObject, ScriptableObject>();
            private readonly HashSet<ScriptableObject> visiting = new HashSet<ScriptableObject>();

            public SideCopy(string parent, string side)
            {
                folder = parent + "/" + side;
                EnsureFolder(folder);
            }

            public T Copy<T>(T source) where T : ScriptableObject
            {
                if (source == null) return null;
                if (copies.TryGetValue(source, out var existing)) return (T)existing;
                if (!visiting.Add(source)) throw new InvalidOperationException("配置循环引用 " + source.name);
                var copy = Object.Instantiate(source);
                copy.name = source.name;
                // Rebind before writing the parent. This covers nested lists (traits),
                // hand-picked Spine maps, skill drones, unit summons and boss parameters.
                var serialized = new SerializedObject(copy);
                var property = serialized.GetIterator();
                while (property.Next(true))
                {
                    if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
                    var child = property.objectReferenceValue as ScriptableObject;
                    if (child == null || (child.GetType().Assembly != typeof(MatchSetupSO).Assembly &&
                        !(child is UnitTraitSO) && !(child is FactionSkillSO))) continue;
                    property.objectReferenceValue = Copy(child);
                }
                serialized.ApplyModifiedPropertiesWithoutUndo();
                if (copy is UnitDefinitionSO unit)
                {
                    if (unit.ability == UnitAbility.Skullshatterer && unit.skullSettings == null)
                        unit.skullSettings = NewSettings<SkullSettingsSO>("SkullSettings");
                    if (unit.ability == UnitAbility.BloodKnight && unit.bloodKnightSettings == null)
                        unit.bloodKnightSettings = NewSettings<BloodKnightSettingsSO>("BloodKnightSettings");
                }
                Write(copy, folder);
                visiting.Remove(source);
                copies.Add(source, copy);
                return copy;
            }

            private T NewSettings<T>(string name) where T : ScriptableObject
            {
                T settings = ScriptableObject.CreateInstance<T>();
                settings.name = name;
                Write(settings, folder);
                return settings;
            }
        }
    }
}
