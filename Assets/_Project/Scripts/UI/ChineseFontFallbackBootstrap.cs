using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;

namespace ArknightsPlinko.UI
{
    /// <summary>
    /// 在运行期自动为 TextMeshPro 挂载系统自带中文字体动态回退（Dynamic SDF），
    /// 解决默认 LiberationSans SDF 无法渲染中文（显示 □□）的问题，且不向仓库提交任何系统字体文件。
    /// </summary>
    public static class ChineseFontFallbackBootstrap
    {
        private static readonly string[] PreferredFontFileNames =
        {
            "deng.ttf",
            "dengb.ttf",
            "simhei.ttf",
            "msyh.ttc",
            "msyhbd.ttc",
            "simsun.ttc",
            "simkai.ttf",
            "notosanssc-regular.otf",
            "notosanscjk-regular.ttc",
            "pingfang.ttc"
        };

        private const string RuntimeName = "RuntimeChineseFallback_OS";

        // A script reload drops static C# fields. TMP_Settings and its FontAssets
        // can outlive the domain, so the fallback list is the ownership record.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void RegisterRuntimeChineseFallback()
        {
            var fallbacks = TMP_Settings.fallbackFontAssets;
            if (fallbacks == null || Prune(fallbacks, keepHealthy: true)) return;

            string[] osPaths = Font.GetPathsToOSFonts();
            if (osPaths == null || osPaths.Length == 0) return;

            foreach (string path in CollectCandidatePaths(osPaths))
            {
                var osFont = new Font(path) { hideFlags = HideFlags.DontSave };
                TMP_FontAsset fallback = TMP_FontAsset.CreateFontAsset(osFont);
                if (fallback == null)
                {
                    UnityEngine.Object.Destroy(osFont);
                    continue;
                }

                fallback.name = RuntimeName;
                fallback.hideFlags = HideFlags.DontSave;
                fallback.material.hideFlags = HideFlags.DontSave;
                ProtectAtlases(fallback);
                fallbacks.Add(fallback);
#if !UNITY_EDITOR
                Application.quitting -= Cleanup;
                Application.quitting += Cleanup;
#endif
                return;
            }
        }

        private static bool Owned(TMP_FontAsset font) =>
            font != null && font.name == RuntimeName && (font.hideFlags & HideFlags.DontSave) == HideFlags.DontSave;

        private static bool ProtectAtlases(TMP_FontAsset font)
        {
            var pages = font.atlasTextures;
            if (font.sourceFontFile == null || font.material == null || pages == null ||
                pages.Length < font.atlasTextureCount) return false;

            // The array may have spare slots. A new first page is valid at 0 x 0.
            for (int i = 0; i < font.atlasTextureCount; ++i)
            {
                if (pages[i] == null) return false;
                pages[i].hideFlags = HideFlags.DontSave;
            }
            return font.material.mainTexture == pages[0];
        }

        private static bool Prune(List<TMP_FontAsset> fallbacks, bool keepHealthy)
        {
            TMP_FontAsset current = null;
            for (int i = fallbacks.Count - 1; i >= 0; --i)
            {
                var font = fallbacks[i];
                if (font == null) { fallbacks.RemoveAt(i); continue; }
                if (!Owned(font)) continue;
                if (keepHealthy && current == null && ProtectAtlases(font))
                {
                    current = font;
                    continue;
                }

                fallbacks.RemoveAt(i);
                if (font == current) continue;
                // TMP creates separate native objects for the material and each
                // additional atlas. Destroying only the FontAsset leaves them alive.
                var textures = font.atlasTextures;
                var material = font.material;
                var source = font.sourceFontFile;
                UnityEngine.Object.DestroyImmediate(font);
                if (material != null) UnityEngine.Object.DestroyImmediate(material);
                if (textures != null)
                    foreach (var texture in textures)
                        if (texture != null) UnityEngine.Object.DestroyImmediate(texture);
                if (source != null) UnityEngine.Object.DestroyImmediate(source);
            }
            return current != null;
        }

        private static void Cleanup()
        {
            var fallbacks = TMP_Settings.fallbackFontAssets;
            if (fallbacks != null) Prune(fallbacks, keepHealthy: false);
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        private static void WatchPlayMode()
        {
            // Install on every domain reload, including recompiles during Play.
            UnityEditor.EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            UnityEditor.EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += ProtectBeforeReload;
            if (UnityEditor.EditorApplication.isPlaying)
                UnityEditor.EditorApplication.delayCall += RestoreAfterReload;
        }

        private static void ProtectBeforeReload()
        {
            if (!UnityEditor.EditorApplication.isPlaying) return;
            var fallbacks = TMP_Settings.fallbackFontAssets;
            if (fallbacks == null) return;
            foreach (var font in fallbacks)
                if (Owned(font)) ProtectAtlases(font);
        }

        private static void RestoreAfterReload()
        {
            if (UnityEditor.EditorApplication.isPlaying) RegisterRuntimeChineseFallback();
        }

        private static void OnPlayModeStateChanged(UnityEditor.PlayModeStateChange state)
        {
            // ExitingPlayMode still renders the last canvas. Wait for the scene to
            // close, and also sweep on entry to recover from an interrupted session.
            if (state == UnityEditor.PlayModeStateChange.EnteredEditMode ||
                state == UnityEditor.PlayModeStateChange.ExitingEditMode) Cleanup();
        }
#endif

        private static List<string> CollectCandidatePaths(string[] osPaths)
        {
            List<string> ordered = new List<string>();
            for (int p = 0; p < PreferredFontFileNames.Length; p++)
            {
                string target = PreferredFontFileNames[p];
                for (int i = 0; i < osPaths.Length; i++)
                {
                    string fileName = Path.GetFileName(osPaths[i]);
                    if (string.Equals(fileName, target, StringComparison.OrdinalIgnoreCase))
                    {
                        ordered.Add(osPaths[i]);
                    }
                }
            }
            return ordered;
        }
    }
}
