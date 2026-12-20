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
            public float Duration;
            public Vector3 StartPos;
            public float DriftX;
            public float RiseHeight;
            public float TargetScale;
            public Color BaseColor;
        }

        private const int BattleVfxLayer = 14;
        private const float DefaultDuration = 0.72f;

        private readonly Stack<TextMeshPro> _inactive = new Stack<TextMeshPro>();
        private readonly List<ActivePopup> _active = new List<ActivePopup>();
        private int _jitterSeed;

        public int ActiveCount => _active.Count;
        public int PooledCount => _inactive.Count;

        public void Spawn(Vector3 worldPos, float damage, bool isShielded)
        {
            int rounded = Mathf.Max(1, Mathf.RoundToInt(damage));
            bool isHeavyHit = rounded >= 90;

            Color col = isShielded
                ? new Color(0.38f, 0.88f, 1.00f, 1f)
                : isHeavyHit
                    ? new Color(1.00f, 0.36f, 0.22f, 1f)
                    : new Color(0.99f, 0.96f, 0.88f, 1f);

            float scale = isHeavyHit ? 1.38f : 1.00f;
            float rise = isHeavyHit ? 1.48f : 1.15f;
            SpawnInternal(worldPos, rounded.ToString(), col, scale, rise, isHeavyHit ? 0.82f : DefaultDuration, isHeavyHit);
        }

        public void SpawnHeal(Vector3 worldPos, float healAmount)
        {
            int rounded = Mathf.Max(1, Mathf.RoundToInt(healAmount));
            SpawnInternal(worldPos, "+" + rounded, new Color(0.32f, 0.96f, 0.62f, 1f), 1.08f, 1.22f, 0.78f, false);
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

        private void SpawnInternal(
            Vector3 worldPos,
            string text,
            Color color,
            float targetScale,
            float riseHeight,
            float duration,
            bool isHeavy)
        {
            TextMeshPro label = _inactive.Count > 0 ? _inactive.Pop() : CreatePopup();
            label.gameObject.SetActive(true);
            label.text = text;
            label.fontSize = isHeavy ? 5.8f : 4.5f;
            label.fontStyle = FontStyles.Bold;
            label.color = color;

            int slot = _jitterSeed++ % 7;
            float jitterX = (slot - 3) * 0.16f;
            float jitterY = (slot % 3) * 0.14f;
            Vector3 startPos = worldPos + new Vector3(jitterX, 1.68f + jitterY, 0f);
            label.transform.position = startPos;
            label.transform.localScale = Vector3.one * (targetScale * 0.55f);

            _active.Add(new ActivePopup
            {
                Label = label,
                Elapsed = 0f,
                Duration = duration,
                StartPos = startPos,
                DriftX = jitterX * 0.85f,
                RiseHeight = riseHeight,
                TargetScale = targetScale,
                BaseColor = color
            });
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
                float t = p.Elapsed / p.Duration;
                if (t >= 1f)
                {
                    p.Label.gameObject.SetActive(false);
                    _inactive.Push(p.Label);
                    _active.RemoveAt(i);
                    continue;
                }

                // Punchy pop-in overshoot (0.55 -> 1.26 -> 1.0) then gentle taper
                float scaleMult;
                if (t < 0.14f)
                {
                    float u = t / 0.14f;
                    scaleMult = Mathf.Lerp(0.55f, 1.26f, 1f - (1f - u) * (1f - u));
                }
                else if (t < 0.28f)
                {
                    float u = (t - 0.14f) / 0.14f;
                    scaleMult = Mathf.Lerp(1.26f, 1.00f, u);
                }
                else
                {
                    scaleMult = Mathf.Lerp(1.00f, 0.90f, (t - 0.28f) / 0.72f);
                }
                p.Label.transform.localScale = Vector3.one * (p.TargetScale * scaleMult);

                // Smooth ease-out arc rise + subtle fan-out
                float easeOut = 1f - (1f - t) * (1f - t);
                float rise = easeOut * p.RiseHeight;
                p.Label.transform.position = p.StartPos + new Vector3(p.DriftX * easeOut, rise, 0f);

                // Hold full crisp opacity for first 58%, then smooth fade
                float alpha = t < 0.58f ? 1f : Mathf.Clamp01(1f - (t - 0.58f) / 0.42f);
                p.Label.color = new Color(p.BaseColor.r, p.BaseColor.g, p.BaseColor.b, alpha);
                _active[i] = p;
            }
        }

        private TextMeshPro CreatePopup()
        {
            GameObject go = new GameObject("DmgPopup");
            go.transform.SetParent(transform, false);
            go.layer = BattleVfxLayer;
            TextMeshPro tmp = go.AddComponent<TextMeshPro>();
            tmp.fontSize = 4.5f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.sortingOrder = 610;
            tmp.outlineWidth = 0.26f;
            tmp.outlineColor = new Color32(12, 16, 22, 255);
            return tmp;
        }
    }
}
