using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace ArknightsPlinko.UI
{
    public sealed class FloatingDamageTextPool : MonoBehaviour
    {
        private const float PopupDuration = 0.55f;
        private const float RiseDistance = 0.9f;
        private const int BattleVfxLayer = 14;

        private struct ActivePopup
        {
            public TextMeshPro Label;
            public float Elapsed;
            public Vector3 StartPos;
        }

        private readonly Stack<TextMeshPro> _inactive = new Stack<TextMeshPro>();
        private readonly List<ActivePopup> _active = new List<ActivePopup>();

        public void Spawn(Vector3 worldPos, float damage, bool isShielded)
        {
            TextMeshPro label = RentPopup();
            label.gameObject.SetActive(true);
            label.text = Mathf.RoundToInt(damage).ToString();
            label.color = isShielded ? new Color(0.45f, 0.85f, 1f, 1f) : new Color(1f, 0.92f, 0.45f, 1f);
            Vector3 startPos = worldPos + new Vector3(0f, 1.1f, 0f);
            label.transform.position = startPos;
            _active.Add(new ActivePopup
            {
                Label = label,
                Elapsed = 0f,
                StartPos = startPos
            });
        }

        public void ClearAll()
        {
            for (int i = 0; i < _active.Count; i++)
            {
                TextMeshPro label = _active[i].Label;
                if (label != null)
                {
                    label.gameObject.SetActive(false);
                    _inactive.Push(label);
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

                p.Label.transform.position = p.StartPos + new Vector3(0f, t * RiseDistance, 0f);
                Color c = p.Label.color;
                p.Label.color = new Color(c.r, c.g, c.b, 1f - t);
                _active[i] = p;
            }
        }

        private TextMeshPro RentPopup()
        {
            while (_inactive.Count > 0)
            {
                TextMeshPro cached = _inactive.Pop();
                if (cached != null)
                {
                    return cached;
                }
            }
            return CreatePopup();
        }

        private TextMeshPro CreatePopup()
        {
            GameObject go = new GameObject("DmgPopup");
            go.transform.SetParent(transform, false);
            go.layer = BattleVfxLayer;
            TextMeshPro tmp = go.AddComponent<TextMeshPro>();
            tmp.fontSize = 3.2f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.sortingOrder = 600;
            return tmp;
        }
    }
}
