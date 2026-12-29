using System.Collections.Generic;
using ArknightsPlinko.Battle;
using ArknightsPlinko.Data;
using UnityEngine;

namespace ArknightsPlinko.Visual
{
    public sealed partial class BattleScenePresenter
    {
        private Material _neuralMaterial;
        private Sprite _neuralQuad;
        private MaterialPropertyBlock _pulseState;
        private static readonly int WaveState = Shader.PropertyToID("_Wave");
        private static readonly int WaveDrift = Shader.PropertyToID("_Drift");
        public Camera BroadcastCamera { private get; set; }
        private readonly HashSet<int> _impactCells = new HashSet<int>();
        private int _impactFrame;

        // Only coincident particle bursts share a draw. All damage, reactions and text are per hit.
        private bool FirstImpact(int kind, Vector3 world)
        {
            if (_impactFrame != Time.frameCount)
            {
                _impactFrame = Time.frameCount;
                _impactCells.Clear();
            }
            int key = kind * 1000003 + Mathf.RoundToInt(world.x * 2.5f) * 256 + Mathf.RoundToInt(world.y * 3);
            return _impactCells.Add(key);
        }

        private SpriteRenderer PulseSprite(Transform parent, string name, int order)
        {
            if (_neuralQuad == null)
            {
                var shader = Resources.Load<Shader>("NeuralPulse");
                if (shader == null) return null;
                _neuralMaterial = new Material(shader);
                _ownedMaterials.Add(_neuralMaterial);
                var tex = Texture2D.whiteTexture;
                _neuralQuad = Sprite.Create(tex, new Rect(0,0,tex.width,tex.height), new Vector2(.5f,.5f), tex.width, 0, SpriteMeshType.FullRect);
            }
            var spark = new GameObject(name) { layer = BattleVfxLayer }.AddComponent<SpriteRenderer>();
            spark.transform.SetParent(parent, false);
            spark.sprite = _neuralQuad;
            spark.sharedMaterial = _neuralMaterial;
            spark.sortingOrder = order;
            return spark;
        }

        private void PulseParams(SpriteRenderer sprite, float mode, float alpha, float phase, float strike)
        {
            if (_pulseState == null) _pulseState = new MaterialPropertyBlock();
            _pulseState.SetVector(WaveState, new Vector4(mode, alpha, phase, strike));
            sprite.SetPropertyBlock(_pulseState);
        }

        private static Vector3 NeuralOrigin(UnitViewEntry view, Vector3 feet, float fit)
        {
            if (view?.Visual is ICombatVisual model && model.TryGetAnchor(MaritusMount, out var mount))
                return mount + Vector3.up * (.48f * fit);
            return feet + Vector3.up * (MaritusAltitude + 2.58f * fit);
        }

        private void ShowNeuralWave(Vector3 centre)
        {
            var ring = PulseSprite(transform, "NeuralWave", 413);
            if (ring == null) return;
            ring.transform.position = centre;
            // The crest reaches radius 1, and the outer echo and glow extend
            // beyond it. Expand both the quad and UV domain by the same amount.
            const float extent = 1.28f;
            Vector2 diameter = new Vector2(13.5f, 6.5f);
            Vector2 drift = Vector2.zero;
            // The boss hovers above the centre of the broadcast viewport. Let the
            // lower half travel farther as the pulse expands from its original mount.
            if (BroadcastCamera != null && BroadcastCamera.orthographic)
            {
                float h = BroadcastCamera.orthographicSize, w = h * BroadcastCamera.aspect;
                Vector2 fromCamera = centre - BroadcastCamera.transform.position;
                if (Mathf.Abs(fromCamera.x) < w && Mathf.Abs(fromCamera.y) < h)
                {
                    drift.x = -Mathf.Clamp(fromCamera.x, -1.5f, 1.5f) * .78f;
                    drift.y = -Mathf.Clamp(fromCamera.y, -1.2f, 1.2f) * .86f;
                    var offset = fromCamera + drift;
                    diameter.x = Mathf.Min(diameter.x, Mathf.Max(4f, 1.64f * (w - Mathf.Abs(offset.x))));
                    diameter.y = Mathf.Min(diameter.y, Mathf.Max(2f, 1.55f * (h - Mathf.Abs(offset.y))));
                }
            }
            ring.transform.localScale = new Vector3(diameter.x * extent, diameter.y * extent, 1f);
            PulseParams(ring, 1, 1, Time.timeSinceLevelLoad, extent);
            _pulseState.SetVector(WaveDrift, new Vector4(drift.x, drift.y, 0f, 0f));
            ring.SetPropertyBlock(_pulseState);
            _bursts.Add(new Burst { Root = ring.gameObject, Remaining = .9f });
        }

        private void SyncNeuralLight(UnitViewEntry e, BattleUnitState u)
        {
            float left = _sim.NeuralWaveRemaining(u.Side);
            bool boss = u.IsMaritus;
            bool active = boss ? u.IsAlive && left > 0 : u.NeuralActive;
            if (!active)
            {
                if (e.NeuralLight != null) e.NeuralLight.enabled = false;
                return;
            }
            if (e.NeuralLight == null) e.NeuralLight = PulseSprite(e.Visual.RootObject.transform, "NeuralCharge", 427);
            var light = e.NeuralLight;
            if (light == null) return;
            light.enabled = true;
            float height = u.Ability == UnitAbility.Breeder ? 1.19f : u.Ability == UnitAbility.Gatherer ? .95f : .91f;
            float attack = !boss && u.Phase == UnitActionPhase.Cooldown ? Mathf.Clamp01(1f-u.PhaseTimer/.28f) : 0f;
            float size = (boss ? 1.58f : u.Ability == UnitAbility.Breeder ? 2.12f : 1.54f) * e.AttachmentScale;
            light.transform.position = boss ? NeuralOrigin(e, e.LastWorldPos, e.AttachmentScale) :
                e.LastWorldPos + Vector3.up * height * e.AttachmentScale;
            light.transform.localScale = Vector3.one * (size * (1 + .32f*attack));
            float opacity = Mathf.Clamp01(left * 2) * (boss ? .95f : .78f);
            PulseParams(light,0,opacity,(u.UnitId%11)*.39f,attack);
        }

        private void LightNeuralProjectile(Transform root)
        {
            var spark = PulseSprite(root, "NeuralBolt", 450);
            if (spark == null) return;
            spark.transform.localScale = Vector3.one * .71f;
            PulseParams(spark,2,.93f,0f,1);
        }
    }
}
