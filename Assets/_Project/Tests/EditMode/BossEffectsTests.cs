using ArknightsPlinko.Visual;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ArknightsPlinko.Tests.EditMode
{
    public class BossEffectsTests
    {
        [Test]
        public void LocalEffectsKeepEmissionMeshesMaterialsAndAnimatedBindings()
        {
            var effects = Resources.LoadAll<GameObject>("BossFX");
            if (effects.Length == 0) Assert.Ignore("Local boss effects are optional.");
            Assert.AreEqual(54, effects.Length);
            int systems = 0, emitted = 0, bursts = 0, visible = 0, motions = 0;
            foreach (var effect in effects)
            {
                Assert.IsFalse(effect.activeSelf, effect.name);
                foreach (var ps in effect.GetComponentsInChildren<ParticleSystem>(true))
                {
                    ++systems;
                    if (ps.trails.enabled)
                    {
                        var surfaces = ps.GetComponent<ParticleSystemRenderer>().sharedMaterials;
                        Assert.AreEqual(2, surfaces.Length, effect.name);
                        Assert.IsNotNull(surfaces[1].mainTexture, effect.name);
                    }
                    if (ps.emission.enabled) ++emitted;
                    if (ps.emission.burstCount > 0) ++bursts;
                    if (effect.name.StartsWith("skulsr_attack_01") && ps.emission.enabled)
                        Assert.Less(ps.main.startDelay.constantMax, 0.5f, effect.name);
                }
                foreach (var renderer in effect.GetComponentsInChildren<Renderer>(true))
                {
                    if (!renderer.enabled) continue;
                    ++visible;
                    string name = effect.name + "/" + renderer.name;
                    var mat = renderer.sharedMaterial;
                    Assert.IsNotNull(mat, name);
                    Assert.IsNotNull(mat.mainTexture, name);
                    Assert.AreEqual("ArknightsPlinko/BossParticles", mat.shader.name, name);
                    Assert.IsFalse(ShaderUtil.ShaderHasError(mat.shader), name);
                    if (renderer is ParticleSystemRenderer particles && particles.renderMode == ParticleSystemRenderMode.Mesh)
                        Assert.IsNotNull(particles.mesh, name);
                    if (renderer is MeshRenderer)
                        Assert.IsNotNull(renderer.GetComponent<MeshFilter>().sharedMesh, name);
                }
                var motion = effect.GetComponent<BossFxMotion>();
                if (motion == null) continue;
                ++motions;
                foreach (var track in motion.tracks)
                {
                    Assert.IsNotNull(track.target, effect.name);
                    Assert.Greater(track.samples.Length, 1, effect.name);
                    Assert.Greater(track.duration, 0f, effect.name);
                }
            }
            Assert.AreEqual(290, systems);
            Assert.AreEqual(235, emitted);
            Assert.AreEqual(181, bursts);
            Assert.AreEqual(261, visible);
            Assert.AreEqual(11, motions);
        }
    }
}
