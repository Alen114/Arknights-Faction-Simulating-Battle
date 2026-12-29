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
        private const float ColliderRadius = 0.095f;
        private const float VisualMultiplier = 1.20f;
        private const float ExitFadeDistance = 0.15f;
        private SpriteRenderer _exitSprite;
        private Color _exitColor;
        private int _exitSource = -1;
        private const float RiseSpan = 0.30f;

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
            float spriteMaxDim = 1f;
            if (pegSprite != null)
            {
                Bounds b = pegSprite.bounds;
                spriteMaxDim = Mathf.Max(0.01f, Mathf.Max(b.size.x, b.size.y));
            }

            float baseScale = VisualMultiplier * (pegSprite != null ? (visualSize / spriteMaxDim) : 0.19f);
            float localColRadius = ColliderRadius / baseScale;

            for (int i = 0; i < count; i++)
            {
                float initialPhase = (float)i / count;
                Vector2 localPos = EvaluateLocalPosition(initialPhase);

                GameObject go = new GameObject(prefix + "_" + i);
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(localPos.x, localPos.y, 0f);
                go.layer = layer;

                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                PlinkoLayout.FitRotatingSprite(sr);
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

                // The old loop ends less than one peg spacing from the rim. A single
                // non-physical sprite finishes the visual travel while the body wraps.
                if (i == 0)
                {
                    var exit = new GameObject("PegExit") { layer = layer };
                    exit.transform.SetParent(transform, false);
                    _exitSprite = exit.AddComponent<SpriteRenderer>();
                    _exitSprite.sprite = sr.sprite;
                    _exitSprite.sharedMaterial = sr.sharedMaterial;
                    _exitSprite.sortingOrder = sr.sortingOrder;
                    _exitColor = sr.color;
                    _exitSprite.enabled = false;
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
            _exitSource = -1;
            _exitSprite.enabled = false;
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
            float x = Mathf.Lerp(_xStart, _xEnd, s);
            // Phase zero is the cannon end on both boards. Ease into the flat run with zero slope.
            float rise = Mathf.Clamp01(s / RiseSpan);
            float y = _yBase + _archHeight * rise * (2f - rise);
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
                    _exitSource = i;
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
            if (_exitSource >= 0) UpdateExitSprite(_pegs[_exitSource]);
        }

        private void UpdateExitSprite(ConveyorPeg source)
        {
            float x = _xEnd + (_xEnd - _xStart) * source.Phase;
            float remaining = PlinkoBoardGenerator.BoardWidth * 0.5f - Mathf.Abs(x);
            _exitSprite.enabled = remaining > 0f;
            if (!_exitSprite.enabled)
            {
                _exitSource = -1;
                return;
            }

            var t = _exitSprite.transform;
            t.localPosition = new Vector3(x, _yBase + _archHeight, 0f);
            t.localRotation = Quaternion.Euler(0f, 0f, source.AngleDeg);
            t.localScale = new Vector3(source.MirrorSign, 1f, 1f) * source.BaseVisualScale;
            Color c = _exitColor;
            c.a = Mathf.SmoothStep(0f, 1f, remaining / ExitFadeDistance);
            _exitSprite.color = c;
        }

        private void ApplyPegVisuals(ref ConveyorPeg peg, bool instantTeleport)
        {
            if (peg.Transform == null) return;

            Vector2 localPos = EvaluateLocalPosition(peg.Phase);
            Vector3 worldPos = transform.TransformPoint(new Vector3(localPos.x, localPos.y, 0f));

            // The visual stays fully opaque through the old exit. Preserve the original
            // contact window and collider shrink at both ends of the physics loop.
            float edgeAlpha = Mathf.Clamp01(peg.Phase / EdgeFadeSpan);
            float exitFraction = Mathf.Clamp01((1f - peg.Phase) / EdgeFadeSpan);
            bool solid = Mathf.Min(edgeAlpha, exitFraction) >= 0.65f;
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
            float radius = ColliderRadius * Mathf.Lerp(0.45f, 1f, exitFraction) / peg.BaseVisualScale;
            if (peg.Collider.radius != radius) peg.Collider.radius = radius;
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
