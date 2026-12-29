using TMPro;
using UnityEngine.UI;
using UnityEngine;
using ArknightsPlinko.Plinko;

namespace ArknightsPlinko.UI
{
    /// <summary>
    /// 将上半屏 UGUI 文字/计数标签与移动封锁墙倒计时按 PlinkoCamera 的实时世界坐标投影对齐，
    /// 彻底解决 Free Aspect / 任意屏幕比例下的文字偏位与裁切问题。
    /// </summary>
    [DefaultExecutionOrder(100)] // Sync after ResponsivePlinkoCamera updates its framing.
    public sealed class PlinkoHudAnchorSync : MonoBehaviour
    {
        [SerializeField] private Camera plinkoCamera;
        [SerializeField] private FactionPlinkoRig leftRig;
        [SerializeField] private FactionPlinkoRig rightRig;
        [SerializeField] private RectTransform[] leftUpperLabels = new RectTransform[3];
        [SerializeField] private RectTransform[] rightUpperLabels = new RectTransform[3];
        [SerializeField] private RectTransform[] leftLowerBadges = new RectTransform[4];
        [SerializeField] private RectTransform[] rightLowerBadges = new RectTransform[4];
        [SerializeField] private RectTransform leftSupplyBadge;
        [SerializeField] private RectTransform rightSupplyBadge;
        [SerializeField] private TextMeshProUGUI leftLockOverlayText;
        [SerializeField] private TextMeshProUGUI rightLockOverlayText;

        public void ConfigureReferences(
            Camera cam,
            FactionPlinkoRig left,
            FactionPlinkoRig right,
            RectTransform[] leftUpper,
            RectTransform[] rightUpper,
            RectTransform[] leftLower,
            RectTransform[] rightLower,
            RectTransform leftSupply,
            RectTransform rightSupply,
            TextMeshProUGUI leftLockOverlay = null,
            TextMeshProUGUI rightLockOverlay = null)
        {
            plinkoCamera = cam;
            leftRig = left;
            rightRig = right;
            leftUpperLabels = leftUpper;
            rightUpperLabels = rightUpper;
            leftLowerBadges = leftLower;
            rightLowerBadges = rightLower;
            leftSupplyBadge = leftSupply;
            rightSupplyBadge = rightSupply;
            leftLockOverlayText = leftLockOverlay;
            rightLockOverlayText = rightLockOverlay;
        }

        private Camera _rightCamera;
        private MatchHudController _hud;
        private RectTransform _portraitPanel;
        private RectTransform _mapPanel;

        private void Start()
        {
            _portraitPanel = transform.Find("CenterVsPanel") as RectTransform;
            _mapPanel = transform.Find("TacticalMapOuter") as RectTransform;
            _hud = GetComponent<MatchHudController>();
            if (plinkoCamera != null)
            {
                var framing = plinkoCamera.GetComponent<ResponsivePlinkoCamera>();
                _rightCamera = framing != null && framing.RightCamera != null ? framing.RightCamera : plinkoCamera;
                _rightCamera.backgroundColor = plinkoCamera.backgroundColor = new Color32(16, 18, 20, 255);
            }
            StyleBoard(leftUpperLabels, leftLowerBadges, leftLockOverlayText);
            StyleBoard(rightUpperLabels, rightLowerBadges, rightLockOverlayText);
        }

        private static void StyleBoard(RectTransform[] upper, RectTransform[] lower, TextMeshProUGUI notice)
        {
            string[] names = { "技能", "分裂", "出兵" };
            for (int i = 0; i < upper.Length; i++)
            {
                if (upper[i] == null) continue;
                var label = upper[i].GetComponent<TextMeshProUGUI>();
                label.text = names[i];
                label.fontSize = 20;
                label.color = new Color32(39, 43, 47, 255);
            }
            foreach (var slot in lower)
            {
                if (slot == null) continue;
                slot.sizeDelta = new Vector2(64, 26);
                slot.GetComponent<Image>().color = new Color32(30, 34, 37, 240);
                var count = slot.GetComponentInChildren<TextMeshProUGUI>(true);
                count.rectTransform.sizeDelta = slot.sizeDelta;
                count.fontSize = 16;
                count.enableWordWrapping = false;
            }
            if (notice == null) return;
            notice.outlineWidth = 0;
            notice.color = Color.white;
            notice.fontSize = 18;
            notice.enableWordWrapping = false;
            var icon = new GameObject("Lock", typeof(RectTransform)).AddComponent<Image>();
            icon.transform.SetParent(notice.transform, false);
            icon.sprite = Resources.Load<Sprite>("Broadcast/Lock");
            icon.raycastTarget = false;
            icon.rectTransform.sizeDelta = new Vector2(25, 25);
            icon.rectTransform.anchoredPosition = new Vector2(0, 15);
        }

        private void LateUpdate()
        {
            SyncAll();
        }

        public void SyncAll()
        {
            if (plinkoCamera == null || Screen.width <= 0 || Screen.height <= 0) return;

            Camera right = _rightCamera != null ? _rightCamera : plinkoCamera;
            float scale = SyncCenterPanels(right);
            SyncBoard(plinkoCamera, leftRig, leftUpperLabels, leftLowerBadges, leftSupplyBadge,
                leftLockOverlayText, ref _leftLockLabel, scale);
            SyncBoard(right, rightRig, rightUpperLabels, rightLowerBadges, rightSupplyBadge,
                rightLockOverlayText, ref _rightLockLabel, scale);
        }

        private void SyncBoard(Camera view, FactionPlinkoRig rig, RectTransform[] upper, RectTransform[] lower,
            RectTransform supply, TextMeshProUGUI notice, ref int lastLabel, float scale)
        {
            if (rig == null) return;
            for (int i = 0; i < upper.Length; i++)
                SnapSingleRectToWorld(view, upper[i], rig.GetUpperSlotWorldPos(i), scale);
            for (int i = 0; i < lower.Length; i++)
                SnapSingleRectToWorld(view, lower[i], rig.GetLowerSlotWorldPos(i) + Vector3.up * .075f, scale);
            SnapSingleRectToWorld(view, supply, rig.GetSupplyBadgeWorldPos(), scale);
            SyncLockWallOverlay(view, rig, notice, ref lastLabel, scale);
        }

        private float SyncCenterPanels(Camera rightView)
        {
            if (_portraitPanel == null || _mapPanel == null || leftRig == null || rightRig == null) return 1f;
            const float halfBoard = PlinkoBoardGenerator.BoardWidth * .5f;
            const float inset = .18f;
            const float designWidth = 614f, portraitHeight = 242f, mapHeight = 123f, gap = 9f;
            var left = leftRig.transform.TransformPoint(Vector3.right * (halfBoard + inset));
            var right = rightRig.transform.TransformPoint(Vector3.left * (halfBoard + inset));
            var a = ProjectToCanvas(plinkoCamera, left);
            var b = ProjectToCanvas(rightView, right);
            var canvas = ((RectTransform)transform).rect;
            float availableWidth = (b.x - a.x) * canvas.width;
            float availableHeight = plinkoCamera.rect.height * canvas.height;
            // Match the physical board height. Extra width belongs to the backgrounds,
            // never to a non-uniform scale on the labels or the live characters.
            float scale = Mathf.Min(availableWidth * PlinkoLayout.HeightScale / designWidth, availableHeight / 410f);
            if (scale <= 0f) return 1f;
            float width = availableWidth / scale;
            Vector2 center = (a + b) * .5f;
            FitPanel(_portraitPanel, center, new Vector2(width, portraitHeight), (mapHeight + gap) * .5f, scale);
            FitPanel(_mapPanel, center, new Vector2(width, mapHeight), -(portraitHeight + gap) * .5f, scale);
            if (_hud != null) _hud.FitShowcase(width / portraitHeight);
            return scale;
        }

        private static void FitPanel(RectTransform panel, Vector2 center, Vector2 size, float y, float scale)
        {
            panel.anchorMin = panel.anchorMax = center;
            panel.sizeDelta = size;
            panel.anchoredPosition = Vector2.up * (y * scale);
            panel.localScale = new Vector3(scale, scale, 1f);
        }

        private int _leftLockLabel = -1, _rightLockLabel = -1;

        private void SyncLockWallOverlay(Camera view, FactionPlinkoRig rig, TextMeshProUGUI overlayText, ref int lastLabel, float scale)
        {
            if (rig == null || overlayText == null) return;
            bool visible = rig.TryGetLockWallOverlayState(out Vector3 centerWorld, out float widthFrac, out _);
            var wall = rig.GetLowerLockWall();
            int next = 1;
            while (visible && next <= 3 && !wall.IsSlotLocked(next)) next++;
            if (!visible || next > 3)
            {
                if (overlayText.gameObject.activeSelf) overlayText.gameObject.SetActive(false);
                return;
            }

            if (!overlayText.gameObject.activeSelf) overlayText.gameObject.SetActive(true);
            SnapSingleRectToWorld(view, overlayText.rectTransform, centerWorld, scale);

            int remaining = Mathf.CeilToInt(wall.SecondsUntilOpening(next));
            bool wide = widthFrac > .39f;
            int key = remaining * 2 + (wide ? 1 : 0);
            if (key == lastLabel) return;
            lastLabel = key;
            string prefix = wide ? "下一兵种   " : "";
            overlayText.text = $"\n{prefix}{remaining / 60:00}:{remaining % 60:00}";
        }

        private static Vector2 ProjectToCanvas(Camera camera, Vector3 worldPos)
        {
            Vector3 sp = camera.WorldToViewportPoint(worldPos);
            Rect view = camera.rect;
            return new Vector2(Mathf.Clamp01(view.x + sp.x * view.width), Mathf.Clamp01(view.y + sp.y * view.height));
        }

        private static void SnapSingleRectToWorld(Camera view, RectTransform rt, Vector3 worldPos, float scale)
        {
            if (rt == null) return;
            Vector2 anchor = ProjectToCanvas(view, worldPos);
            rt.localScale = new Vector3(scale, scale, 1f);
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.anchoredPosition = Vector2.zero;
        }
    }
}
