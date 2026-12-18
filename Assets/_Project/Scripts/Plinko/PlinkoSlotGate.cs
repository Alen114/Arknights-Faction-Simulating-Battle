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

        public void Initialize(int slotIndex, float unlockAtSeconds, Collider2D blockerCollider, SpriteRenderer overlayRenderer)
        {
            SlotIndex = slotIndex;
            UnlockAtSeconds = Mathf.Max(0f, unlockAtSeconds);
            _blockerCollider = blockerCollider;
            _overlayRenderer = overlayRenderer;
            UpdateUnlock(0f);
        }

        public void ResetUnlock(float unlockAtSeconds)
        {
            UnlockAtSeconds = Mathf.Max(0f, unlockAtSeconds);
            UpdateUnlock(0f);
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

            if (_blockerCollider != null) _blockerCollider.enabled = IsLocked;
            if (_overlayRenderer != null) _overlayRenderer.enabled = IsLocked;
        }
    }
}
