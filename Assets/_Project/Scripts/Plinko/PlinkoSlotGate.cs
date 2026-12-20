using UnityEngine;

namespace ArknightsPlinko.Plinko
{
    public sealed class PlinkoSlotGate : MonoBehaviour
    {
        public int SlotIndex { get; private set; }
        public float UnlockAtSeconds { get; private set; }
        public bool IsLocked { get; private set; }
        public float UnlockProgress { get; private set; }

        private Collider2D _blockerCollider;
        private SpriteRenderer _overlayRenderer;
        private SpriteRenderer _unitIconRenderer;
        private SpriteRenderer _lockVeilRenderer;
        private Color _unlockedIconColor = Color.white;

        public void Initialize(
            int slotIndex,
            float unlockAtSeconds,
            Collider2D blockerCollider = null,
            SpriteRenderer overlayRenderer = null,
            SpriteRenderer unitIconRenderer = null,
            SpriteRenderer lockVeilRenderer = null)
        {
            SlotIndex = slotIndex;
            UnlockAtSeconds = Mathf.Max(0f, unlockAtSeconds);
            _blockerCollider = blockerCollider;
            _overlayRenderer = overlayRenderer;
            _unitIconRenderer = unitIconRenderer;
            _lockVeilRenderer = lockVeilRenderer;
            if (_unitIconRenderer != null)
            {
                _unlockedIconColor = _unitIconRenderer.color;
            }
            UpdateUnlock(0f);
        }

        public void ResetUnlock(float unlockAtSeconds)
        {
            UnlockAtSeconds = Mathf.Max(0f, unlockAtSeconds);
            UpdateUnlock(0f);
        }

        public void SyncExternalLockState(bool isLocked, float unlockProgress)
        {
            IsLocked = isLocked;
            UnlockProgress = Mathf.Clamp01(unlockProgress);
            ApplyVisualState();
        }

        public void UpdateUnlock(float elapsedSeconds)
        {
            if (UnlockAtSeconds <= 0f)
            {
                IsLocked = false;
                UnlockProgress = 1f;
            }
            else
            {
                UnlockProgress = Mathf.Clamp01(elapsedSeconds / UnlockAtSeconds);
                IsLocked = elapsedSeconds < UnlockAtSeconds;
            }

            ApplyVisualState();
        }

        private void ApplyVisualState()
        {
            if (_blockerCollider != null) _blockerCollider.enabled = IsLocked;
            if (_overlayRenderer != null) _overlayRenderer.enabled = IsLocked;
            if (_lockVeilRenderer != null) _lockVeilRenderer.enabled = IsLocked;
            if (_unitIconRenderer != null)
            {
                _unitIconRenderer.color = IsLocked
                    ? new Color(_unlockedIconColor.r * 0.45f, _unlockedIconColor.g * 0.45f, _unlockedIconColor.b * 0.45f, 0.72f)
                    : _unlockedIconColor;
            }
        }
    }
}
