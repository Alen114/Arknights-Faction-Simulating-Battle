using System;
using UnityEngine;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Plinko
{
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
    public sealed class PlinkoBallAgent : MonoBehaviour
    {
        private Rigidbody2D _rb;
        private TrailRenderer _trail;
        private SpriteRenderer _renderer;
        private PlinkoBoardConfigSO _config;
        private DeterministicRng _rng;
        private Action<PlinkoBallAgent, bool> _onExpired;

        private float _aliveTimer;
        private float _stuckTimer;
        private float _triggerIgnoreTimer;
        private float _bouncePopTimer;
        private Vector3 _baseLocalScale = Vector3.one;
        private bool _hasCachedScale;
        private Vector3 _originPosition;
        private bool _active;

        public bool IsUpperBoard { get; private set; }
        public bool IsActive => _active;
        public bool IsSplitClone { get; private set; }
        public bool IsTemporaryBonus { get; private set; }
        public bool CanTriggerSlot => _active && _triggerIgnoreTimer <= 0f;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _trail = GetComponent<TrailRenderer>();
            _renderer = GetComponent<SpriteRenderer>();
        }

        public void Configure(
            bool isUpperBoard,
            Vector3 boardOrigin,
            PlinkoBoardConfigSO config,
            DeterministicRng rng,
            Action<PlinkoBallAgent, bool> onExpired,
            bool isSplitClone = false,
            bool isTemporaryBonus = false,
            float triggerIgnoreDuration = 0f)
        {
            IsUpperBoard = isUpperBoard;
            IsSplitClone = isSplitClone;
            IsTemporaryBonus = isTemporaryBonus;
            _originPosition = boardOrigin;
            _config = config;
            _rng = rng;
            _onExpired = onExpired;
            _aliveTimer = 0f;
            _stuckTimer = 0f;
            _triggerIgnoreTimer = Mathf.Max(0f, triggerIgnoreDuration);
            _active = true;
        }

        public void ApplyVisualTint(Color baseColor, bool goldenSplitHighlight)
        {
            if (_renderer == null) _renderer = GetComponent<SpriteRenderer>();
            if (_trail == null) _trail = GetComponent<TrailRenderer>();

            Color core = goldenSplitHighlight
                ? new Color(1.00f, 0.88f, 0.32f, 1f)
                : Color.Lerp(baseColor, Color.white, 0.12f);
            Color trailCol = goldenSplitHighlight
                ? new Color(1.00f, 0.78f, 0.22f, 0.72f)
                : new Color(baseColor.r, baseColor.g, baseColor.b, 0.58f);

            if (_renderer != null) _renderer.color = core;
            if (_trail != null)
            {
                _trail.startColor = trailCol;
                _trail.endColor = new Color(trailCol.r, trailCol.g, trailCol.b, 0f);
            }
        }

        public void Launch(Vector2 worldPos, Vector2 velocity)
        {
            if (!_hasCachedScale)
            {
                _baseLocalScale = transform.localScale;
                _hasCachedScale = true;
            }
            _bouncePopTimer = 0.08f;
            transform.localScale = _baseLocalScale * 1.15f;
            transform.position = new Vector3(worldPos.x, worldPos.y, 0f);
            if (_trail != null) _trail.Clear();
            _rb.velocity = velocity;
            _rb.angularVelocity = 0f;
        }

        public void Deactivate()
        {
            _active = false;
            IsSplitClone = false;
            IsTemporaryBonus = false;
            _triggerIgnoreTimer = 0f;
            _bouncePopTimer = 0f;
            if (_hasCachedScale) transform.localScale = _baseLocalScale;
            if (_rb != null)
            {
                _rb.velocity = Vector2.zero;
                _rb.angularVelocity = 0f;
            }
            if (_trail != null) _trail.Clear();
            gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!_active || !_hasCachedScale || _bouncePopTimer <= 0f) return;
            _bouncePopTimer = Mathf.Max(0f, _bouncePopTimer - Time.deltaTime);
            float p = Mathf.Sin((_bouncePopTimer / 0.09f) * Mathf.PI);
            transform.localScale = _baseLocalScale * (1f + 0.16f * p);
            if (_bouncePopTimer <= 0f) transform.localScale = _baseLocalScale;
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (!_active || !_hasCachedScale) return;
            _bouncePopTimer = 0.09f;
        }

        private void FixedUpdate()
        {
            if (!_active || _config == null) return;

            float dt = Time.fixedDeltaTime;
            _aliveTimer += dt;
            if (_triggerIgnoreTimer > 0f)
            {
                _triggerIgnoreTimer = Mathf.Max(0f, _triggerIgnoreTimer - dt);
            }

            Vector3 delta = transform.position - _originPosition;
            if (_aliveTimer >= _config.ballMaxLifetimeSeconds || Mathf.Abs(delta.x) > 8f || Mathf.Abs(delta.y) > 8f)
            {
                _active = false;
                _onExpired?.Invoke(this, IsUpperBoard);
                return;
            }

            if (_rb.velocity.magnitude < _config.stuckVelocityThreshold)
            {
                _stuckTimer += dt;
                if (_stuckTimer >= _config.stuckDurationSeconds)
                {
                    _stuckTimer = 0f;
                    float dirX = _rng != null && _rng.NextRange(0, 2) == 0 ? -1f : 1f;
                    _rb.AddForce(new Vector2(dirX * _config.stuckNudgeImpulse, _config.stuckNudgeImpulse * 0.5f), ForceMode2D.Impulse);
                }
            }
            else
            {
                _stuckTimer = 0f;
            }
        }
    }
}
