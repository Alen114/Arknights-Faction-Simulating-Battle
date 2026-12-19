using System;
using UnityEngine;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Plinko
{
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class PlinkoSlotTrigger : MonoBehaviour
    {
        public bool IsUpperSlot { get; private set; }
        public PlinkoSlotType UpperSlotType { get; private set; }
        public int UnitSlotIndex { get; private set; }

        private Action<PlinkoSlotTrigger, PlinkoBallAgent> _onBallEntered;
        private SpriteRenderer _washRenderer;
        private SpriteRenderer _glowBarRenderer;
        private Color _baseWashColor;
        private Color _flashWashColor;
        private Color _baseGlowColor;
        private Color _flashGlowColor;
        private float _flashTimer;

        public void ConfigureUpper(
            PlinkoSlotType slotType,
            Action<PlinkoSlotTrigger, PlinkoBallAgent> callback,
            SpriteRenderer glowBarRenderer = null,
            Color? accentColor = null)
        {
            IsUpperSlot = true;
            UpperSlotType = slotType;
            UnitSlotIndex = -1;
            _onBallEntered = callback;
            CacheFlashVisual(glowBarRenderer, accentColor ?? Color.white);
        }

        public void ConfigureLower(
            int unitSlotIndex,
            Action<PlinkoSlotTrigger, PlinkoBallAgent> callback,
            SpriteRenderer glowBarRenderer = null,
            Color? accentColor = null)
        {
            IsUpperSlot = false;
            UnitSlotIndex = unitSlotIndex;
            _onBallEntered = callback;
            CacheFlashVisual(glowBarRenderer, accentColor ?? Color.white);
        }

        public void TriggerFlash()
        {
            _flashTimer = 0.28f;
            if (_washRenderer != null) _washRenderer.color = _flashWashColor;
            if (_glowBarRenderer != null) _glowBarRenderer.color = _flashGlowColor;
        }

        private void CacheFlashVisual(SpriteRenderer glowBar, Color accent)
        {
            _washRenderer = GetComponent<SpriteRenderer>();
            if (_washRenderer != null)
            {
                _baseWashColor = _washRenderer.color;
                _flashWashColor = new Color(accent.r, accent.g, accent.b, Mathf.Clamp01(_baseWashColor.a + 0.30f));
            }

            _glowBarRenderer = glowBar;
            if (_glowBarRenderer != null)
            {
                _baseGlowColor = _glowBarRenderer.color;
                _flashGlowColor = Color.Lerp(accent, Color.white, 0.35f);
                _flashGlowColor.a = 1f;
            }
        }

        private void Update()
        {
            if (_flashTimer <= 0f) return;
            _flashTimer -= Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_flashTimer / 0.28f);
            if (_washRenderer != null)
            {
                _washRenderer.color = Color.Lerp(_baseWashColor, _flashWashColor, t);
            }
            if (_glowBarRenderer != null)
            {
                _glowBarRenderer.color = Color.Lerp(_baseGlowColor, _flashGlowColor, t);
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            TryHandleTrigger(other);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            TryHandleTrigger(other);
        }

        private void TryHandleTrigger(Collider2D other)
        {
            PlinkoBallAgent ball = other.GetComponent<PlinkoBallAgent>();
            if (ball == null || !ball.CanTriggerSlot || ball.IsUpperBoard != IsUpperSlot) return;
            TriggerFlash();
            _onBallEntered?.Invoke(this, ball);
        }
    }
}
