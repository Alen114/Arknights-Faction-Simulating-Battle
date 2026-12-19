using UnityEngine;
using ArknightsPlinko.Plinko;

namespace ArknightsPlinko.UI
{
    /// <summary>
    /// 将上半屏 UGUI 文字/计数标签按 PlinkoCamera 的实时世界坐标投影对齐，
    /// 彻底解决 Free Aspect / 任意屏幕比例下的文字偏位与裁切问题。
    /// </summary>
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

        public void ConfigureReferences(
            Camera cam,
            FactionPlinkoRig left,
            FactionPlinkoRig right,
            RectTransform[] leftUpper,
            RectTransform[] rightUpper,
            RectTransform[] leftLower,
            RectTransform[] rightLower,
            RectTransform leftSupply,
            RectTransform rightSupply)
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
        }

        private void LateUpdate()
        {
            SyncAll();
        }

        public void SyncAll()
        {
            if (plinkoCamera == null || Screen.width <= 0 || Screen.height <= 0) return;

            if (leftRig != null)
            {
                for (int i = 0; i < 3; i++)
                {
                    SnapRectToWorld(leftUpperLabels, i, leftRig.GetUpperSlotWorldPos(i));
                }
                for (int i = 0; i < 4; i++)
                {
                    SnapRectToWorld(leftLowerBadges, i, leftRig.GetLowerSlotWorldPos(i));
                }
                SnapSingleRectToWorld(leftSupplyBadge, leftRig.GetSupplyBadgeWorldPos());
            }

            if (rightRig != null)
            {
                for (int i = 0; i < 3; i++)
                {
                    SnapRectToWorld(rightUpperLabels, i, rightRig.GetUpperSlotWorldPos(i));
                }
                for (int i = 0; i < 4; i++)
                {
                    SnapRectToWorld(rightLowerBadges, i, rightRig.GetLowerSlotWorldPos(i));
                }
                SnapSingleRectToWorld(rightSupplyBadge, rightRig.GetSupplyBadgeWorldPos());
            }
        }

        private void SnapRectToWorld(RectTransform[] arr, int idx, Vector3 worldPos)
        {
            if (arr == null || idx < 0 || idx >= arr.Length) return;
            SnapSingleRectToWorld(arr[idx], worldPos);
        }

        private void SnapSingleRectToWorld(RectTransform rt, Vector3 worldPos)
        {
            if (rt == null) return;
            Vector3 sp = plinkoCamera.WorldToScreenPoint(worldPos);
            float nx = Mathf.Clamp01(sp.x / Screen.width);
            float ny = Mathf.Clamp01(sp.y / Screen.height);
            Vector2 anchor = new Vector2(nx, ny);
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.anchoredPosition = Vector2.zero;
        }
    }
}
