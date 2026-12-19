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

        private static TMP_FontAsset _runtimeFallback;
        private static Font _runtimeOsFont;
        private static bool _hookedCleanup;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void RegisterRuntimeChineseFallback()
        {
            if (_runtimeFallback != null)
            {
                EnsureAttached(_runtimeFallback);
                return;
            }

            List<TMP_FontAsset> fallbacks = TMP_Settings.fallbackFontAssets;
            if (fallbacks == null) return;

            string[] osPaths = Font.GetPathsToOSFonts();
            if (osPaths == null || osPaths.Length == 0) return;

            List<string> candidates = CollectCandidatePaths(osPaths);
            for (int i = 0; i < candidates.Count; i++)
            {
                Font osFont = new Font(candidates[i]);
                osFont.hideFlags = HideFlags.DontSave;

                TMP_FontAsset fallback = TMP_FontAsset.CreateFontAsset(osFont);
                if (fallback != null)
                {
                    fallback.name = "RuntimeChineseFallback_OS";
                    fallback.hideFlags = HideFlags.DontSave;
                    if (fallback.material != null) fallback.material.hideFlags = HideFlags.DontSave;
                    if (fallback.atlasTextures != null)
                    {
                        for (int t = 0; t < fallback.atlasTextures.Length; t++)
                        {
                            if (fallback.atlasTextures[t] != null) fallback.atlasTextures[t].hideFlags = HideFlags.DontSave;
                        }
                    }

                    _runtimeOsFont = osFont;
                    _runtimeFallback = fallback;
                    EnsureAttached(fallback);
                    HookCleanupOnce();
                    return;
                }

                UnityEngine.Object.Destroy(osFont);
            }
        }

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

        private static void EnsureAttached(TMP_FontAsset fallback)
        {
            List<TMP_FontAsset> fallbacks = TMP_Settings.fallbackFontAssets;
            if (fallbacks == null) return;
            fallbacks.RemoveAll(f => f == null);
            if (!fallbacks.Contains(fallback))
            {
                fallbacks.Add(fallback);
            }
        }

        private static void HookCleanupOnce()
        {
            if (_hookedCleanup) return;
            _hookedCleanup = true;
            Application.quitting += Cleanup;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
#endif
        }

#if UNITY_EDITOR
        private static void OnPlayModeStateChanged(UnityEditor.PlayModeStateChange state)
        {
            if (state == UnityEditor.PlayModeStateChange.ExitingPlayMode)
            {
                Cleanup();
            }
        }
#endif

        private static void Cleanup()
        {
            List<TMP_FontAsset> fallbacks = TMP_Settings.fallbackFontAssets;
            if (fallbacks != null && _runtimeFallback != null)
            {
                fallbacks.Remove(_runtimeFallback);
            }

            if (_runtimeFallback != null)
            {
                UnityEngine.Object.DestroyImmediate(_runtimeFallback);
                _runtimeFallback = null;
            }

            if (_runtimeOsFont != null)
            {
                UnityEngine.Object.DestroyImmediate(_runtimeOsFont);
                _runtimeOsFont = null;
            }
        }
    }
}
