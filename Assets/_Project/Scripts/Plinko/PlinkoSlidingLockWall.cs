using UnityEngine;

namespace ArknightsPlinko.Plinko
{
    /// <summary>
    /// 下层选兵槽的「竖直推进封锁墙」：
    /// 开局仅开放最内侧 T1（1 格），将外侧 T2/T3/T4（3 格）用竖直弹性反弹墙 + 半透明暗色磨砂幕帘封锁，
    /// 随后按总时长匀速向外侧平滑推进，小球撞击竖墙会水平弹回开放区，确保各兵种落球概率自然均衡。
    /// </summary>
    public sealed class PlinkoSlidingLockWall : MonoBehaviour
    {
        private const float WallColliderThickness = 0.14f;

        private float _mirrorX = 1f;
        private float _lowerCenterY;
        private float _lowerHeight;
        private float _startLocalX;
        private float _endLocalX;
        private float _totalDuration = 180f;
        private float _t2, _t3, _elapsed;
        private bool _customSchedule;
        private float _slotWidth = 1.9f;

        private Transform _wallBodyTransform;
        private Rigidbody2D _wallBody;
        private BoxCollider2D _wallCollider;
        private SpriteRenderer _curtainRenderer;
        private SpriteRenderer _edgeLineRenderer;
        private SpriteRenderer _edgeAuraRenderer;

        public float UnlockProgress { get; private set; }
        public float CurrentWallLocalX { get; private set; }
        public float TotalUnlockDuration => _totalDuration;
        public bool IsFullyUnlocked => UnlockProgress >= 0.999f;

        public void Initialize(
            float mirrorX,
            float boardWidth,
            float lowerCenterY,
            float lowerHeight,
            float totalUnlockDuration,
            int boardLayer,
            Sprite squareSprite,
            PhysicsMaterial2D bounceMat,
            Color accentColor)
        {
            _mirrorX = mirrorX >= 0f ? 1f : -1f;
            _lowerCenterY = lowerCenterY;
            _lowerHeight = lowerHeight;
            _slotWidth = boardWidth / 4f;
            _totalDuration = Mathf.Max(0.01f, totalUnlockDuration);

            // Start right between Slot 0 (T1 open) and Slot 1 (T2..T4 locked); slide uniformly to outer wall
            _startLocalX = (boardWidth * 0.5f - _slotWidth) * _mirrorX;
            _endLocalX = -(boardWidth * 0.5f) * _mirrorX;

            // 1. Semi-transparent dark frosted curtain covering the locked T2/T3/T4 region
            GameObject curtainObj = new GameObject("LockCurtain");
            curtainObj.transform.SetParent(transform, false);
            curtainObj.layer = boardLayer;
            _curtainRenderer = curtainObj.AddComponent<SpriteRenderer>();
            _curtainRenderer.sprite = squareSprite;
            _curtainRenderer.color = new Color32(26, 29, 33, 192);
            _curtainRenderer.sortingOrder = 15;

            // 2. Soft luminous glow strip behind the leading vertical barrier
            GameObject auraObj = new GameObject("LockEdgeAura");
            auraObj.transform.SetParent(transform, false);
            auraObj.layer = boardLayer;
            _edgeAuraRenderer = auraObj.AddComponent<SpriteRenderer>();
            _edgeAuraRenderer.sprite = squareSprite;
            Color barrierAccent = accentColor;
            _edgeAuraRenderer.color = new Color(barrierAccent.r, barrierAccent.g, barrierAccent.b, 0.07f);
            _edgeAuraRenderer.sortingOrder = 15;

            // 3. Crisp glowing vertical barrier line marking the moving lock boundary
            GameObject lineObj = new GameObject("LockEdgeLine");
            lineObj.transform.SetParent(transform, false);
            lineObj.layer = boardLayer;
            _edgeLineRenderer = lineObj.AddComponent<SpriteRenderer>();
            _edgeLineRenderer.sprite = squareSprite;
            _edgeLineRenderer.color = new Color(barrierAccent.r, barrierAccent.g, barrierAccent.b, 0.96f);
            _edgeLineRenderer.sortingOrder = 16;

            // 4. Vertical Kinematic Physics2D bounce wall spanning full chamber height (top wall -> bottom wall)
            GameObject wallObj = new GameObject("LockBounceWall");
            wallObj.transform.SetParent(transform, false);
            wallObj.layer = boardLayer;
            _wallBodyTransform = wallObj.transform;

            _wallBody = wallObj.AddComponent<Rigidbody2D>();
            _wallBody.bodyType = RigidbodyType2D.Kinematic;
            _wallBody.gravityScale = 0f;
            _wallBody.interpolation = RigidbodyInterpolation2D.Interpolate;
            _wallBody.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            _wallCollider = wallObj.AddComponent<BoxCollider2D>();
            _wallCollider.size = new Vector2(WallColliderThickness, Mathf.Max(0.5f, _lowerHeight - 0.08f));
            _wallCollider.sharedMaterial = bounceMat;

            ResetWall(_totalDuration);
        }

        public void ResetWall(float totalUnlockDuration)
        {
            _customSchedule = false;
            _totalDuration = Mathf.Max(0.01f, totalUnlockDuration);
            ApplyElapsed(0f, true);
        }

        // Times are the moments each slot is fully exposed. Keep the original
        // constant-speed calculation for evenly spaced and untuned matches.
        public void ApplyUnlockSchedule(float t2, float t3, float t4, float elapsedSeconds)
        {
            _t2 = Mathf.Max(0, t2);
            _t3 = Mathf.Max(_t2, t3);
            _totalDuration = Mathf.Max(_t3, t4);
            _customSchedule = _totalDuration <= 0 || _t2 != _totalDuration / 3f || _t3 != 2f * _totalDuration / 3f;
            ApplyElapsed(elapsedSeconds, true);
        }

        public void UpdateWall(float elapsedSeconds)
        {
            ApplyElapsed(elapsedSeconds, false);
        }

        public bool IsLocalXLocked(float localX)
        {
            if (IsFullyUnlocked) return false;
            return (CurrentWallLocalX - localX) * _mirrorX > 0.02f;
        }

        public bool IsSlotLocked(int slotIndex)
        {
            if (slotIndex <= 0 || IsFullyUnlocked) return false;
            return (CurrentWallLocalX - OpeningX(slotIndex)) * _mirrorX > 0f;
        }

        // The HUD reads the same opening as the gate, including its ball-width margin.
        public float SecondsUntilOpening(int slotIndex)
        {
            if (!IsSlotLocked(slotIndex)) return 0f;
            if (_customSchedule)
            {
                float start = slotIndex == 1 ? 0 : slotIndex == 2 ? _t2 : _t3;
                float end = slotIndex == 1 ? _t2 : slotIndex == 2 ? _t3 : _totalDuration;
                return Mathf.Max(0f, Mathf.Lerp(start, end, Clearance(slotIndex) / _slotWidth) - _elapsed);
            }
            float opening = Mathf.InverseLerp(_startLocalX, _endLocalX, OpeningX(slotIndex));
            return Mathf.Max(0f, (opening - UnlockProgress) * _totalDuration);
        }

        private static float Clearance(int slotIndex) => slotIndex >= 3 ? .36f : .30f;

        private float OpeningX(int slotIndex)
        {
            // Slot i (1..3) inner edge sits at (2 - i) * slotWidth * mirrorX.
            // Require the sliding wall to clear a real ball-width opening into the slot before marking it unlocked.
            float slotInnerX = (2 - slotIndex) * _slotWidth * _mirrorX;
            return slotInnerX - Clearance(slotIndex) * _mirrorX;
        }

        public float GetSlotUnlockProgress(int slotIndex)
        {
            if (slotIndex <= 0 || IsFullyUnlocked) return 1f;
            float targetProgress = Mathf.Clamp01((float)slotIndex / 3f);
            return targetProgress > 0.001f ? Mathf.Clamp01(UnlockProgress / targetProgress) : 1f;
        }

        public bool TryGetOverlayState(out Vector3 curtainCenterWorld, out float lockedWidthFraction, out float unlockProgress)
        {
            unlockProgress = UnlockProgress;
            float fullSpan = Mathf.Abs(_startLocalX - _endLocalX);
            float lockedWidth = Mathf.Abs(CurrentWallLocalX - _endLocalX);
            lockedWidthFraction = fullSpan > 0.001f ? Mathf.Clamp01(lockedWidth / fullSpan) : 0f;

            float centerX = (_endLocalX + CurrentWallLocalX) * 0.5f;
            // Keep the countdown clear of the pegs running across the chamber center.
            curtainCenterWorld = transform.TransformPoint(new Vector3(centerX, _lowerCenterY + 0.50f, 0f));
            return !IsFullyUnlocked && lockedWidthFraction > 0.14f;
        }

        private void ApplyElapsed(float elapsedSeconds, bool instantTeleport)
        {
            _elapsed = Mathf.Max(0, elapsedSeconds);
            if (!_customSchedule) UnlockProgress = Mathf.Clamp01(elapsedSeconds / _totalDuration);
            else if (_elapsed < _t2) UnlockProgress = _elapsed / _t2 / 3f;
            else if (_elapsed < _t3) UnlockProgress = (1f + (_elapsed - _t2) / (_t3 - _t2)) / 3f;
            else if (_elapsed < _totalDuration) UnlockProgress = (2f + (_elapsed - _t3) / (_totalDuration - _t3)) / 3f;
            else UnlockProgress = 1f;
            CurrentWallLocalX = Mathf.Lerp(_startLocalX, _endLocalX, UnlockProgress);

            float lockedWidth = Mathf.Abs(CurrentWallLocalX - _endLocalX);
            bool active = lockedWidth > 0.04f && !IsFullyUnlocked;
            float curtainH = Mathf.Max(0.5f, _lowerHeight - 0.08f);

            if (_curtainRenderer != null)
            {
                _curtainRenderer.enabled = active;
                if (active)
                {
                    float centerX = (_endLocalX + CurrentWallLocalX) * 0.5f;
                    _curtainRenderer.transform.localPosition = new Vector3(centerX, _lowerCenterY, 0f);
                    _curtainRenderer.transform.localScale = new Vector3(lockedWidth, curtainH, 1f);
                }
            }

            if (_edgeLineRenderer != null)
            {
                _edgeLineRenderer.enabled = active;
                if (active)
                {
                    _edgeLineRenderer.transform.localPosition = new Vector3(CurrentWallLocalX, _lowerCenterY, 0f);
                    _edgeLineRenderer.transform.localScale = new Vector3(0.06f, curtainH, 1f);
                }
            }

            if (_edgeAuraRenderer != null)
            {
                _edgeAuraRenderer.enabled = active;
                if (active)
                {
                    _edgeAuraRenderer.transform.localPosition = new Vector3(CurrentWallLocalX - 0.06f * _mirrorX, _lowerCenterY, 0f);
                    _edgeAuraRenderer.transform.localScale = new Vector3(0.20f, curtainH, 1f);
                }
            }

            if (_wallCollider != null && _wallCollider.enabled != active)
            {
                _wallCollider.enabled = active;
            }

            if (_wallBodyTransform != null && active)
            {
                // Place collider slightly behind leading edge so its ball-facing front surface aligns exactly with CurrentWallLocalX
                float colLocalX = CurrentWallLocalX - (WallColliderThickness * 0.5f) * _mirrorX;
                Vector3 worldPos = transform.TransformPoint(new Vector3(colLocalX, _lowerCenterY, 0f));
                if (instantTeleport || !Application.isPlaying)
                {
                    _wallBodyTransform.position = worldPos;
                    if (_wallBody != null) _wallBody.position = new Vector2(worldPos.x, worldPos.y);
                }
                else if (_wallBody != null)
                {
                    _wallBody.MovePosition(new Vector2(worldPos.x, worldPos.y));
                }
            }
        }
    }
}
