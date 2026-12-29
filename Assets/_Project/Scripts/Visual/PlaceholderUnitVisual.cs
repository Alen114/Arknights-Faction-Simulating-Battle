using UnityEngine;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Visual
{
    public sealed class PlaceholderUnitVisual : MonoBehaviour, IUnitVisual, IScalableUnitVisual
    {
        private const int BattleUnitLayer = 13;

        private static Sprite _sharedWhiteSprite;

        private SpriteRenderer _bodyRenderer;
        private SpriteRenderer _buffRingRenderer;
        private Vector3 _baseScale = Vector3.one;
        private float _visualScale;
        private Color _baseColor = Color.white;
        private int _facing = 1;
        private float _attackPulseTimer;
        private float _hitReactTimer;
        private float _hitReactDuration = 0.09f;
        private int _hitReactDir = 1;
        private float _hitReactOffset = 0.08f;
        private bool _isDead;
        private bool _floating;
        private float BodyY => _floating ? 0.5f : _baseScale.y * 0.5f;

        public GameObject RootObject => gameObject;
        public float DieClipDuration => 0.12f;

        public void Initialize(UnitDefinitionSO def, FactionSide side)
        {
            gameObject.layer = BattleUnitLayer;
            Sprite square = GetWhiteSprite();

            UnitArchetype archetype = def != null ? def.archetype : UnitArchetype.Melee;
            float visualScale = (def != null ? Mathf.Max(0.1f, def.visualScale) : 1f) * UnitVisualFactory.BattleUnitScaleMultiplier;
            _visualScale = visualScale;
            Color bodyColor = def != null ? def.placeholderColor : Color.white;
            _baseColor = bodyColor;

            GameObject body = new GameObject("Body");
            body.transform.SetParent(transform, false);
            body.layer = BattleUnitLayer;
            _bodyRenderer = body.AddComponent<SpriteRenderer>();
            _bodyRenderer.sprite = square;
            _bodyRenderer.color = bodyColor;

            Vector2 size = GetArchetypeSize(archetype) * visualScale;
            if (def != null && (def.ability == UnitAbility.BloodBlade || def.ability == UnitAbility.SponsorDrone))
            {
                _floating = true;
                if (def.iconSprite != null)
                {
                    _bodyRenderer.sprite = def.iconSprite;
                    float width = def.ability == UnitAbility.BloodBlade ? 1.02f : 1.65f;
                    size = Vector2.one * (width / def.iconSprite.bounds.size.x);
                }
                else
                {
                    _bodyRenderer.sprite = def.ability == UnitAbility.BloodBlade ? CombatSprites.Blade : CombatSprites.Drone;
                    size = Vector2.one;
                }
                _bodyRenderer.color = _baseColor = Color.white;
            }
            _baseScale = new Vector3(size.x, size.y, 1f);
            body.transform.localScale = _baseScale;
            body.transform.localPosition = new Vector3(0f, BodyY, 0f);

            GameObject ring = new GameObject("BuffHighlight");
            ring.transform.SetParent(transform, false);
            ring.layer = BattleUnitLayer;
            _buffRingRenderer = ring.AddComponent<SpriteRenderer>();
            _buffRingRenderer.sprite = square;
            _buffRingRenderer.color = new Color(1f, 0.25f, 0.2f, 0.65f);
            ring.transform.localScale = new Vector3(size.x * 1.18f, size.y * 1.12f, 1f);
            ring.transform.localPosition = new Vector3(0f, BodyY, 0f);
            _buffRingRenderer.enabled = false;

            _isDead = false;
            _attackPulseTimer = 0f;
            SetFacing(side == FactionSide.Left ? 1 : -1);
        }

        public void SetVisualScale(float scale)
        {
            float ratio = scale / _visualScale;
            _visualScale = scale;
            _baseScale.x *= ratio;
            _baseScale.y *= ratio;
            SetFacing(_facing);
            _bodyRenderer.transform.localPosition = new Vector3(0f, BodyY, 0f);
            _buffRingRenderer.transform.localPosition = new Vector3(0f, BodyY, 0f);
            _buffRingRenderer.transform.localScale = new Vector3(_baseScale.x * 1.18f, _baseScale.y * 1.12f, 1f);
        }

        public void SetFacing(int direction)
        {
            _facing = direction >= 0 ? 1 : -1;
            if (_bodyRenderer != null)
            {
                _bodyRenderer.transform.localScale = new Vector3(_baseScale.x * _facing, _baseScale.y, 1f);
            }
        }

        public void PlayMove()
        {
        }

        public void PlayIdle()
        {
        }

        public void PlayAttack(float attackDuration)
        {
            _attackPulseTimer = Mathf.Min(0.22f, Mathf.Max(0.05f, attackDuration * 0.4f));
        }

        public void PlayDie()
        {
            _isDead = true;
            if (_buffRingRenderer != null)
            {
                _buffRingRenderer.enabled = false;
            }
        }

        public void SetDeathVisualProgress(float darken, float dissolve, float fadeAlpha)
        {
            if (_bodyRenderer == null) return;
            Color dark = new Color(0.05f, 0.05f, 0.06f, 1f);
            Color c = Color.Lerp(_baseColor, dark, Mathf.Clamp01(darken));
            c.a = Mathf.Clamp01((1f - dissolve) * fadeAlpha);
            _bodyRenderer.color = c;
        }

        public void SetBuffHighlight(bool active)
        {
            if (_buffRingRenderer != null)
            {
                _buffRingRenderer.enabled = active && !_isDead;
            }
        }

        public void TriggerHitReact(int hitDirection, bool isHeavyHit)
        {
            if (_isDead) return;
            _hitReactDuration = isHeavyHit ? 0.13f : 0.09f;
            _hitReactTimer = _hitReactDuration;
            _hitReactDir = hitDirection >= 0 ? 1 : -1;
            _hitReactOffset = isHeavyHit ? 0.14f : 0.08f;
        }

        public void SetWorldPosition(float x, float yOffset)
        {
            if (_floating) yOffset += 0.065f * Mathf.Sin(Time.time * 6f);
            transform.position = new Vector3(x, yOffset, 0f);
            int order = Mathf.RoundToInt((10f - yOffset) * 20f);
            if (_bodyRenderer != null) _bodyRenderer.sortingOrder = _floating ? 320 : order;
            if (_buffRingRenderer != null) _buffRingRenderer.sortingOrder = order - 1;
        }

        public bool TryGetImpactTimeOffset(out float seconds)
        {
            seconds = 0f;
            return false;
        }

        private void Update()
        {
            if (_bodyRenderer == null || _isDead) return;
            if (_attackPulseTimer > 0f)
            {
                _attackPulseTimer -= Time.deltaTime;
                float pulse = 1f + Mathf.Clamp01(_attackPulseTimer * 4f) * 0.22f;
                _bodyRenderer.transform.localScale = new Vector3(_baseScale.x * _facing * pulse, _baseScale.y, 1f);
            }
            else
            {
                _bodyRenderer.transform.localScale = new Vector3(_baseScale.x * _facing, _baseScale.y, 1f);
            }

            if (_hitReactTimer > 0f)
            {
                _hitReactTimer = Mathf.Max(0f, _hitReactTimer - Time.deltaTime);
                float t = _hitReactDuration > 0.001f ? Mathf.Clamp01(_hitReactTimer / _hitReactDuration) : 0f;
                float recoilX = _hitReactDir * _hitReactOffset * t;
                _bodyRenderer.transform.localPosition = new Vector3(recoilX, BodyY, 0f);
                _bodyRenderer.color = Color.Lerp(_baseColor, new Color(1f, 0.92f, 0.84f, 1f), t * 0.85f);
            }
            else
            {
                _bodyRenderer.transform.localPosition = new Vector3(0f, BodyY, 0f);
                _bodyRenderer.color = _baseColor;
            }
        }

        private static Vector2 GetArchetypeSize(UnitArchetype arch)
        {
            switch (arch)
            {
                case UnitArchetype.Ranged: return new Vector2(0.55f, 0.85f);
                case UnitArchetype.ShieldTank: return new Vector2(0.95f, 1.15f);
                case UnitArchetype.Boss: return new Vector2(1.35f, 1.65f);
                default: return new Vector2(0.65f, 0.85f);
            }
        }

        private static Sprite GetWhiteSprite()
        {
            if (_sharedWhiteSprite != null) return _sharedWhiteSprite;
            Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            Color[] cols = new Color[16];
            for (int i = 0; i < 16; i++) cols[i] = Color.white;
            tex.SetPixels(cols);
            tex.Apply();
            _sharedWhiteSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
            return _sharedWhiteSprite;
        }
    }
}
