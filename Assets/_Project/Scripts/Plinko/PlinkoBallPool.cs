using System.Collections.Generic;
using UnityEngine;

namespace ArknightsPlinko.Plinko
{
    public sealed class PlinkoBallPool
    {
        private static Sprite _fallbackGlowOrbSprite;
        private static Material _sharedTrailMaterial;

        private readonly Stack<PlinkoBallAgent> _inactive = new Stack<PlinkoBallAgent>();
        private readonly HashSet<PlinkoBallAgent> _active = new HashSet<PlinkoBallAgent>();

        private Transform _parent;
        private int _ballLayer;
        private Color _tint;
        private PhysicsMaterial2D _bounceMaterial;
        private float _gravityScale = 1.05f;
        private Sprite _ballSprite;
        private Material _trailMaterial;

        public int ActiveCount => _active.Count;
        public int TotalCreatedCount { get; private set; }
        public Color BaseTint => _tint;

        public int ActivePermanentCount
        {
            get
            {
                int count = 0;
                foreach (PlinkoBallAgent agent in _active)
                {
                    if (agent != null && agent.IsActive && !agent.IsTemporaryBonus) count++;
                }
                return count;
            }
        }

        public int ActiveUpperCount
        {
            get
            {
                int count = 0;
                foreach (PlinkoBallAgent agent in _active)
                {
                    if (agent != null && agent.IsActive && agent.IsUpperBoard) count++;
                }
                return count;
            }
        }

        public void Initialize(
            Transform parent,
            int ballLayer,
            Color tint,
            PhysicsMaterial2D bounceMat,
            int prewarmCount,
            float gravityScale = 1.05f,
            Sprite customOrbSprite = null)
        {
            _parent = parent;
            _ballLayer = ballLayer;
            _tint = tint;
            _bounceMaterial = bounceMat;
            _gravityScale = Mathf.Clamp(gravityScale, 0.5f, 3.0f);
            _ballSprite = customOrbSprite != null ? customOrbSprite : GetFallbackGlowOrbSprite();
            _trailMaterial = GetSharedTrailMaterial();

            for (int i = 0; i < prewarmCount; i++)
            {
                PlinkoBallAgent agent = CreateBallObject();
                agent.Deactivate();
                _inactive.Push(agent);
            }
        }

        public PlinkoBallAgent Rent()
        {
            PlinkoBallAgent agent = _inactive.Count > 0 ? _inactive.Pop() : CreateBallObject();
            agent.gameObject.SetActive(true);
            _active.Add(agent);
            return agent;
        }

        public bool Return(PlinkoBallAgent agent)
        {
            if (agent == null || !_active.Remove(agent)) return false;
            agent.Deactivate();
            _inactive.Push(agent);
            return true;
        }

        public void ReturnAll()
        {
            List<PlinkoBallAgent> snapshot = new List<PlinkoBallAgent>(_active);
            for (int i = 0; i < snapshot.Count; i++)
            {
                Return(snapshot[i]);
            }
        }

        private PlinkoBallAgent CreateBallObject()
        {
            TotalCreatedCount++;
            GameObject go = new GameObject("PlinkoBall_" + TotalCreatedCount);
            go.transform.SetParent(_parent, false);
            go.layer = _ballLayer;

            // Smooth luminous Gaussian pearl (solid vibrant color with soft outer halo, no clunky white ring!)
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            PlinkoLayout.FitRotatingSprite(sr);
            sr.sprite = _ballSprite;
            sr.color = Color.Lerp(_tint, Color.white, 0.12f);
            sr.sortingOrder = 14;

            // Normalize scale to ~0.34 world visual diameter (inner solid pearl ~0.24u, matching collider radius 0.125u)
            Bounds sb = _ballSprite != null ? _ballSprite.bounds : new Bounds(Vector3.zero, Vector3.one);
            float maxDim = Mathf.Max(0.01f, Mathf.Max(sb.size.x, sb.size.y));
            float visualScale = 0.36f / maxDim;
            go.transform.localScale = Vector3.one * visualScale;

            Rigidbody2D rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = _gravityScale;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.sharedMaterial = _bounceMaterial;

            CircleCollider2D col = go.AddComponent<CircleCollider2D>();
            col.radius = (0.125f / visualScale);
            col.sharedMaterial = _bounceMaterial;

            // Silky luminous comet trail
            TrailRenderer trail = go.AddComponent<TrailRenderer>();
            trail.time = 0.23f;
            trail.startWidth = 0.19f;
            trail.endWidth = 0.01f;
            if (_trailMaterial != null)
            {
                trail.sharedMaterial = _trailMaterial;
            }
            trail.startColor = new Color(_tint.r, _tint.g, _tint.b, 0.64f);
            trail.endColor = new Color(_tint.r, _tint.g, _tint.b, 0f);
            trail.sortingOrder = 12;

            return go.AddComponent<PlinkoBallAgent>();
        }

        private static Material GetSharedTrailMaterial()
        {
            if (_sharedTrailMaterial != null) return _sharedTrailMaterial;
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                _sharedTrailMaterial = new Material(shader);
            }
            return _sharedTrailMaterial;
        }

        private static Sprite GetFallbackGlowOrbSprite()
        {
            if (_fallbackGlowOrbSprite != null) return _fallbackGlowOrbSprite;

            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha;
                    if (d <= 0.48f) alpha = 1f;
                    else if (d <= 0.65f) alpha = Mathf.Lerp(1f, 0.65f, (d - 0.48f) / 0.17f);
                    else if (d <= 1f) alpha = 0.65f * Mathf.Exp(-3.5f * ((d - 0.65f) / 0.35f) * ((d - 0.65f) / 0.35f));
                    else alpha = 0f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            _fallbackGlowOrbSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            return _fallbackGlowOrbSprite;
        }
    }
}
