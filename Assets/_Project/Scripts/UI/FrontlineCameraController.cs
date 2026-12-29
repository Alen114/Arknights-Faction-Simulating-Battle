using System.Collections.Generic;
using UnityEngine;
using ArknightsPlinko.Battle;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.UI
{
    public sealed class FrontlineCameraController : MonoBehaviour
    {
        private const float TowerViewportMargin = 3.6f;

        [SerializeField] private float smoothTime = 0.35f;
        [SerializeField] private float keyboardPanSpeed = 14f;

        private Camera _camera;
        private float _laneLength = 40f;
        private float _laneOriginX;
        private float _smoothVel;
        private bool _manualOverride;
        private Vector3 _lastDragPos;
        private bool _isDragging;

        public bool IsManualOverride => _manualOverride;

        public void Configure(Camera cam, float laneLength, float laneOriginX = 0f)
        {
            _camera = cam;
            _laneLength = Mathf.Max(1f, laneLength);
            _laneOriginX = laneOriginX;
            _manualOverride = false;
            _isDragging = false;
            _smoothVel = 0f;

            if (_camera != null)
            {
                Vector3 pos = _camera.transform.position;
                pos.x = _laneOriginX + _laneLength * 0.5f;
                _camera.transform.position = pos;
            }
        }

        public void LockToFrontline()
        {
            _manualOverride = false;
            _isDragging = false;
            _smoothVel = 0f;
        }

        public void UpdateTracking(IReadOnlyList<BattleUnitState> units, float unscaledDt)
        {
            if (_camera == null) return;
            float halfW = _camera.orthographicSize * _camera.aspect;

            if (Input.GetKeyDown(KeyCode.Space))
            {
                LockToFrontline();
            }

            float keyPan = 0f;
            if (Input.GetKey(KeyCode.A)) keyPan -= 1f;
            if (Input.GetKey(KeyCode.D)) keyPan += 1f;
            if (Mathf.Abs(keyPan) > 0.01f)
            {
                _manualOverride = true;
                _isDragging = false;
                MoveCameraX(_camera.transform.position.x + keyPan * keyboardPanSpeed * unscaledDt, halfW);
                return;
            }

            if (Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2))
            {
                _isDragging = true;
                _manualOverride = true;
                _lastDragPos = Input.mousePosition;
            }
            else if (Input.GetMouseButtonUp(1) || Input.GetMouseButtonUp(2))
            {
                if (!Input.GetMouseButton(1) && !Input.GetMouseButton(2))
                {
                    _isDragging = false;
                }
            }

            if (_isDragging)
            {
                if (!Input.GetMouseButton(1) && !Input.GetMouseButton(2))
                {
                    _isDragging = false;
                }
                else
                {
                    Vector3 delta = Input.mousePosition - _lastDragPos;
                    _lastDragPos = Input.mousePosition;
                    float worldPerPixel = (halfW * 2f) / Mathf.Max(1f, Screen.width);
                    MoveCameraX(_camera.transform.position.x - delta.x * worldPerPixel, halfW);
                    return;
                }
            }

            if (_manualOverride) return;

            float currentLocalX = _camera.transform.position.x - _laneOriginX;
            float targetLocalX = ComputeClampedFrontlineX(units, _laneLength, halfW, TowerViewportMargin, currentLocalX);
            float nextLocalX = Mathf.SmoothDamp(currentLocalX, targetLocalX, ref _smoothVel, smoothTime, Mathf.Infinity, Mathf.Max(0.001f, unscaledDt));
            MoveCameraX(_laneOriginX + nextLocalX, halfW);
        }

        private void MoveCameraX(float worldX, float halfW)
        {
            float leftBound = -TowerViewportMargin;
            float rightBound = _laneLength + TowerViewportMargin;
            float totalSpan = rightBound - leftBound;
            float minX = _laneOriginX + (halfW * 2f >= totalSpan ? _laneLength * 0.5f : leftBound + halfW);
            float maxX = _laneOriginX + (halfW * 2f >= totalSpan ? _laneLength * 0.5f : rightBound - halfW);
            Vector3 pos = _camera.transform.position;
            pos.x = Mathf.Clamp(worldX, minX, maxX);
            _camera.transform.position = pos;
        }

        public static float ComputeClampedFrontlineX(IReadOnlyList<BattleUnitState> units, float laneLength, float halfViewWidth, float outerMargin = 0f, float? currentX = null)
        {
            float safeLane = Mathf.Max(0.01f, laneLength);
            float safeHalfW = Mathf.Max(0f, halfViewWidth);
            float safeMargin = Mathf.Max(0f, outerMargin);
            float maxLeft = 0f;
            float minRight = safeLane;
            bool hasLeft = false;
            bool hasRight = false;
            float cameraX = currentX ?? safeLane * 0.5f;
            float? closestSummon = null;

            if (units != null)
            {
                for (int i = 0; i < units.Count; i++)
                {
                    BattleUnitState u = units[i];
                    // Relics have a dedicated tower feed. The non-attacking sea boss
                    // only attracts the camera when there are no fighters left.
                    if (u == null || !u.IsAlive || u.IsRelic) continue;
                    if ((u.IsSummon && !u.IsCleaner) || u.IsMaritus)
                    {
                        if (!closestSummon.HasValue || Mathf.Abs(u.X - cameraX) < Mathf.Abs(closestSummon.Value - cameraX))
                            closestSummon = u.X;
                        continue;
                    }
                    if (u.Side == FactionSide.Left)
                    {
                        if (!hasLeft || u.X > maxLeft) maxLeft = u.X;
                        hasLeft = true;
                    }
                    else
                    {
                        if (!hasRight || u.X < minRight) minRight = u.X;
                        hasRight = true;
                    }
                }
            }

            float rawMid;
            if (hasLeft && hasRight)
            {
                // Keep the nearer front in view until both sides fit, then track the midpoint as usual.
                float mid = (maxLeft + minRight) * 0.5f;
                float focus = Mathf.Abs(maxLeft - cameraX) <= Mathf.Abs(minRight - cameraX) ? maxLeft : minRight;
                float room = safeHalfW * 0.72f;
                rawMid = Mathf.Clamp(mid, focus - room, focus + room);
            }
            else if (hasLeft || hasRight) rawMid = hasLeft ? maxLeft : minRight;
            else rawMid = closestSummon ?? safeLane * 0.5f;
            float minEdge = -safeMargin;
            float maxEdge = safeLane + safeMargin;
            if (safeHalfW * 2f >= (maxEdge - minEdge)) return safeLane * 0.5f;
            return Mathf.Clamp(rawMid, minEdge + safeHalfW, maxEdge - safeHalfW);
        }
    }
}
