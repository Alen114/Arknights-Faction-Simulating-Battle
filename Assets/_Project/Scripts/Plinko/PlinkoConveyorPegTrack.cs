using System;
using UnityEngine;

namespace ArknightsPlinko.Plinko
{
    public sealed class PlinkoPegHitResponder : MonoBehaviour
    {
        private SpriteRenderer _renderer;
        private Color _baseColor = Color.white;
        private Color _flashColor = new Color(0.70f, 0.96f, 1.00f, 1f);
        private float _hitTimer;
        private Action<Vector3> _onHit;

        public float HitScaleMultiplier => _hitTimer > 0f ? (1f + Mathf.Sin((_hitTimer / 0.15f) * Mathf.PI) * 0.26f) : 1f;

        public void Initialize(SpriteRenderer sr, Action<Vector3> onHit)
        {
            _renderer = sr;
            _onHit = onHit;
            if (_renderer != null)
            {
                _baseColor = _renderer.color;
            }
            _hitTimer = 0f;
        }

        public void ApplyAlpha(float alpha)
        {
            if (_renderer == null) return;
            float flashFrac = _hitTimer > 0f ? Mathf.Clamp01(_hitTimer / 0.15f) : 0f;
            Color c = Color.Lerp(_baseColor, _flashColor, flashFrac * 0.85f);
            c.a = alpha;
            _renderer.color = c;
        }

        private void Update()
        {
            if (_hitTimer > 0f)
            {
                _hitTimer = Mathf.Max(0f, _hitTimer - Time.deltaTime);
            }
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (collision == null || collision.collider == null) return;
            if (collision.collider.GetComponent<PlinkoBallAgent>() == null) return;
            _hitTimer = 0.15f;
            _onHit?.Invoke(transform.position);
        }
    }

    public sealed class PlinkoConveyorPegTrack : MonoBehaviour
    {
        private struct ConveyorPeg
        {
            public Transform Transform;
            public Rigidbody2D Body;
            public CircleCollider2D Collider;
            public PlinkoPegHitResponder Responder;
            public float BaseVisualScale;
            public float Phase;
            public float AngleDeg;
            public float MirrorSign;
        }

        private const float EdgeFadeSpan = 0.065f;

        private ConveyorPeg[] _pegs;
        private float _xStart;
        private float _xEnd;
        private float _yBase;
        private float _archHeight;
        private float _loopSpeed;
        private float _spinDegPerSec;
        private bool _isRunning;

        public int PegCount => _pegs != null ? _pegs.Length : 0;

        public void ConfigureAndBuild(
            string prefix,
            int pegCount,
            float xStart,
            float xEnd,
            float yBase,
            float archHeight,
            float loopSpeed,
            float spinDegPerSec,
            float mirrorX,
            int layer,
            Sprite pegSprite,
            Sprite fallbackSquare,
            PhysicsMaterial2D mat,
            Action<Vector3> onPegHit)
        {
            _xStart = xStart;
            _xEnd = xEnd;
            _yBase = yBase;
            _archHeight = archHeight;
            _loopSpeed = loopSpeed;
            _spinDegPerSec = spinDegPerSec;
            _isRunning = false;

            int count = Mathf.Clamp(pegCount, 4, 14);
            _pegs = new ConveyorPeg[count];

            BuildGuideRail(layer);

            float visualSize = 0.27f;
            float worldColliderRadius = 0.095f;
            float spriteMaxDim = 1f;
            if (pegSprite != null)
            {
                Bounds b = pegSprite.bounds;
                spriteMaxDim = Mathf.Max(0.01f, Mathf.Max(b.size.x, b.size.y));
            }

            float baseScale = pegSprite != null ? (visualSize / spriteMaxDim) : 0.19f;
            float localColRadius = worldColliderRadius / Mathf.Max(0.01f, baseScale);

            for (int i = 0; i < count; i++)
            {
                float initialPhase = (float)i / count;
                Vector2 localPos = EvaluateLocalPosition(initialPhase);

                GameObject go = new GameObject(prefix + "_" + i);
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(localPos.x, localPos.y, 0f);
                go.layer = layer;

                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sortingOrder = 8;
                if (pegSprite != null)
                {
                    sr.sprite = pegSprite;
                    sr.color = Color.white;
                }
                else
                {
                    sr.sprite = fallbackSquare;
                    sr.color = new Color(0.16f, 0.22f, 0.29f, 1f);
                }

                Rigidbody2D rb = go.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Kinematic;
                rb.gravityScale = 0f;
                rb.interpolation = RigidbodyInterpolation2D.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

                CircleCollider2D col = go.AddComponent<CircleCollider2D>();
                col.radius = localColRadius;
                col.sharedMaterial = mat;

                PlinkoPegHitResponder responder = go.AddComponent<PlinkoPegHitResponder>();
                responder.Initialize(sr, onPegHit);

                float startAngle = (i * 36f) * (mirrorX >= 0f ? 1f : -1f);
                go.transform.localRotation = Quaternion.Euler(0f, 0f, startAngle);

                _pegs[i] = new ConveyorPeg
                {
                    Transform = go.transform,
                    Body = rb,
                    Collider = col,
                    Responder = responder,
                    BaseVisualScale = baseScale,
                    Phase = initialPhase,
                    AngleDeg = startAngle,
                    MirrorSign = mirrorX >= 0f ? 1f : -1f
                };

                ApplyPegVisuals(ref _pegs[i], true);
            }
        }

        public void SetRunning(bool running)
        {
            _isRunning = running;
        }

        public void ResetTrack()
        {
            if (_pegs == null) return;
            for (int i = 0; i < _pegs.Length; i++)
            {
                _pegs[i].Phase = (float)i / _pegs.Length;
                _pegs[i].AngleDeg = (i * 36f) * _pegs[i].MirrorSign;
                ApplyPegVisuals(ref _pegs[i], true);
            }
        }

        public Vector2 EvaluateLocalPosition(float phase)
        {
            float s = Mathf.Clamp01(phase);
            float t = s * 2f - 1f;
            float x = Mathf.Lerp(_xStart, _xEnd, s);
            float y = _yBase + _archHeight * (1f - t * t);
            return new Vector2(x, y);
        }

        private void FixedUpdate()
        {
            if (!_isRunning || _pegs == null) return;

            float dt = Time.fixedDeltaTime;
            for (int i = 0; i < _pegs.Length; i++)
            {
                float nextPhase = _pegs[i].Phase + _loopSpeed * dt;
                bool wrapped = false;
                if (nextPhase >= 1f)
                {
                    nextPhase -= 1f;
                    wrapped = true;
                }
                else if (nextPhase < 0f)
                {
                    nextPhase += 1f;
                    wrapped = true;
                }

                _pegs[i].Phase = nextPhase;
                _pegs[i].AngleDeg += _spinDegPerSec * dt;
                ApplyPegVisuals(ref _pegs[i], wrapped);
            }
        }

        private void ApplyPegVisuals(ref ConveyorPeg peg, bool instantTeleport)
        {
            if (peg.Transform == null) return;

            Vector2 localPos = EvaluateLocalPosition(peg.Phase);
            Vector3 worldPos = transform.TransformPoint(new Vector3(localPos.x, localPos.y, 0f));

            float edgeAlpha = 1f;
            if (peg.Phase < EdgeFadeSpan)
            {
                edgeAlpha = Mathf.Clamp01(peg.Phase / EdgeFadeSpan);
            }
            else if (peg.Phase > 1f - EdgeFadeSpan)
            {
                edgeAlpha = Mathf.Clamp01((1f - peg.Phase) / EdgeFadeSpan);
            }

            // Disable collider during entry/exit fade so wrapping pegs never pop into balls
            bool solid = edgeAlpha >= 0.65f;
            if (peg.Collider != null && peg.Collider.enabled != solid)
            {
                peg.Collider.enabled = solid;
            }

            if (instantTeleport || !Application.isPlaying)
            {
                peg.Transform.position = worldPos;
                peg.Transform.localRotation = Quaternion.Euler(0f, 0f, peg.AngleDeg);
                if (peg.Body != null)
                {
                    peg.Body.position = new Vector2(worldPos.x, worldPos.y);
                    peg.Body.rotation = peg.AngleDeg;
                }
            }
            else if (peg.Body != null)
            {
                peg.Body.MovePosition(new Vector2(worldPos.x, worldPos.y));
                peg.Body.MoveRotation(peg.AngleDeg);
            }

            float hitMult = peg.Responder != null ? peg.Responder.HitScaleMultiplier : 1f;
            float edgeScale = Mathf.Lerp(0.45f, 1f, edgeAlpha);
            float finalScale = peg.BaseVisualScale * edgeScale * hitMult;
            peg.Transform.localScale = new Vector3(finalScale * peg.MirrorSign, finalScale, 1f);
            peg.Responder?.ApplyAlpha(edgeAlpha);
        }

        private void BuildGuideRail(int layer)
        {
            GameObject railObj = new GameObject("ConveyorArcRail");
            railObj.transform.SetParent(transform, false);
            railObj.layer = layer;

            LineRenderer lr = railObj.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.sortingOrder = 3;
            lr.startWidth = 0.028f;
            lr.endWidth = 0.028f;
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                lr.sharedMaterial = new Material(shader);
            }

            const int samples = 36;
            lr.positionCount = samples;
            for (int i = 0; i < samples; i++)
            {
                float s = (float)i / (samples - 1);
                Vector2 p = EvaluateLocalPosition(s);
                lr.SetPosition(i, new Vector3(p.x, p.y, 0f));
            }

            Gradient g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.42f, 0.50f, 0.58f), 0f),
                    new GradientColorKey(new Color(0.42f, 0.50f, 0.58f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.32f, 0.12f),
                    new GradientAlphaKey(0.32f, 0.88f),
                    new GradientAlphaKey(0f, 1f)
                });
            lr.colorGradient = g;
        }
    }
}
