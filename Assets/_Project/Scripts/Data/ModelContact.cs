using UnityEngine;

namespace ArknightsPlinko.Data
{
    // Generated in the editor from the visible Spine triangles. One bit per cell,
    // with the origin at the unit's feet. All selection and contact remain deterministic.
    public sealed class ModelContact
    {
        public const float Cell = .16f;
        public const int Width = 80, Height = 64, Origin = 30, BytesPerFrame = Width * Height / 8;
        public const int Fps = 30;
        // Header contains Move, Idle and Attack frame counts in that order.
        public const int Header = 3;
        private readonly byte[] pixels;

        public ModelContact(TextAsset source)
        {
            pixels = source.bytes;
            if (pixels.Length < Header || pixels[0] == 0 || pixels[1] == 0 ||
                pixels.Length != Header + (pixels[0] + pixels[1] + pixels[2]) * BytesPerFrame)
                throw new System.ArgumentException("Invalid contact data: " + source.name);
        }

        public int Frame(bool moving, float seconds)
        {
            int n = Mathf.Max(0, Mathf.FloorToInt(seconds * Fps));
            if (moving) n %= pixels[0];
            else if (n < pixels[2]) n += pixels[0] + pixels[1];
            else n = pixels[0] + (n - pixels[2]) % pixels[1];
            return Header + n * BytesPerFrame;
        }

        // Intersect the splash disk with occupied cells, not just the unit's feet.
        public bool IntersectsDisk(int frame, float x, float y, float radius)
        {
            float cx = x / Cell + Origin, cy = y / Cell, r = radius / Cell;
            int left = Mathf.Max(0, Mathf.FloorToInt(cx - r) - 1);
            int right = Mathf.Min(Width - 1, Mathf.FloorToInt(cx + r));
            if (left > right) return false;
            int low = Mathf.Max(0, Mathf.FloorToInt(cy - r) - 1);
            int high = Mathf.Min(Height - 1, Mathf.FloorToInt(cy + r));
            for (int iy = low; iy <= high; iy++)
            {
                float dy = cy - Mathf.Clamp(cy, iy, iy + 1);
                for (int ix = left; ix <= right; ix++)
                {
                    int bit = iy * Width + ix;
                    if ((pixels[frame + (bit >> 3)] & (1 << (bit & 7))) == 0) continue;
                    float dx = cx - Mathf.Clamp(cx, ix, ix + 1);
                    if (dx * dx + dy * dy <= r * r) return true;
                }
            }
            return false;
        }

        // Traverse every crossed cell, including the short interval just inside
        // a corner. Sampling only the ends would skip thin moving relics.
        public float Intersect(int frame, float x0, float y0, float x1, float y1)
        {
            if (Mathf.Min(x0, x1) >= (Width - Origin) * Cell || Mathf.Max(x0, x1) < -Origin * Cell ||
                Mathf.Min(y0, y1) >= Height * Cell || Mathf.Max(y0, y1) < 0f) return float.PositiveInfinity;
            float x = x0 / Cell + Origin, y = y0 / Cell;
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            int sx = x1 >= x0 ? 1 : -1, sy = y1 >= y0 ? 1 : -1;
            float dx = x1 == x0 ? float.PositiveInfinity : Cell / Mathf.Abs(x1 - x0);
            float dy = y1 == y0 ? float.PositiveInfinity : Cell / Mathf.Abs(y1 - y0);
            float tx = (sx > 0 ? ix + 1 - x : x - ix) * dx;
            float ty = (sy > 0 ? iy + 1 - y : y - iy) * dy;
            float t = 0f;
            while (t <= 1f)
            {
                if ((uint)ix < Width && (uint)iy < Height)
                {
                    int bit = iy * Width + ix;
                    if ((pixels[frame + (bit >> 3)] & (1 << (bit & 7))) != 0) return t;
                }
                t = Mathf.Min(tx, ty);
                if (tx <= t) { ix += sx; tx += dx; }
                if (ty <= t) { iy += sy; ty += dy; }
            }
            return float.PositiveInfinity;
        }
    }
}
