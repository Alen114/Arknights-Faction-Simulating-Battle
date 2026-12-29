using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using ArknightsPlinko.Visual;

namespace ArknightsPlinko.Editor
{
    public static class BossFxImporter
    {


#pragma warning disable 0649 // Populated from the local recipe by JsonUtility.
        [Serializable] private class Recipe { public Effect[] effects; public MeshData[] meshes; public Surface[] materials; public TextureMode[] textureModes; }
        [Serializable] private class TextureMode { public string name; public int u, v; }
        [Serializable] private class Effect { public string name; public Node[] nodes; public Channel[] motion; }
        [Serializable] private class MeshData { public string name; public Vector3[] vertices; public Vector2[] uv; public Color[] colors; public int[] indices; }
        [Serializable] private class Node
        {
            public string name, ps, trail;
            public int parent, material, trailMaterial, mesh, order;
            public int shapeMeshPlusOne;
            public float lineWidth;
            public bool active, enabled;
            public Vector3 localPosition, localScale;
            public Quaternion localRotation;
            public ParticleSettings particleRenderer;
        }
        [Serializable] private class ParticleSettings
        {
            public int renderMode, renderAlignment, sortMode;
            public bool useCustomVertexStreams;
            public int[] vertexStreams;
            public float minParticleSize, maxParticleSize, velocityScale, lengthScale;
            public Vector3 pivot, flip;
        }
        [Serializable] private class Surface
        {
            public string name, shader;
            public Slot[] slots;
            public Scalar[] floats;
            public Tint[] colors;
        }
        [Serializable] private class Slot { public string prop, name; public Vector2 scale, offset; }
        [Serializable] private class Scalar { public string prop; public float value; }
        [Serializable] private class Tint { public string prop; public Color value; }
        [Serializable] private class Channel
        {
            public int target, component;
            public string prop;
            public float duration;
            public bool loop;
            public float[] samples;
        }
#pragma warning restore 0649

        [MenuItem("Tools/Arknights Plinko/Rebuild local boss effects")]
        public static void Build() => BuildSet("BossFX");

        [MenuItem("Tools/Arknights Plinko/Rebuild local Dublinn and Siracusa effects")]
        public static void BuildTerra() => BuildSet("TerraFX");

        [MenuItem("Tools/Arknights Plinko/Rebuild local EP02 supplemental effects")]
        public static void BuildTerraExtras() => BuildSet("TerraExtras");

        [MenuItem("Tools/Arknights Plinko/Rebuild local EP03 effects")]
        public static void BuildEP03() => BuildSet("EP03FX");

        private static void BuildSet(string name)
        {
            string Root = "Assets/_Project/Art/ArknightsNative/" + name + "/";
            string Prefabs = Root + "Resources/" + name + "/";
            if (!File.Exists(Root + "recipe.json"))
                throw new FileNotFoundException(name == "EP03FX" ? "Run python Tools/prepare_ep03_fx.py first." :
                    name == "TerraExtras" ? "Run python Tools/prepare_terra_fx.py --extras first." :
                    name == "TerraFX" ? "Run python Tools/prepare_terra_fx.py first." : "Run python Tools/prepare_boss_fx.py first.");
            var recipe = JsonUtility.FromJson<Recipe>(File.ReadAllText(Root + "recipe.json"));
            Directory.CreateDirectory(Prefabs);
            Directory.CreateDirectory(Root + "Materials");
            Directory.CreateDirectory(Root + "Meshes");
            AssetDatabase.Refresh();
            if (recipe.textureModes != null)
            {
                foreach (var mode in recipe.textureModes)
                {
                    var tex = AssetImporter.GetAtPath(Root + "Textures/" + mode.name + ".png") as TextureImporter;
                    if (tex == null || (tex.wrapModeU == (TextureWrapMode)mode.u && tex.wrapModeV == (TextureWrapMode)mode.v)) continue;
                    tex.wrapModeU = (TextureWrapMode)mode.u;
                    tex.wrapModeV = (TextureWrapMode)mode.v;
                    tex.SaveAndReimport();
                }
            }
            // The two invincibility bands scroll beyond U=1. Match the source textures' repeat mode.
            foreach (string texture in new[] { "trail_15", "frstar_08" })
            {
                var importer = AssetImporter.GetAtPath(Root + "Textures/" + texture + ".png") as TextureImporter;
                if (importer == null || importer.wrapMode == TextureWrapMode.Repeat) continue;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.SaveAndReimport();
            }
            bool terra = name == "TerraFX" || name == "TerraExtras" || name == "EP03FX";
            var shader = Shader.Find(terra ? "ArknightsPlinko/TerraParticles" : "ArknightsPlinko/BossParticles");
            if (shader == null || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Invalid boss particle shader.");
            var meshes = new Mesh[recipe.meshes.Length];
            var materials = new Material[recipe.materials.Length];
            for (int i = 0; i < meshes.Length; i++)
            {
                var src = recipe.meshes[i];
                var mesh = new Mesh { name = src.name, vertices = src.vertices, uv = src.uv, triangles = src.indices };
                if (src.colors.Length > 0) mesh.colors = src.colors;
                mesh.RecalculateBounds();
                mesh.RecalculateNormals();
                meshes[i] = Save(mesh, Root + "Meshes/" + i + ".asset");
            }
            for (int i = 0; i < materials.Length; i++)
            {
                var src = recipe.materials[i];
                var mat = new Material(shader) { name = src.name };
                foreach (var slot in src.slots)
                {
                    var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "Textures/" + slot.name + ".png");
                    if (texture == null) throw new InvalidDataException(slot.name);
                    mat.SetTexture(slot.prop, texture);
                    mat.SetTextureScale(slot.prop, slot.scale);
                    mat.SetTextureOffset(slot.prop, slot.offset);
                }
                foreach (var f in src.floats) if (mat.HasProperty(f.prop)) mat.SetFloat(f.prop, f.value);
                foreach (var c in src.colors) if (mat.HasProperty(c.prop)) mat.SetColor(c.prop, c.value);
                if (name == "EP03FX" && src.shader.Contains("/Ram/")) mat.EnableKeyword("TERRA_RAM");
                else if (terra) ConfigureTerraSurface(mat, src);
                else
                {
                    mat.SetFloat("_DstBlend", src.shader.Contains("Add") ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
                    mat.SetFloat("_Dissolve", src.shader.Contains("Dissolve") ? 1 : 0);
                    mat.SetFloat("_Distort", src.shader.Contains("Disturb") ? 1 : 0);
                }
                materials[i] = Save(mat, Root + "Materials/" + i + ".mat");
            }
            foreach (var effect in recipe.effects) BuildPrefab(effect, materials, meshes, Prefabs, terra);
            AssetDatabase.SaveAssets();
            Debug.Log(name + " built " + recipe.effects.Length + " prefabs.");
        }

        // Serialized materials retain obsolete fields from earlier shaders. Only use the
        // channels declared by the source shader family, including its blend convention.
        private static void ConfigureTerraSurface(Material mat, Surface src)
        {
            string shader = src.shader;
            bool custom = shader.Contains("CustomData");
            bool disturb = shader.Contains("Disturb");
            if (custom) mat.EnableKeyword("TERRA_CUSTOM");
            else if (disturb) mat.EnableKeyword(shader.Contains("Anchor") ? "TERRA_ANCHOR" : "TERRA_ORIGIN");
            else if (shader.Contains("VertexColor Major")) mat.EnableKeyword("TERRA_VERTEX");
            else if (shader.Contains("Double")) mat.EnableKeyword("TERRA_DOUBLE");
            else if (shader.Contains("UVTween")) mat.EnableKeyword("TERRA_SCROLL");
            else if (shader.Contains("Dissolve")) mat.EnableKeyword("TERRA_DISSOLVE");

            bool add = shader.Contains("Add");
            if (disturb || custom) add = mat.GetFloat("_DstBlend") == (float)BlendMode.One;
            mat.SetFloat("_DstBlend", add ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
        }

        private static T Save<T>(T src, string path) where T : UnityEngine.Object
        {
            T old = AssetDatabase.LoadAssetAtPath<T>(path);
            if (old == null)
            {
                AssetDatabase.CreateAsset(src, path);
                return src;
            }
            EditorUtility.CopySerialized(src, old);
            UnityEngine.Object.DestroyImmediate(src);
            return old;
        }

        private static Mesh TerraPlane()
        {
            // 10209 is the 10 x 10 primitive. Plane.fbx resolves to the old
            // 1 x 1 pPlane1 in 2020.3, shrinking the cleaner's eye to one pixel.
            var plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            try { return plane.GetComponent<MeshFilter>().sharedMesh; }
            finally { UnityEngine.Object.DestroyImmediate(plane); }
        }

        private static void BuildPrefab(Effect effect, Material[] materials, Mesh[] meshes, string Prefabs, bool terra)
        {
            var objects = new GameObject[effect.nodes.Length];
            try
            {
                for (int i = 0; i < objects.Length; i++)
                {
                    Node node = effect.nodes[i];
                    var go = objects[i] = new GameObject(node.name) { layer = 14 };
                    go.SetActive(i != 0 && node.active);
                    if (i > 0)
                    {
                        go.transform.SetParent(objects[node.parent].transform, false);
                        go.transform.localPosition = node.localPosition;
                        go.transform.localRotation = node.localRotation;
                        go.transform.localScale = node.localScale;
                    }
                    Mesh mesh = node.mesh >= 0 ? meshes[node.mesh] :
                        node.mesh == -2 ? Resources.GetBuiltinResource<Mesh>("Quad.fbx") :
                        node.mesh == -3 ? (terra ? TerraPlane() : Resources.GetBuiltinResource<Mesh>("Plane.fbx")) : null;
                    Renderer renderer;
                    if (!string.IsNullOrEmpty(node.ps))
                    {
                        if (node.shapeMeshPlusOne > 0)
                        {
                            Mesh emitter = meshes[node.shapeMeshPlusOne - 1];
                            if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(emitter, out string guid, out long fileId))
                                throw new InvalidDataException(emitter.name);
                            node.ps = node.ps.Replace("m_Mesh: {fileID: 0}",
                                "m_Mesh: {fileID: " + fileId + ", guid: " + guid + ", type: 2}");
                        }
                        go.AddComponent<ParticleSystem>();
                        var pr = go.GetComponent<ParticleSystemRenderer>();
                        ParticleSettings r = node.particleRenderer;
                        pr.renderMode = (ParticleSystemRenderMode)r.renderMode;
                        if (mesh != null) pr.mesh = mesh;
                        pr.alignment = (ParticleSystemRenderSpace)r.renderAlignment;
                        pr.sortMode = (ParticleSystemSortMode)r.sortMode;
                        pr.minParticleSize = r.minParticleSize;
                        pr.maxParticleSize = r.maxParticleSize;
                        pr.velocityScale = r.velocityScale;
                        pr.lengthScale = r.lengthScale;
                        pr.pivot = r.pivot;
                        pr.flip = r.flip;
                        if (terra && r.useCustomVertexStreams && r.vertexStreams != null)
                        {
                            var streams = new List<ParticleSystemVertexStream>(r.vertexStreams.Length);
                            foreach (int stream in r.vertexStreams) streams.Add((ParticleSystemVertexStream)stream);
                            pr.SetActiveVertexStreams(streams);
                        }
                        renderer = pr;
                    }
                    else if (node.lineWidth > 0)
                    {
                        var link = go.AddComponent<LineRenderer>();
                        link.useWorldSpace = true;
                        link.textureMode = LineTextureMode.Tile;
                        link.widthMultiplier = node.lineWidth;
                        link.positionCount = 2;
                        renderer = link;
                    }
                    else if (!string.IsNullOrEmpty(node.trail))
                    {
                        renderer = go.AddComponent<TrailRenderer>();
                    }
                    else if (mesh != null)
                    {
                        go.AddComponent<MeshFilter>().sharedMesh = mesh;
                        renderer = go.AddComponent<MeshRenderer>();
                    }
                    else continue;
                    renderer.enabled = node.enabled && node.material >= 0;
                    if (node.trailMaterial >= 0)
                        renderer.sharedMaterials = new[] { materials[node.material], materials[node.trailMaterial] };
                    else if (node.material >= 0) renderer.sharedMaterial = materials[node.material];
                    // Keep broad windup backdrops below the characters, with foreground wisps below health bars.
                    int order = node.name.StartsWith("suck_bg") || node.name.StartsWith("bg_") ? 300 : 445;
                    renderer.sortingOrder = order + Mathf.Clamp(node.order, -15, 32);
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                }
                AddMotion(objects, effect.motion);
                var saved = PrefabUtility.SaveAsPrefabAsset(objects[0], Prefabs + effect.name + ".prefab");
                if (saved == null) throw new InvalidDataException(effect.name);
                WriteNativeComponents(saved, effect);
            }
            finally
            {
                if (objects[0] != null) UnityEngine.Object.DestroyImmediate(objects[0]);
            }
        }

        private static void WriteNativeComponents(GameObject saved, Effect effect)
        {
            string path = AssetDatabase.GetAssetPath(saved);
            var transforms = saved.GetComponentsInChildren<Transform>(true);
            var fields = new Dictionary<long, Node>();
            for (int i = 0; i < transforms.Length; ++i)
            {
                var node = effect.nodes[i];
                if (transforms[i].name != node.name) throw new InvalidDataException(node.name);
                Component component = !string.IsNullOrEmpty(node.ps)
                    ? (Component)transforms[i].GetComponent<ParticleSystem>() : transforms[i].GetComponent<TrailRenderer>();
                if (component == null) continue;
                if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(component, out string _, out long id))
                    throw new InvalidDataException(node.name);
                fields.Add(id, node);
            }
            // Replace only native settings in the YAML generated by this editor. Keep all object references.
            string[] docs = File.ReadAllText(path).Replace("\r\n", "\n").Split(new[] { "\n--- !u!" }, StringSplitOptions.None);
            for (int i = 1; i < docs.Length; ++i)
            {
                string doc = docs[i];
                int start = doc.IndexOf('&') + 1;
                long id = long.Parse(doc.Substring(start, doc.IndexOf('\n') - start));
                if (!fields.TryGetValue(id, out var node)) continue;
                fields.Remove(id);
                if (!string.IsNullOrEmpty(node.ps))
                    docs[i] = doc.Substring(0, doc.IndexOf("  lengthInSec:", StringComparison.Ordinal)) + node.ps;
                else
                    docs[i] = doc.Substring(0, doc.IndexOf("  m_Time:", StringComparison.Ordinal)) + node.trail +
                        doc.Substring(doc.IndexOf("\n  m_MinVertexDistance:", StringComparison.Ordinal));
            }
            if (fields.Count != 0) throw new InvalidDataException(path);
            File.WriteAllText(path, string.Join("\n--- !u!", docs).TrimEnd() + "\n");
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        }

        private static void AddMotion(GameObject[] objects, Channel[] channels)
        {
            var tracks = new List<BossFxMotion.Track>();
            foreach (var c in channels)
            {
                if (c.samples.Length <= 1) continue;
                var target = objects[c.target].GetComponent<Renderer>();
                var node = objects[c.target].transform;
                if (tracks.Exists(t => t.node == node && t.property == c.prop)) continue;
                var samples = new Vector4[c.samples.Length];
                foreach (var other in channels)
                {
                    if (other.target != c.target || other.prop != c.prop) continue;
                    for (int i = 0; i < samples.Length; ++i)
                        samples[i][other.component] = other.samples[other.samples.Length == 1 ? 0 : i];
                }
                tracks.Add(new BossFxMotion.Track
                {
                    node = node, target = target, property = c.prop, duration = c.duration, loop = c.loop, samples = samples
                });
            }
            if (tracks.Count > 0) objects[0].AddComponent<BossFxMotion>().tracks = tracks.ToArray();
        }
    }
}
