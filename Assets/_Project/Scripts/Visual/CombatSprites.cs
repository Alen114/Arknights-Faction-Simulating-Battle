using UnityEngine;

namespace ArknightsPlinko.Visual
{
    // Shared, mipmapped fallback art. A supplied Spine map always takes precedence.
    internal static class CombatSprites
    {
        private const uint Ink = 0x211e2b, Gold = 0xf2a229, Light = 0xffebad, Steel = 0x627480;
        private static Sprite _drone, _blade, _fracture;
        internal static Sprite Drone => _drone != null ? _drone : (_drone = Load("SponsorDrone", 1.65f) ?? BuildDrone());
        internal static Sprite Blade => _blade != null ? _blade : (_blade = Load("BloodBlade", 1.02f) ?? BuildBlade());
        internal static Sprite Fracture => _fracture != null ? _fracture : (_fracture = Load("Fracture", 0.6f) ?? BuildFracture());

        private static Sprite Load(string name, float width)
        {
            var texture = Resources.Load<Texture2D>("FactionCombat/" + name);
            if (texture == null) return null;
            var rect = new Rect(0, 0, texture.width, texture.height);
            return Sprite.Create(texture, rect, Vector2.one * 0.5f, texture.width / width);
        }

        private static Sprite BuildDrone()
        {
            var art = new Artwork(160, 88);
            for (int half = 0; half < 2; half++)
            {
                art.Mirror = half == 1;
                art.Fill(Ink, 1,6, 28,2, 58,6, 54,10, 34,10, 34,15, 40,16, 44,23,
                    66,32, 62,47, 30,33, 19,30, 16,17, 25,15, 25,10, 5,10);
                art.Fill(0xdde9ef, 5,6, 28,4, 53,6, 34,7, 26,7);
                art.Fill(Gold, 19,19, 37,18, 41,25, 21,24);
                art.Fill(Steel, 38,25, 61,33, 57,36, 39,29);
                art.Fill(Ink, 58,44, 70,44, 53,67, 40,67, 40,63, 49,62);
                art.Fill(0xf8d570, 22,26, 33,26, 31,29, 23,29);
            }
            art.Mirror = false;
            art.Fill(Ink, 61,20, 99,20, 111,33, 101,52, 92,56, 97,75, 80,86, 63,75, 68,56, 59,52, 49,33);
            art.Fill(Gold, 62,23, 98,23, 106,33, 98,46, 92,49, 68,49, 62,46, 54,33);
            art.Fill(Light, 62,23, 98,23, 102,28, 58,28);
            art.Fill(Ink, 58,33, 102,33, 95,43, 65,43);
            art.Fill(0x81f4ff, 71,35, 89,35, 86,40, 74,40);
            art.Fill(Gold, 70,57, 90,57, 93,73, 80,82, 67,73);
            art.Fill(Light, 70,69, 80,60, 90,69, 89,74, 80,67, 71,74);
            return art.Sprite(1.65f);
        }

        private static Sprite BuildBlade()
        {
            var art = new Artwork(112, 96);
            art.Fill(0x410e24, 1,92, 52,26, 73,18, 62,4, 83,14, 106,1, 92,22, 105,41, 86,33, 74,53);
            art.Fill(0xba0c3b, 5,89, 54,28, 78,19, 68,9, 82,17, 99,7, 88,22, 98,36, 84,29, 72,50);
            art.Fill(0xff3450, 5,89, 54,28, 78,19, 64,37);
            art.Fill(0xffdcdc, 5,89, 60,31, 77,23, 65,36);
            art.Fill(0x750a2d, 5,89, 65,36, 72,50);
            art.Fill(0xff7180, 5,89, 72,47, 72,50);
            art.Fill(0xffd3b7, 76,22, 83,17, 88,22, 82,28);
            return art.Sprite(1.02f);
        }

        private static Sprite BuildFracture()
        {
            var art = new Artwork(80, 88);
            art.Fill(Ink, 2,13, 40,1, 78,13, 75,51, 66,67, 40,86, 14,67, 5,51);
            art.Fill(Gold, 8,17, 40,7, 72,17, 69,49, 61,63, 40,79, 19,63, 11,49);
            art.Fill(Light, 8,17, 40,7, 72,17, 70,25, 40,15, 14,23, 11,49);
            art.Fill(0xd56323, 40,15, 70,25, 69,49, 61,63, 40,79);
            art.Fill(Ink, 43,3, 57,8, 40,34, 57,34, 27,81, 37,46, 20,46);
            return art.Sprite(0.6f);
        }

        // Scan-convert convex and concave polygons once in top-left pixel coordinates.
        private sealed class Artwork
        {
            private readonly int _width, _height;
            private readonly Color32[] _pixels;
            public bool Mirror;

            public Artwork(int width, int height)
            {
                _width = width;
                _height = height;
                _pixels = new Color32[width * height];
            }

            public void Fill(uint rgb, params int[] points)
            {
                var color = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
                var edges = new int[points.Length / 2];
                for (int y = 0; y < _height; y++)
                {
                    int count = 0;
                    for (int i = 0, j = points.Length - 2; i < points.Length; j = i, i += 2)
                    {
                        int ay = points[i + 1], by = points[j + 1];
                        if ((ay > y) == (by > y)) continue;
                        edges[count++] = points[i] + (points[j] - points[i]) * (y - ay) / (by - ay);
                    }
                    if (count == 0) continue;
                    System.Array.Sort(edges, 0, count);
                    for (int i = 0; i < count; i += 2)
                        for (int x = edges[i]; x < edges[i + 1]; x++)
                            _pixels[(_height - 1 - y) * _width + (Mirror ? _width - 1 - x : x)] = color;
                }
            }

            public Sprite Sprite(float width)
            {
                var texture = new Texture2D(_width, _height, TextureFormat.RGBA32, true)
                {
                    filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp
                };
                texture.SetPixels32(_pixels);
                texture.Apply();
                return UnityEngine.Sprite.Create(texture, new Rect(0, 0, _width, _height), Vector2.one * 0.5f, _width / width);
            }
        }
    }
}
