using ArknightsPlinko.Battle;
using UnityEngine;

namespace ArknightsPlinko.Visual
{
    public sealed partial class BattleScenePresenter
    {
        private Sprite _epBackground;
        private Material _epMaterial;
        private MaterialPropertyBlock _epState;
        private static readonly int EpState = Shader.PropertyToID("_EpState");

        private void LoadScorchGauge()
        {
            _epBackground = Resources.Load<Sprite>("Scorch/slider_ep_back_enemy");
            var shader = Resources.Load<Shader>("EnemyScorchGauge");
            if (_epBackground == null || shader == null) return;
            _epMaterial = new Material(shader);
            _ownedMaterials.Add(_epMaterial);
            _epMaterial.SetTexture("_Plate", Resources.Load<Texture2D>("Scorch/slider_ep_color_enemy"));
            _epMaterial.SetTexture("_Track", Resources.Load<Texture2D>("Scorch/slider_ep_fill_back_enemy"));
            _epMaterial.SetTexture("_Ring", Resources.Load<Texture2D>("Scorch/slider_ep_fill_enemy"));
            _epMaterial.SetTexture("_BreakSpread", Resources.Load<Texture2D>("Scorch/sprite_ep_break_spread"));
            _epMaterial.SetTexture("_BreakHint", Resources.Load<Texture2D>("Scorch/sprite_ep_break_hint"));
            _epState = new MaterialPropertyBlock();
        }

        private void SyncGauge(UnitViewEntry entry, BattleUnitState unit, bool neural = false)
        {
            float remaining = neural ? unit.NeuralRecovery : unit.Recovery;
            bool recovering = remaining > 0;
            float damage = neural ? unit.NeuralDamage : unit.Burn;
            if (!unit.CanFight || unit.IsEmber || (!recovering && damage <= 0) || _epMaterial == null)
            {
                if (entry.Gauge != null) entry.Gauge.gameObject.SetActive(false);
                return;
            }

            // Only 23 px of the 51 px native shadow are occupied by the gauge.
            float diameter = entry.IsBoss ? .42f : .39f;
            if (entry.Gauge == null)
            {
                var root = new GameObject(neural ? "NeuralGauge" : "ScorchGauge") { layer = BattleVfxLayer };
                root.transform.SetParent(entry.Visual.RootObject.transform, false);
                root.transform.localScale = Vector3.one * (diameter * _epBackground.pixelsPerUnit / 23f);
                entry.Gauge = root.AddComponent<SpriteRenderer>();
                entry.Gauge.sprite = _epBackground;
                entry.Gauge.sharedMaterial = _epMaterial;
                entry.Gauge.sortingOrder = 503;
            }
            var gauge = entry.Gauge;
            if (!gauge.gameObject.activeSelf) gauge.gameObject.SetActive(true);
            gauge.transform.localPosition = new Vector3(-.5f * (entry.BarWidth + diameter) - .055f, entry.BarY, 0);
            float duration = neural ? _sim.NeuralRecoveryDuration(unit.Side) : unit.RecoveryDuration;
            float amount = recovering ? remaining / Mathf.Max(.001f, duration) : damage / (neural ? unit.NeuralLimit : unit.BurnLimit);
            float flash = recovering ? Mathf.Clamp01(1f - (duration - remaining) / .32f) : 0f;
            _epState.SetVector(EpState, new Vector4(Mathf.Clamp01(amount), recovering ? 1 : 0, flash, neural ? 1 : 0));
            gauge.SetPropertyBlock(_epState);
        }
    }
}
