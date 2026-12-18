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
        private PlinkoBoardConfigSO _config;
        private DeterministicRng _rng;
        private Action<PlinkoBallAgent, bool> _onExpired;

        private float _aliveTimer;
        private float _stuckTimer;
        private Vector3 _originPosition;
        private bool _active;

        public bool IsUpperBoard { get; private set; }
        public bool IsActive => _active;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _trail = GetComponent<TrailRenderer>();
        }

        public void Configure(bool isUpperBoard, Vector3 boardOrigin, PlinkoBoardConfigSO config, DeterministicRng rng, Action<PlinkoBallAgent, bool> onExpired)
        {
            IsUpperBoard = isUpperBoard;
            _originPosition = boardOrigin;
            _config = config;
            _rng = rng;
            _onExpired = onExpired;
            _aliveTimer = 0f;
            _stuckTimer = 0f;
            _active = true;
        }

        public void Launch(Vector2 worldPos, Vector2 velocity)
        {
            transform.position = new Vector3(worldPos.x, worldPos.y, 0f);
            if (_trail != null) _trail.Clear();
            _rb.velocity = velocity;
            _rb.angularVelocity = 0f;
        }

        public void Deactivate()
        {
            _active = false;
            if (_rb != null)
            {
                _rb.velocity = Vector2.zero;
                _rb.angularVelocity = 0f;
            }
            if (_trail != null) _trail.Clear();
            gameObject.SetActive(false);
        }

        private void FixedUpdate()
        {
            if (!_active || _config == null) return;

            float dt = Time.fixedDeltaTime;
            _aliveTimer += dt;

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
