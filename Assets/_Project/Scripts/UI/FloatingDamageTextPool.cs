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
            public Vector2 Flight;
            public bool FromVictim => Flight.y > 0f;
            public bool Placed, Subdued;
            public float HalfHeight, EndY;
            public Color BaseColor;
        }

        private const int BattleVfxLayer = 14;
        private readonly Stack<TextMeshPro> _inactive = new Stack<TextMeshPro>();
        private readonly List<ActivePopup> _active = new List<ActivePopup>();
        private Camera _camera;
        private bool _onGroundLine;
        private System.Random _flightRandom;
        private TMP_FontAsset _font;
        private Material _ink;
        private MaterialPropertyBlock _hitShadow;

        public int ActiveCount => _active.Count;
        public int PooledCount => _inactive.Count;

        public void SetCamera(Camera view, bool onGroundLine = false, bool scatterDamage = false)
        {
            _camera = view;
            _onGroundLine = onGroundLine;
            // Keep the presentation stream independent of plinko and combat.
            _flightRandom = scatterDamage ? new System.Random(307) : null;
        }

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
            // EP03 hits share the victim's origin. A simultaneous volley may
            // overlap, but it can never spread into extra rows or neighbouring lanes.
            Vector2 flight = Vector2.zero;
            if (_flightRandom != null)
            {
                // Vary travel slightly along the same three rays. Neighbours hit on
                // one frame should not form a single long number on a shared baseline.
                int direction = _flightRandom.Next(-1, 2);
                float rise = Mathf.Lerp(.52f, .94f, (float)_flightRandom.NextDouble());
                flight = new Vector2(direction * .42f * rise, rise);
            }
            SpawnInternal(worldPos, rounded.ToString(), factionColor, size, heavy ? .72f : .60f, wrapCrowdedHits, subdued, flight);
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
            bool wrapCrowdedHits = false, bool subdued = false, Vector2 flight = default)
        {
            var label = _inactive.Count > 0 ? _inactive.Pop() : CreatePopup();
            label.gameObject.SetActive(true);
            label.fontSize = size;
            label.text = text;
            bool fromVictim = flight.y > 0f;
            label.color = fromVictim ? new Color(color.r, color.g, color.b, 0f) : color;
            if (fromVictim && _hitShadow == null)
            {
                _hitShadow = new MaterialPropertyBlock();
                _hitShadow.SetColor("_UnderlayColor", new Color32(10, 9, 14, 248));
                _hitShadow.SetFloat("_UnderlayDilate", .19f);
                _hitShadow.SetFloat("_UnderlayOffsetY", -.73f);
            }
            // Pooled labels may next be used by a heal or an older episode.
            label.renderer.SetPropertyBlock(fromVictim ? _hitShadow : null);
            float width = fromVictim ? 0f : label.GetPreferredValues(text).x;
            Vector3 position = _onGroundLine || fromVictim ? origin : FindSpace(origin, width, wrapCrowdedHits);
            label.transform.position = position;
            _active.Add(new ActivePopup
            {
                Label = label, Duration = duration, StartPos = position, BaseColor = color, Flight = flight,
                Width = _onGroundLine ? width + .02f : width, HalfHeight = size * .06f, Subdued = subdued, Placed = fromVictim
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
                    if (p.FromVictim || p.Elapsed > p.Duration * .82f) continue;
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

        // Reserve a path just once, after the formation and its bars have moved.
        // A fresh volley cannot shuffle older hits across the screen.
        public void PlaceAboveMeters(IReadOnlyList<Rect> meters)
        {
            if (!_onGroundLine || _camera == null) return;
            // Larger hits first within one frame. Keep earlier groups in their original slots.
            for (int k = _active.Count - 1; k > 0 && !_active[k].Placed; --k)
            {
                for (int j = k; j < _active.Count && !_active[j - 1].Placed &&
                    _active[j].HalfHeight > _active[j - 1].HalfHeight; ++j)
                {
                    ActivePopup small = _active[j - 1];
                    _active[j - 1] = _active[j];
                    _active[j] = small;
                }
            }
            for (int i = 0; i < _active.Count; ++i)
            {
                ActivePopup p = _active[i];
                if (p.Label == null || p.FromVictim) continue;
                if (!p.Placed)
                {
                    if (!ReserveFlight(i, meters, ref p, false))
                    {
                        if (p.Subdued)
                        {
                            p.Width *= .86f;
                            p.HalfHeight *= .86f;
                            p.Label.fontSize *= .86f;
                        }
                        ReserveFlight(i, meters, ref p, true);
                    }
                    p.Placed = true;
                }
                Vector3 point = p.StartPos;
                float travel = RiseFraction(p.Elapsed / p.Duration);
                point.y = Mathf.Lerp(point.y, p.EndY, travel);
                float floor = MeterTop(meters, p, point.x);
                float ceiling = Ceiling(point.x, p.Width) + .23f - p.HalfHeight;
                // A moving bar can lift a previously clear number into another one.
                // Test the entire reserved width before advancing within the column.
                point.y = Mathf.Min(ceiling, Mathf.Max(floor, point.y));
                float up = point.y, down = point.y;
                for (int k = 0; k < i; ++k)
                {
                    var other = _active[k];
                    if (!SharesColumn(other, point.x, p.Width, .94f)) continue;
                    float level = other.Label.transform.position.y;
                    float gap = (other.HalfHeight + p.HalfHeight) * .91f;
                    if (Mathf.Abs(up - level) < gap) up = level + gap;
                    if (Mathf.Abs(down - level) < gap) down = level - gap;
                }
                if (up <= ceiling && (down < floor || up - point.y < point.y - down)) point.y = up;
                else if (down >= floor) point.y = down;
                p.Label.transform.position = point;
                // While a bar is climbing it can lift an entire text path.
                p.EndY = Mathf.Clamp(p.EndY, point.y, ceiling);
                _active[i] = p;
            }
        }

        private float MeterTop(IReadOnlyList<Rect> meters, ActivePopup p, float x, float clearance = 0f)
        {
            // The low edge of the caption band also clears unmetered infantry.
            float floor = _camera.transform.position.y;
            for (int k = 0; k < meters.Count; ++k)
            {
                Rect box = meters[k];
                if (x + p.Width * .5f < box.xMin - clearance || x - p.Width * .5f > box.xMax + clearance) continue;
                floor = Mathf.Max(floor, box.yMax + p.HalfHeight + .035f);
            }
            return floor;
        }

        private static bool SharesColumn(ActivePopup other, float x, float width, float padding) =>
            !other.FromVictim && other.Elapsed < other.Duration * .79f &&
            Mathf.Abs(other.StartPos.x - x) < (other.Width + width) * .5f * padding && other.Label != null;

        private bool ReserveFlight(int index, IReadOnlyList<Rect> meters, ref ActivePopup p, bool tight)
        {
            float best = float.PositiveInfinity;
            Vector3 origin = p.StartPos;
            p.EndY = origin.y;
            // TextMeshPro's SDF has a transparent margin. In an unusually dense volley
            // let that margin overlap before moving a hit away from its target.
            float padding = tight ? .91f : 1.01f;
            float lift = tight ? .08f : index >= 6 ? .14f : .43f;
            // The side feeds also render off-camera hits. Constrain the whole
            // flight only when the victim was inside the main battle view.
            float center = _camera.transform.position.x;
            float halfView = _camera.orthographicSize * _camera.aspect;
            bool constrain = _flightRandom != null && Mathf.Abs(origin.x - center) <= halfView;
            float clearance = tight ? .10f : constrain ? .20f : .54f;
            float topMargin = tight ? 0f : constrain ? .06f : .42f;
            for (int step = 0; step <= 68; ++step)
            {
                float dx = ((step + 1) / 2) * (step % 2 == 0 ? -.14f : .14f);
                if (Mathf.Abs(dx) >= best) break;
                float x = origin.x + dx;
                if (constrain && Mathf.Abs(x - center) + p.Width * .5f + .16f > halfView) continue;
                float floor = MeterTop(meters, p, x, clearance);
                float top = Ceiling(x, p.Width + topMargin) + .23f - p.HalfHeight;
                if (top < floor) continue;
                // Free intervals start above a meter or above the end of an earlier hit.
                for (int row = -1; row < index; ++row)
                {
                    float low = floor, high = top;
                    if (row >= 0)
                    {
                        var below = _active[row];
                        if (!SharesColumn(below, x, p.Width, padding)) continue;
                        low = Mathf.Max(low, below.EndY + (below.HalfHeight + p.HalfHeight) * (tight ? .8f : 1f) + .01f);
                    }
                    if (low > top) continue;
                    float overlap = 0f;
                    for (int j = 0; j < index; ++j)
                    {
                        var other = _active[j];
                        if (j == row || !SharesColumn(other, x, p.Width, padding)) continue;
                        float gap = (other.HalfHeight + p.HalfHeight) * (tight ? .8f : 1f);
                        if (other.EndY + gap < low) continue;
                        float edge = other.Label.transform.position.y - gap - .01f;
                        if (edge < low) overlap += Mathf.Min(low - edge, other.EndY + gap - low);
                        high = Mathf.Min(high, edge);
                        if (low > high && !tight) break;
                    }
                    // A full column may share a little ink, never the bar underneath.
                    if (low > high && (!tight || best < 8f)) continue;
                    high = Mathf.Max(low, high);
                    float y = Mathf.Clamp(origin.y, low, Mathf.Max(low, high - lift * .5f));
                    float end = Mathf.Min(y + lift, high);
                    float cost = Mathf.Abs(dx) + .82f * Mathf.Abs(y - origin.y) + .55f * (lift - (end - y));
                    if (overlap > 0f) cost += 8f + overlap * 12f;
                    if (cost >= best) continue;
                    best = cost;
                    p.StartPos = new Vector3(x, y, origin.z);
                    p.EndY = end;
                }
            }
            return !float.IsInfinity(best);
        }

        private float Ceiling(float x, float width = 0)
        {
            if (_camera == null) return float.PositiveInfinity;
            float limit = _camera.transform.position.y + _camera.orthographicSize - .25f;
            float relativeX = Mathf.Abs(x - _camera.transform.position.x) + width * .5f;
            if (relativeX > .38f * _camera.orthographicSize * _camera.aspect)
                limit -= _camera.orthographicSize * .25f;
            return limit;
        }

        private static float RiseFraction(float t) => 1f - (1f - t) * (1f - t);

        private void Update() => Advance(Time.deltaTime);

        private void Advance(float dt)
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                ActivePopup p = _active[i];
                p.Elapsed += dt;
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

                if (p.FromVictim)
                {
                    p.Label.transform.position = p.StartPos + (Vector3)p.Flight * RiseFraction(t);
                }
                else if (!_onGroundLine)
                {
                    Vector3 point = p.StartPos + Vector3.up * (.56f * RiseFraction(t));
                    point.y = Mathf.Min(point.y, Ceiling(point.x));
                    p.Label.transform.position = point;
                }
                Color c = p.BaseColor;
                if (p.FromVictim)
                    c.a *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .12f, t));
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
