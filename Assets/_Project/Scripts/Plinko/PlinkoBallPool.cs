using System.Collections.Generic;
using UnityEngine;

namespace ArknightsPlinko.Plinko
{
    public sealed class PlinkoBallPool
    {
        private static Sprite _sharedCircleSprite;
        private static Material _sharedTrailMaterial;

        private readonly Stack<PlinkoBallAgent> _inactive = new Stack<PlinkoBallAgent>();
        private readonly HashSet<PlinkoBallAgent> _active = new HashSet<PlinkoBallAgent>();

        private Transform _parent;
        private int _ballLayer;
        private Color _tint;
        private PhysicsMaterial2D _bounceMaterial;
        private Sprite _ballSprite;
        private Material _trailMaterial;

        public int ActiveCount => _active.Count;
        public int TotalCreatedCount { get; private set; }

        public void Initialize(Transform parent, int ballLayer, Color tint, PhysicsMaterial2D bounceMat, int prewarmCount)
        {
            _parent = parent;
            _ballLayer = ballLayer;
            _tint = tint;
            _bounceMaterial = bounceMat;
            _ballSprite = GetSharedCircleSprite();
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

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _ballSprite;
            sr.color = _tint;
            sr.sortingOrder = 10;
            go.transform.localScale = Vector3.one * 0.24f;

            Rigidbody2D rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 1.6f;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.sharedMaterial = _bounceMaterial;

            CircleCollider2D col = go.AddComponent<CircleCollider2D>();
            col.radius = 0.5f;
            col.sharedMaterial = _bounceMaterial;

            TrailRenderer trail = go.AddComponent<TrailRenderer>();
            trail.time = 0.14f;
            trail.startWidth = 0.18f;
            trail.endWidth = 0.02f;
            if (_trailMaterial != null)
            {
                trail.sharedMaterial = _trailMaterial;
            }
            trail.startColor = new Color(_tint.r, _tint.g, _tint.b, 0.7f);
            trail.endColor = new Color(_tint.r, _tint.g, _tint.b, 0f);
            trail.sortingOrder = 9;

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

        private static Sprite GetSharedCircleSprite()
        {
            if (_sharedCircleSprite != null) return _sharedCircleSprite;

            const int size = 32;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - r;
                    float dy = y + 0.5f - r;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01((r - dist) * 1.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            _sharedCircleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            return _sharedCircleSprite;
        }
    }
}
