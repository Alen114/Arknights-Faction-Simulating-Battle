using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace ArknightsPlinko.UI
{
    public sealed class FloatingDamageTextPool : MonoBehaviour
    {
        private struct ActivePopup
        {
            public TextMeshPro Label;
            public float Elapsed;
            public Vector3 StartPos;
            public float BaseFontSize;
        }

        private const int BattleVfxLayer = 14;
        private const float PopupDuration = 0.65f;

        private readonly Stack<TextMeshPro> _inactive = new Stack<TextMeshPro>();
        private readonly List<ActivePopup> _active = new List<ActivePopup>();
        private int _jitterSeed;

        public int ActiveCount => _active.Count;
        public int PooledCount => _inactive.Count;

        public void Spawn(Vector3 worldPos, float damage, bool isShielded)
        {
            TextMeshPro label = _inactive.Count > 0 ? _inactive.Pop() : CreatePopup();
            label.gameObject.SetActive(true);
            int rounded = Mathf.RoundToInt(damage);
            label.text = rounded.ToString();

            bool isHeavyHit = rounded >= 100;
            float fontSize = isHeavyHit ? 5.6f : 4.2f;
            label.fontSize = fontSize;
            label.fontStyle = isHeavyHit ? FontStyles.Bold : FontStyles.Normal;
            label.color = isShielded
                ? new Color(0.20f, 0.72f, 1.00f, 1f)
                : isHeavyHit
                    ? new Color(0.95f, 0.22f, 0.16f, 1f)
                    : new Color(0.18f, 0.20f, 0.24f, 1f);

            float jitterX = ((_jitterSeed++ % 5) - 2) * 0.14f;
            Vector3 startPos = worldPos + new Vector3(jitterX, 1.35f, 0f);
            label.transform.position = startPos;
            _active.Add(new ActivePopup { Label = label, Elapsed = 0f, StartPos = startPos, BaseFontSize = fontSize });
        }

        public void ClearAll()
        {
            for (int i = 0; i < _active.Count; i++)
            {
                if (_active[i].Label != null)
                {
                    _active[i].Label.gameObject.SetActive(false);
                    _inactive.Push(_active[i].Label);
                }
            }
            _active.Clear();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                ActivePopup p = _active[i];
                if (p.Label == null)
                {
                    _active.RemoveAt(i);
                    continue;
                }

                p.Elapsed += dt;
                float t = p.Elapsed / PopupDuration;
                if (t >= 1f)
                {
                    p.Label.gameObject.SetActive(false);
                    _inactive.Push(p.Label);
                    _active.RemoveAt(i);
                    continue;
                }

                // Quick initial pop-out then smooth rise
                float rise = Mathf.Sin(t * Mathf.PI * 0.5f) * 1.15f;
                p.Label.transform.position = p.StartPos + new Vector3(0f, rise, 0f);
                Color c = p.Label.color;
                p.Label.color = new Color(c.r, c.g, c.b, Mathf.Clamp01(1.25f - t * 1.25f));
                _active[i] = p;
            }
        }

        private TextMeshPro CreatePopup()
        {
            GameObject go = new GameObject("DmgPopup");
            go.transform.SetParent(transform, false);
            go.layer = BattleVfxLayer;
            TextMeshPro tmp = go.AddComponent<TextMeshPro>();
            tmp.fontSize = 4.2f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.sortingOrder = 600;
            return tmp;
        }
    }
}
