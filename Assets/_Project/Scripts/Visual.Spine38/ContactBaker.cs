#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using ArknightsPlinko.Data;
using Spine;
using Spine.Unity;
using Spine.Unity.AttachmentTools;
using UnityEditor;
using UnityEngine;

namespace ArknightsPlinko.Visual.Spine38
{
    // Bake once on the asset side. Match simulation never needs a renderer, Spine or texture access.
    public static class ContactBaker
    {
        [MenuItem("Tools/Arknights/EP03/重新采样模型碰撞和近战距离")]
        public static void Bake()
        {
            var ep = Resources.Load<MatchSetupSO>("Episodes/EP03/MatchSetup_EP03");
            var roster = ep.leftFaction.roster.Concat(ep.rightFaction.roster)
                .Concat(ep.leftFaction.roster.Select(u => u.summon));
            foreach (var u in roster)
                if (u.ability != UnitAbility.Maritus) BakeUnit(u);
            AssetDatabase.SaveAssets();
        }

        private static void BakeUnit(UnitDefinitionSO unit)
        {
            var map = unit.spineAnimationMap;
            var data = ((SkeletonDataAsset)map.skeletonDataAsset).GetSkeletonData(true);
            var skeleton = new Skeleton(data);
            var anims = new[] { map.moveAnimation, map.idleAnimation, map.attackAnimation }
                .Select(name => string.IsNullOrEmpty(name) ? null : data.FindAnimation(name)).ToArray();
            var lengths = anims.Select(a => a == null ? 0 : Mathf.Max(1, Mathf.RoundToInt(a.Duration * ModelContact.Fps))).ToArray();
            if (lengths[0] == 0 || lengths[1] == 0 || lengths.Any(n => n > 255)) throw new InvalidDataException(unit.unitId);
            var masks = new byte[ModelContact.Header + lengths.Sum() * ModelContact.BytesPerFrame];
            var buf = new float[65536];
            var rgba = new System.Collections.Generic.Dictionary<Texture, Color32[]>();
            float reach = 0;
            int frame = 0;
            for (int i = 0; i < anims.Length; i++)
            {
                var clip = anims[i];
                masks[i] = (byte)lengths[i];
                if (clip == null) continue;
                int hit = -10;
                foreach (var track in clip.Timelines.OfType<EventTimeline>())
                    for (int k = 0; k < track.Events.Length; k++)
                        if (track.Events[k].Data.Name == map.impactEventName)
                            hit = Mathf.RoundToInt(track.Frames[k] * ModelContact.Fps);
                for (int f = 0; f < lengths[i]; f++, frame++)
                {
                    skeleton.SetToSetupPose();
                    clip.Apply(skeleton, -1, (float)f / ModelContact.Fps, false, null, 1, MixBlend.Setup, MixDirection.In);
                    skeleton.UpdateWorldTransform();
                    bool measure = i == 2 && Mathf.Abs(f - hit) <= 1 && unit.projectileSpeed == 0;
                    foreach (var slot in skeleton.DrawOrder)
                    {
                        if (!slot.Bone.Active || slot.Attachment == null || slot.A < .08f) continue;
                        float[] uv;
                        int[] triangles;
                        if (slot.Attachment is RegionAttachment region)
                        {
                            region.ComputeWorldVertices(slot.Bone, buf, 0);
                            uv = region.UVs;
                            triangles = Quad;
                        }
                        else if (slot.Attachment is MeshAttachment mesh)
                        {
                            mesh.ComputeWorldVertices(slot, 0, mesh.WorldVerticesLength, buf, 0);
                            uv = mesh.UVs;
                            triangles = mesh.Triangles;
                        }
                        else continue;

                        var texture = ((Material)slot.Attachment.GetRegion().page.rendererObject).mainTexture;
                        if (!rgba.TryGetValue(texture, out var colors)) rgba[texture] = colors = Read(texture);
                        for (int k = 0; k < triangles.Length; k += 3)
                        {
                            int p = 2 * triangles[k], q = 2 * triangles[k + 1], r = 2 * triangles[k + 2];
                            float sx = (map.defaultFacesLeft ? -1 : 1) * UnitVisualFactory.BattleUnitScaleMultiplier;
                            float sy = UnitVisualFactory.BattleUnitScaleMultiplier;
                            Vector2 Point(int id) => new Vector2(sx * buf[id], sy * buf[id + 1]);
                            Vector2 Texel(int id) => new Vector2(uv[id] * texture.width, uv[id + 1] * texture.height);
                            var a = Point(p);
                            var b = Point(q) - a;
                            var c = Point(r) - a;
                            var u = Texel(p);
                            var v = Texel(q) - u;
                            var w = Texel(r) - u;
                            // Sub-cell sampling excludes transparent corners and gaps in rotated weapons.
                            int n = Mathf.CeilToInt(Mathf.Max(b.magnitude, c.magnitude) / (measure ? .012f : .05f));
                            for (int s = 0; s <= n && n > 0; s++)
                                for (int t = 0; t <= n - s; t++)
                                {
                                    float j = (float)s / n, h = (float)t / n;
                                    var tex = u + j * v + h * w;
                                    if (colors[Mathf.Clamp((int)tex.y, 0, texture.height - 1) * texture.width +
                                        Mathf.Clamp((int)tex.x, 0, texture.width - 1)].a < 28) continue;
                                    var pt = a + j * b + h * c;
                                    if (pt.y < 0) continue;
                                    if (measure) reach = Mathf.Max(reach, pt.x);
                                    int x = Mathf.FloorToInt(pt.x / ModelContact.Cell) + ModelContact.Origin;
                                    int y = Mathf.FloorToInt(pt.y / ModelContact.Cell);
                                    if ((uint)x >= ModelContact.Width || (uint)y >= ModelContact.Height)
                                        throw new InvalidDataException(unit.unitId + " outside contact area " + pt);
                                    int bit = y * ModelContact.Width + x;
                                    masks[ModelContact.Header + frame * ModelContact.BytesPerFrame + (bit >> 3)] |= (byte)(1 << (bit & 7));
                                }
                        }
                    }
                }
            }

            var path = Path.ChangeExtension(AssetDatabase.GetAssetPath(unit), ".bytes");
            File.WriteAllBytes(path, masks);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            unit.contactMask = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            unit.meleeReachPerScale = Mathf.Round(reach * 1000f) / 1000f;
            if (reach > 0) unit.attackRange = unit.AttackReach;
            Debug.Log($"EP03 contact {unit.unitId} frames {frame} reach {unit.AttackReach} ratio {unit.meleeReachPerScale}");
            EditorUtility.SetDirty(unit);
        }

        private static readonly int[] Quad = { 0, 1, 2, 2, 3, 0 };

        private static Color32[] Read(Texture atlas)
        {
            var old = RenderTexture.active;
            var temp = RenderTexture.GetTemporary(atlas.width, atlas.height, 0, RenderTextureFormat.ARGB32);
            var copy = new Texture2D(atlas.width, atlas.height, TextureFormat.RGBA32, false);
            try
            {
                Graphics.Blit(atlas, temp);
                RenderTexture.active = temp;
                copy.ReadPixels(new Rect(0, 0, atlas.width, atlas.height), 0, 0);
                return copy.GetPixels32();
            }
            finally
            {
                RenderTexture.active = old;
                RenderTexture.ReleaseTemporary(temp);
                UnityEngine.Object.DestroyImmediate(copy);
            }
        }
    }
}
#endif
