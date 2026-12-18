using UnityEngine;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Visual
{
    public sealed class PlaceholderUnitVisual : MonoBehaviour, IUnitVisual
    {
        private const int BattleUnitLayer = 13;

        private static Sprite _sharedWhiteSprite;

        private SpriteRenderer _bodyRenderer;
        private SpriteRenderer _buffRingRenderer;
        private Vector3 _baseScale = Vector3.one;
        private int _facing = 1;
        private float _attackPulseTimer;
        private bool _isDead;

        public GameObject RootObject => gameObject;

        public void Initialize(UnitDefinitionSO def, FactionSide side)
        {
            gameObject.layer = BattleUnitLayer;
            Sprite square = GetWhiteSprite();

            UnitArchetype archetype = def != null ? def.archetype : UnitArchetype.Melee;
            float visualScale = def != null ? Mathf.Max(0.1f, def.visualScale) : 1f;
            Color bodyColor = def != null ? def.placeholderColor : Color.white;

            GameObject body = new GameObject("Body");
            body.transform.SetParent(transform, false);
            body.layer = BattleUnitLayer;
            _bodyRenderer = body.AddComponent<SpriteRenderer>();
            _bodyRenderer.sprite = square;
            _bodyRenderer.color = bodyColor;

            Vector2 size = GetArchetypeSize(archetype) * visualScale;
            _baseScale = new Vector3(size.x, size.y, 1f);
            body.transform.localScale = _baseScale;
            body.transform.localPosition = new Vector3(0f, size.y * 0.5f, 0f);

            GameObject ring = new GameObject("BuffHighlight");
            ring.transform.SetParent(transform, false);
            ring.layer = BattleUnitLayer;
            _buffRingRenderer = ring.AddComponent<SpriteRenderer>();
            _buffRingRenderer.sprite = square;
            _buffRingRenderer.color = new Color(1f, 0.25f, 0.2f, 0.65f);
            ring.transform.localScale = new Vector3(size.x * 1.18f, size.y * 1.12f, 1f);
            ring.transform.localPosition = new Vector3(0f, size.y * 0.5f, 0f);
            _buffRingRenderer.enabled = false;

            _isDead = false;
            _attackPulseTimer = 0f;
            SetFacing(side == FactionSide.Left ? 1 : -1);
        }

        public void SetFacing(int direction)
        {
            _facing = direction >= 0 ? 1 : -1;
            transform.localScale = new Vector3(_facing, 1f, 1f);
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
            if (_bodyRenderer != null)
            {
                Color c = _bodyRenderer.color;
                _bodyRenderer.color = new Color(c.r * 0.4f, c.g * 0.4f, c.b * 0.4f, 0.5f);
            }
        }

        public void SetBuffHighlight(bool active)
        {
            if (_buffRingRenderer != null)
            {
                _buffRingRenderer.enabled = active && !_isDead;
            }
        }

        public void SetWorldPosition(float x, float yOffset)
        {
            transform.position = new Vector3(x, yOffset, 0f);
            int order = Mathf.RoundToInt((10f - yOffset) * 20f);
            if (_bodyRenderer != null) _bodyRenderer.sortingOrder = order;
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
                _bodyRenderer.transform.localScale = new Vector3(_baseScale.x * pulse, _baseScale.y, 1f);
            }
            else
            {
                _bodyRenderer.transform.localScale = _baseScale;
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
