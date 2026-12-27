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
            public float Elapsed, Duration, Width;
            public Vector3 StartPos;
            public Color BaseColor;
        }

        private const int BattleVfxLayer = 14;
        private readonly Stack<TextMeshPro> _inactive = new Stack<TextMeshPro>();
        private readonly List<ActivePopup> _active = new List<ActivePopup>();
        private Camera _camera;
        private TMP_FontAsset _font;
        private Material _ink;

        public int ActiveCount => _active.Count;
        public int PooledCount => _inactive.Count;

        public void SetCamera(Camera view) => _camera = view;

        public void Spawn(Vector3 worldPos, float damage, Color factionColor,
            bool subdued = false, bool wrapCrowdedHits = false)
        {
            int rounded = Mathf.Max(1, Mathf.RoundToInt(damage));
            bool heavy = rounded >= 90;
            float size = heavy ? 4.55f : 3.68f;
            if (subdued)
            {
                size *= .85f;
                factionColor.a *= .8f;
            }
            SpawnInternal(worldPos, rounded.ToString(), factionColor, size, heavy ? .72f : .60f, wrapCrowdedHits);
        }

        public void SpawnHeal(Vector3 worldPos, float healAmount)
        {
            int rounded = Mathf.Max(1, Mathf.RoundToInt(healAmount));
            SpawnInternal(worldPos, "+" + rounded, new Color32(109, 223, 181, 255), 3f, .65f);
        }

        public void ClearAll()
        {
            foreach (var popup in _active)
            {
                if (popup.Label == null) continue;
                popup.Label.gameObject.SetActive(false);
                _inactive.Push(popup.Label);
            }
            _active.Clear();
        }

        private void SpawnInternal(Vector3 origin, string text, Color color, float size, float duration,
            bool wrapCrowdedHits = false)
        {
            var label = _inactive.Count > 0 ? _inactive.Pop() : CreatePopup();
            label.gameObject.SetActive(true);
            label.fontSize = size;
            label.text = text;
            label.color = color;
            float width = label.GetPreferredValues(text).x;
            Vector3 position = FindSpace(origin, width, wrapCrowdedHits);
            label.transform.position = position;
            _active.Add(new ActivePopup
            {
                Label = label, Duration = duration, StartPos = position, Width = width, BaseColor = color
            });
        }

        // Adjacent hits keep their own values and colors. Reserve a short vertical path for each.
        private Vector3 FindSpace(Vector3 origin, float width, bool wrapCrowdedHits)
        {
            // Try the original row first. A second hit on a packed target
            // must check the overflow row too, especially for a 400 burst.
            int slots = wrapCrowdedHits ? 21 : 7;
            for (int slot = 0; slot < slots; ++slot)
            {
                int i = slot % 7;
                int lane = (i + 1) / 2 * (i % 2 == 0 ? -1 : 1);
                var candidate = origin + Vector3.right * (lane * .64f);
                if (slot >= 7) candidate.y += slot < 14 ? .68f : -.68f;
                float top = wrapCrowdedHits ? Mathf.Min(candidate.y + .56f, Ceiling(candidate.x)) : 0;
                bool free = true;
                foreach (var p in _active)
                {
                    if (p.Elapsed > p.Duration * .82f) continue;
                    if (Mathf.Abs(candidate.x - p.StartPos.x) >= (width + p.Width) * .5f + .07f) continue;
                    // A tall enemy and a short one may share the same HUD ceiling.
                    if (Mathf.Abs(candidate.y - p.StartPos.y) < .60f ||
                        (wrapCrowdedHits && Mathf.Abs(top - Mathf.Min(p.StartPos.y + .56f, Ceiling(p.StartPos.x))) < .40f))
                    {
                        free = false;
                        break;
                    }
                }
                if (free) return candidate;
            }
            return origin + Vector3.up * .43f;
        }

        private float Ceiling(float x)
        {
            if (_camera == null) return float.PositiveInfinity;
            float limit = _camera.transform.position.y + _camera.orthographicSize - .25f;
            float relativeX = Mathf.Abs(x - _camera.transform.position.x);
            if (relativeX > .38f * _camera.orthographicSize * _camera.aspect)
                limit -= _camera.orthographicSize * .25f;
            return limit;
        }

        private void Update()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                ActivePopup p = _active[i];
                p.Elapsed += Time.deltaTime;
                float t = p.Elapsed / p.Duration;
                if (p.Label == null || t >= 1f)
                {
                    if (p.Label != null)
                    {
                        p.Label.gameObject.SetActive(false);
                        _inactive.Push(p.Label);
                    }
                    _active.RemoveAt(i);
                    continue;
                }

                float rise = .56f * (1f - (1f - t) * (1f - t));
                Vector3 point = p.StartPos + Vector3.up * rise;
                point.y = Mathf.Min(point.y, Ceiling(point.x));
                p.Label.transform.position = point;
                Color c = p.BaseColor;
                c.a *= 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.49f, 1f, t));
                p.Label.color = c;
                _active[i] = p;
            }
        }

        private TextMeshPro CreatePopup()
        {
            var go = new GameObject("DmgPopup") { layer = BattleVfxLayer };
            go.transform.SetParent(transform, false);
            var label = go.AddComponent<TextMeshPro>();
            if (_ink == null)
            {
                _font = BattleNumerals.Hit ?? label.font;
                _ink = new Material(_font.material) { name = "Combat Numerals" };
                _ink.SetFloat("_FaceDilate", .03f);
                _ink.SetFloat("_OutlineWidth", .035f);
                _ink.SetColor("_OutlineColor", new Color32(23, 26, 29, 117));
                _ink.EnableKeyword("UNDERLAY_ON");
                _ink.SetColor("_UnderlayColor", new Color32(19, 16, 18, 195));
                _ink.SetFloat("_UnderlayOffsetX", .44f);
                _ink.SetFloat("_UnderlayOffsetY", -.56f);
                _ink.SetFloat("_UnderlayDilate", .08f);
                _ink.SetFloat("_UnderlaySoftness", .18f);
            }
            label.font = _font;
            label.fontSharedMaterial = _ink;
            label.fontStyle = FontStyles.Normal;
            label.alignment = TextAlignmentOptions.Center;
            label.characterSpacing = 1f;
            label.enableWordWrapping = false;
            label.sortingOrder = 610;
            return label;
        }

        private void OnDestroy()
        {
            if (_ink == null) return;
            if (Application.isPlaying) Destroy(_ink);
            else DestroyImmediate(_ink);
        }
    }
}
