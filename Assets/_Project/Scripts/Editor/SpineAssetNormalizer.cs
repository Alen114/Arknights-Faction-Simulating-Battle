using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ArknightsPlinko.Editor
{
    public static class SpineAssetNormalizer
    {
        private const string SpineEnemiesRoot = "Assets/_Project/Art/SpineEnemies";

        [MenuItem("Tools/Arknights Plinko/3. Normalize Spine 3.8 Assets")]
        public static void NormalizeAllSpineAssets()
        {
            if (!Directory.Exists(SpineEnemiesRoot))
            {
                Directory.CreateDirectory(SpineEnemiesRoot);
                AssetDatabase.Refresh();
                Debug.Log("[SpineAssetNormalizer] 已创建目录 " + SpineEnemiesRoot + "，请将 Ark-Unpacker 解包文件放入子目录后再运行。");
                return;
            }

            int renamedAtlasCount = 0;
            int renamedSkelCount = 0;
            int textureFixedCount = 0;
            int materialFixedCount = 0;

            string[] atlasFiles = Directory.GetFiles(SpineEnemiesRoot, "*.atlas", SearchOption.AllDirectories);
            for (int i = 0; i < atlasFiles.Length; i++)
            {
                string src = atlasFiles[i].Replace("\\", "/");
                string dst = GetNormalizedAtlasPath(src);
                if (MoveFileWithMeta(src, dst))
                {
                    renamedAtlasCount++;
                }
            }

            string[] skelFiles = Directory.GetFiles(SpineEnemiesRoot, "*.skel", SearchOption.AllDirectories);
            for (int i = 0; i < skelFiles.Length; i++)
            {
                string src = skelFiles[i].Replace("\\", "/");
                string dst = GetNormalizedSkelPath(src);
                if (MoveFileWithMeta(src, dst))
                {
                    renamedSkelCount++;
                }
            }

            AssetDatabase.Refresh();

            string[] texGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { SpineEnemiesRoot });
            for (int i = 0; i < texGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(texGuids[i]);
                TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;
                bool changed = false;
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
                    textureFixedCount++;
                }
            }

            Shader spineShader = Shader.Find("Spine/Skeleton");
            if (spineShader != null)
            {
                string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { SpineEnemiesRoot });
                for (int i = 0; i < matGuids.Length; i++)
                {
                    Material mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(matGuids[i]));
                    if (mat != null && mat.shader != spineShader)
                    {
                        mat.shader = spineShader;
                        EditorUtility.SetDirty(mat);
                        materialFixedCount++;
                    }
                }
                AssetDatabase.SaveAssets();
            }

            Debug.Log("[SpineAssetNormalizer] 规范化完成：重命名 .atlas=" + renamedAtlasCount + "，重命名 .skel=" + renamedSkelCount + "，修正贴图=" + textureFixedCount + "，修正 Spine/Skeleton 材质=" + materialFixedCount + "。");
        }

        private static bool MoveFileWithMeta(string src, string dst)
        {
            if (src == dst || File.Exists(dst)) return false;
            File.Move(src, dst);
            string srcMeta = src + ".meta";
            string dstMeta = dst + ".meta";
            if (File.Exists(srcMeta) && !File.Exists(dstMeta))
            {
                File.Move(srcMeta, dstMeta);
            }
            return true;
        }

        public static string GetNormalizedAtlasPath(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath)) return assetPath;
            if (assetPath.EndsWith(".atlas.txt", StringComparison.OrdinalIgnoreCase)) return assetPath;
            if (assetPath.EndsWith(".atlas", StringComparison.OrdinalIgnoreCase)) return assetPath + ".txt";
            return assetPath;
        }

        public static string GetNormalizedSkelPath(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath)) return assetPath;
            if (assetPath.EndsWith(".skel.bytes", StringComparison.OrdinalIgnoreCase)) return assetPath;
            if (assetPath.EndsWith(".skel", StringComparison.OrdinalIgnoreCase)) return assetPath + ".bytes";
            return assetPath;
        }
    }
}
