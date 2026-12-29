using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using ArknightsPlinko.Battle;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.UI
{
    public sealed class TacticalMapUI : MonoBehaviour
    {
        private const string DotsContainerName = "DotsContainer";
        private const string DefaultViewportFrameName = "ViewportFrame";

        [SerializeField] private RectTransform mapContainer;
        [SerializeField] private RectTransform viewportFrame;
        [SerializeField] private RawImage liveFeedImage;
        [SerializeField] private Camera tacticalCamera;

        private RectTransform _dotsContainer;
        private readonly List<Image> _dotPool = new List<Image>();
        private RenderTexture _liveRenderTexture;
        private Color _leftColor = Color.green;
        private Color _rightColor = Color.yellow;

        public RectTransform MapContainer => mapContainer;
        public RectTransform ViewportFrame => viewportFrame;

        public void ConfigureReferences(RectTransform container, RectTransform frame, RawImage liveFeed = null, Camera overviewCamera = null)
        {
            mapContainer = container;
            viewportFrame = frame;
            liveFeedImage = liveFeed;
            tacticalCamera = overviewCamera;
            EnsureViewportOnTop();
        }

        private void OnDestroy()
        {
            ReleaseLiveRenderTexture();
        }

        public void Initialize(Color leftColor, Color rightColor)
        {
            Initialize(mapContainer, viewportFrame, leftColor, rightColor);
        }

        public void Initialize(RectTransform container, RectTransform frame, Color leftColor, Color rightColor)
        {
            if (container != null)
            {
                mapContainer = container;
            }
            else if (mapContainer == null)
            {
                mapContainer = GetComponent<RectTransform>();
            }

            if (frame != null && !IsOwnedDotOrContainer(frame))
            {
                viewportFrame = frame;
            }
            else if (viewportFrame == null)
            {
                viewportFrame = ResolveDefaultViewportFrame();
            }

            _leftColor = leftColor;
            _rightColor = rightColor;

            EnsureDotsContainer();
            SetupLiveFeedIfConfigured();
            Clear();
            EnsureViewportOnTop();
        }

        private void SetupLiveFeedIfConfigured()
        {
            // Headless tests have no graphics device for the offscreen tactical camera.
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            if (liveFeedImage == null || tacticalCamera == null) return;
            if (_liveRenderTexture == null)
            {
                _liveRenderTexture = new RenderTexture(1280, 160, 16);
                _liveRenderTexture.name = "TacticalMapLiveRT";
            }
            tacticalCamera.targetTexture = _liveRenderTexture;
            tacticalCamera.enabled = true;
            tacticalCamera.backgroundColor = new Color32(84, 90, 96, 255);
            liveFeedImage.texture = _liveRenderTexture;
            liveFeedImage.color = Color.white;
            liveFeedImage.enabled = true;
            if (_dotsContainer != null)
            {
                _dotsContainer.gameObject.SetActive(false);
            }
        }

        private void ReleaseLiveRenderTexture()
        {
            if (tacticalCamera != null && tacticalCamera.targetTexture == _liveRenderTexture)
            {
                tacticalCamera.targetTexture = null;
            }
            if (liveFeedImage != null && liveFeedImage.texture == _liveRenderTexture)
            {
                liveFeedImage.texture = null;
            }
            if (_liveRenderTexture != null)
            {
                _liveRenderTexture.Release();
                if (Application.isPlaying) Destroy(_liveRenderTexture);
                else DestroyImmediate(_liveRenderTexture);
                _liveRenderTexture = null;
            }
        }

        public void Clear()
        {
            for (int i = 0; i < _dotPool.Count; i++)
            {
                if (_dotPool[i] != null)
                {
                    _dotPool[i].gameObject.SetActive(false);
                }
            }
        }

        public void Refresh(BattleSimulation sim, Camera battleCamera, float laneOriginX)
        {
            if (sim == null || mapContainer == null) return;

            EnsureDotsContainer();

            bool usingLiveFeed = liveFeedImage != null && tacticalCamera != null && _liveRenderTexture != null;
            float visibleSpan = sim.LaneLength;
            if (usingLiveFeed)
            {
                float safeLen = Mathf.Max(1f, sim.LaneLength);
                // Project into the displayed rectangle. The texture resolution only controls sampling.
                Rect area = mapContainer.rect;
                float aspect = area.width > 0f && area.height > 0f ? area.width / area.height : 5f;
                tacticalCamera.orthographic = true;
                tacticalCamera.aspect = aspect;
                const float towerPadding = 1.8f; // Include both halos and the full tower health bars.
                tacticalCamera.orthographicSize = Mathf.Max(2.65f, (safeLen * .5f + towerPadding) / aspect);
                visibleSpan = 2f * tacticalCamera.orthographicSize * aspect;
                float centerY = battleCamera != null ? battleCamera.transform.position.y : tacticalCamera.transform.position.y;
                if (battleCamera != null)
                    centerY -= Mathf.Clamp(3.2f - tacticalCamera.orthographicSize, 0f, .3f);
                tacticalCamera.transform.position = new Vector3(laneOriginX + safeLen * .5f, centerY, -10f);
            }
            else
            {
                IReadOnlyList<BattleUnitState> units = sim.Units;
                int activeDots = 0;
                float width = mapContainer.rect.width;
                float safeLaneLength = Mathf.Max(0.01f, sim.LaneLength);

                for (int i = 0; i < units.Count; i++)
                {
                    BattleUnitState u = units[i];
                    if (u == null || !u.IsAlive || (u.IsSummon && !u.IsRelic)) continue;

                    Image dot = GetOrCreateDot(activeDots++);
                    dot.gameObject.SetActive(true);
                    dot.color = u.Side == FactionSide.Left ? _leftColor : _rightColor;
                    float nx = Mathf.Clamp01(u.X / safeLaneLength);
                    dot.rectTransform.anchoredPosition = new Vector2((nx - 0.5f) * width, u.VisualYOffset * 12f);
                }

                for (int i = activeDots; i < _dotPool.Count; i++)
                {
                    if (_dotPool[i] != null)
                    {
                        _dotPool[i].gameObject.SetActive(false);
                    }
                }
            }

            if (viewportFrame != null && battleCamera != null)
            {
                float halfW = battleCamera.orthographicSize * battleCamera.aspect;
                float viewOrigin = laneOriginX - (visibleSpan - sim.LaneLength) * .5f;
                Vector2 span = ComputeViewportNormalizedRange(battleCamera.transform.position.x - viewOrigin, halfW, visibleSpan);
                viewportFrame.anchorMin = new Vector2(span.x, 0f);
                viewportFrame.anchorMax = new Vector2(span.y, 1f);
                viewportFrame.offsetMin = Vector2.zero;
                viewportFrame.offsetMax = Vector2.zero;
                EnsureViewportOnTop();
            }
        }

        public static Vector2 ComputeViewportNormalizedRange(float camLocalX, float halfViewWidth, float laneLength)
        {
            float safeLen = Mathf.Max(0.01f, laneLength);
            float safeHalfW = Mathf.Max(0f, halfViewWidth);
            float minN = Mathf.Clamp01((camLocalX - safeHalfW) / safeLen);
            float maxN = Mathf.Clamp01((camLocalX + safeHalfW) / safeLen);
            return new Vector2(minN, maxN);
        }

        private void EnsureDotsContainer()
        {
            if (mapContainer == null) return;

            if (_dotsContainer == null)
            {
                Transform existing = mapContainer.Find(DotsContainerName);
                if (existing != null)
                {
                    _dotsContainer = existing.GetComponent<RectTransform>();
                }
            }

            if (_dotsContainer == null)
            {
                GameObject go = new GameObject(DotsContainerName, typeof(RectTransform));
                go.transform.SetParent(mapContainer, false);
                _dotsContainer = go.GetComponent<RectTransform>();
            }
            else if (_dotsContainer.parent != mapContainer)
            {
                _dotsContainer.SetParent(mapContainer, false);
            }

            _dotsContainer.anchorMin = Vector2.zero;
            _dotsContainer.anchorMax = Vector2.one;
            _dotsContainer.pivot = new Vector2(0.5f, 0.5f);
            _dotsContainer.offsetMin = Vector2.zero;
            _dotsContainer.offsetMax = Vector2.zero;
            _dotsContainer.SetAsFirstSibling();
        }

        private void EnsureViewportOnTop()
        {
            if (viewportFrame != null && mapContainer != null && viewportFrame.parent == mapContainer)
            {
                viewportFrame.SetAsLastSibling();
            }
        }

        private RectTransform ResolveDefaultViewportFrame()
        {
            if (mapContainer == null) return null;

            Transform named = mapContainer.Find(DefaultViewportFrameName);
            RectTransform namedRt = named as RectTransform;
            if (namedRt != null && !IsOwnedDotOrContainer(namedRt))
            {
                return namedRt;
            }

            for (int i = 0; i < mapContainer.childCount; i++)
            {
                RectTransform childRt = mapContainer.GetChild(i) as RectTransform;
                if (childRt != null && !IsOwnedDotOrContainer(childRt))
                {
                    return childRt;
                }
            }

            return null;
        }

        private bool IsOwnedDotOrContainer(RectTransform candidate)
        {
            if (candidate == null) return false;
            if (_dotsContainer != null && (candidate == _dotsContainer || candidate.parent == _dotsContainer))
            {
                return true;
            }

            if (candidate.name == DotsContainerName)
            {
                return true;
            }

            for (int i = 0; i < _dotPool.Count; i++)
            {
                if (_dotPool[i] != null && _dotPool[i].rectTransform == candidate)
                {
                    return true;
                }
            }

            return false;
        }

        private Image GetOrCreateDot(int index)
        {
            Transform dotParent = _dotsContainer != null ? (Transform)_dotsContainer : mapContainer;
            while (_dotPool.Count <= index)
            {
                GameObject go = new GameObject("MapDot_" + _dotPool.Count);
                go.transform.SetParent(dotParent, false);
                Image img = go.AddComponent<Image>();
                img.raycastTarget = false;
                RectTransform rt = img.rectTransform;
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(4f, 10f);
                _dotPool.Add(img);
            }
            return _dotPool[index];
        }
    }
}
