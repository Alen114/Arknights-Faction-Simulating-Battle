using UnityEngine;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Plinko
{
    public sealed class FactionPlinkoRig : MonoBehaviour
    {
        private FactionSide _side;
        private FactionDefinitionSO _faction;
        private PlinkoBoardConfigSO _config;
        private MatchEventBus _bus;
        private DeterministicRng _rng;
        private PlinkoBallPool _pool;
        private PlinkoBoardBuildResult _board;
        private Transform _geometryRoot;
        private PhysicsMaterial2D _bounceMaterial;

        private readonly int[] _unitSlotCharges = new int[4];
        private bool _isRunning;
        private float _elapsedSeconds;
        private float _supplyTimer;
        private float _upperLaunchTimer;
        private float _lowerLaunchTimer;
        private float _mirrorX;

        public int UpperQueuedCount { get; private set; }
        public int LowerQueuedCount { get; private set; }
        public int ActiveBallCount => _pool != null ? _pool.ActiveCount : 0;
        public int TotalPooledBalls => _pool != null ? _pool.TotalCreatedCount : 0;

        public void Initialize(FactionSide side, FactionDefinitionSO faction, PlinkoBoardConfigSO config, MatchEventBus bus, DeterministicRng rng)
        {
            _side = side;
            _faction = faction;
            _config = config;
            _bus = bus;
            _rng = rng;
            _mirrorX = side == FactionSide.Left ? 1f : -1f;

            if (_geometryRoot != null)
            {
                _pool?.ReturnAll();
                _geometryRoot.gameObject.SetActive(false);
                Destroy(_geometryRoot.gameObject);
            }
            if (_bounceMaterial != null)
            {
                Destroy(_bounceMaterial);
                _bounceMaterial = null;
            }

            _geometryRoot = new GameObject("BoardGeometry").transform;
            _geometryRoot.SetParent(transform, false);

            int boardLayer = side == FactionSide.Left ? 8 : 10;
            int ballLayer = side == FactionSide.Left ? 9 : 11;

            _bounceMaterial = new PhysicsMaterial2D("PlinkoBounce_" + side)
            {
                bounciness = config.ballBounciness,
                friction = 0.05f
            };

            _board = PlinkoBoardGenerator.Build(_geometryRoot, _mirrorX, boardLayer, config, faction, _bounceMaterial, HandleSlotHit);
            _pool = new PlinkoBallPool();
            _pool.Initialize(_geometryRoot, ballLayer, faction.themeColor, _bounceMaterial, Mathf.Min(24, config.maxActiveBallsPerSide));

            ResetBoard();
        }

        private void OnDestroy()
        {
            _pool?.ReturnAll();
            if (_bounceMaterial != null)
            {
                Destroy(_bounceMaterial);
                _bounceMaterial = null;
            }
        }

        public void SetRunning(bool running)
        {
            _isRunning = running;
        }

        public void ResetBoard()
        {
            _pool?.ReturnAll();
            _elapsedSeconds = 0f;
            _supplyTimer = 0f;
            _upperLaunchTimer = 0f;
            _lowerLaunchTimer = 0f;
            UpperQueuedCount = _config != null ? _config.upperInitialSupply : 0;
            LowerQueuedCount = 0;

            for (int i = 0; i < 4; i++)
            {
                _unitSlotCharges[i] = 0;
                if (_board != null && _board.UnitGates[i] != null)
                {
                    float unlock = _faction.roster[i].unlockAtSeconds;
                    _board.UnitGates[i].ResetUnlock(unlock);
                    PublishSlotCharge(i);
                }
            }
        }

        public PlinkoSlotGate GetUnitGate(int slotIndex)
        {
            return _board != null && slotIndex >= 0 && slotIndex < 4 ? _board.UnitGates[slotIndex] : null;
        }

        public void ForceSpawnUpperBall(Vector2 localPos, Vector2 velocity)
        {
            SpawnBallInternal(true, transform.TransformPoint(localPos), velocity);
        }

        public void ForceSpawnLowerBall(Vector2 localPos, Vector2 velocity)
        {
            SpawnBallInternal(false, transform.TransformPoint(localPos), velocity);
        }

        private void FixedUpdate()
        {
            if (!_isRunning || _config == null || _board == null) return;

            float dt = Time.fixedDeltaTime;
            _elapsedSeconds += dt;

            for (int i = 0; i < 4; i++)
            {
                bool wasLocked = _board.UnitGates[i].IsLocked;
                _board.UnitGates[i].UpdateUnlock(_elapsedSeconds);
                if (wasLocked) PublishSlotCharge(i);
            }

            _supplyTimer += dt;
            if (_supplyTimer >= _config.upperSupplyInterval)
            {
                _supplyTimer -= _config.upperSupplyInterval;
                UpperQueuedCount = Mathf.Min(_config.maxQueuedBallsPerSide, UpperQueuedCount + 1);
            }

            _upperLaunchTimer += dt;
            if (UpperQueuedCount > 0 && _upperLaunchTimer >= 0.35f && ActiveBallCount < _config.maxActiveBallsPerSide)
            {
                _upperLaunchTimer = 0f;
                UpperQueuedCount--;
                LaunchFromCannon(true);
            }

            _lowerLaunchTimer += dt;
            if (LowerQueuedCount > 0 && _lowerLaunchTimer >= _config.lowerLaunchInterval && ActiveBallCount < _config.maxActiveBallsPerSide)
            {
                _lowerLaunchTimer = 0f;
                LowerQueuedCount--;
                LaunchFromCannon(false);
            }
        }

        private void LaunchFromCannon(bool isUpper)
        {
            Vector2 localOrigin = isUpper ? _board.UpperLauncherLocalPos : _board.LowerLauncherLocalPos;
            float baseDirX = isUpper ? _mirrorX : -_mirrorX;
            float swing = Mathf.Sin(_elapsedSeconds * _config.launcherSwingSpeed + (isUpper ? 0f : 1.7f)) * _config.launcherSwingAngle;
            float jitter = _rng.NextFloat(-6f, 6f);
            float rad = (swing + jitter) * Mathf.Deg2Rad;

            Vector2 dir = new Vector2(baseDirX * Mathf.Cos(rad), Mathf.Sin(rad) + 0.12f).normalized;
            float speed = isUpper ? _config.upperLaunchSpeed : _config.lowerLaunchSpeed;
            SpawnBallInternal(isUpper, transform.TransformPoint(localOrigin), dir * speed);
        }

        private void SpawnBallInternal(bool isUpper, Vector2 worldPos, Vector2 velocity)
        {
            PlinkoBallAgent ball = _pool.Rent();
            ball.Configure(isUpper, transform.position, _config, _rng, HandleBallExpired);
            ball.Launch(worldPos, velocity);
        }

        private void HandleBallExpired(PlinkoBallAgent ball, bool wasUpper)
        {
            if (!_pool.Return(ball)) return;
            if (!_isRunning) return;
            if (wasUpper) UpperQueuedCount = Mathf.Min(_config.maxQueuedBallsPerSide, UpperQueuedCount + 1);
            else LowerQueuedCount = Mathf.Min(_config.maxQueuedBallsPerSide, LowerQueuedCount + 1);
        }

        private void HandleSlotHit(PlinkoSlotTrigger slot, PlinkoBallAgent ball)
        {
            if (!_pool.Return(ball)) return;
            if (!_isRunning) return;

            if (slot.IsUpperSlot)
            {
                switch (slot.UpperSlotType)
                {
                    case PlinkoSlotType.Skill:
                        _bus.Publish(new SkillBallScoredEvent(_side));
                        break;
                    case PlinkoSlotType.Split:
                        UpperQueuedCount = Mathf.Min(_config.maxQueuedBallsPerSide, UpperQueuedCount + _config.splitMultiplier);
                        break;
                    case PlinkoSlotType.Unit:
                        LowerQueuedCount = Mathf.Min(_config.maxQueuedBallsPerSide, LowerQueuedCount + 1);
                        break;
                }
                return;
            }

            int idx = slot.UnitSlotIndex;
            if (idx < 0 || idx >= 4) return;
            if (_board.UnitGates[idx].IsLocked)
            {
                // Safety fallback: refund locked hit back to lower queue
                LowerQueuedCount = Mathf.Min(_config.maxQueuedBallsPerSide, LowerQueuedCount + 1);
                return;
            }

            UnitDefinitionSO unitDef = _faction.roster[idx];
            _unitSlotCharges[idx]++;
            if (_unitSlotCharges[idx] >= unitDef.plinkoBallCost)
            {
                _unitSlotCharges[idx] = 0;
                _bus.Publish(new UnitSpawnRequestedEvent(_side, unitDef));
            }
            PublishSlotCharge(idx);
        }

        private void PublishSlotCharge(int idx)
        {
            UnitDefinitionSO unitDef = _faction.roster[idx];
            PlinkoSlotGate gate = _board.UnitGates[idx];
            _bus.Publish(new UnitChargeChangedEvent(
                _side, idx, _unitSlotCharges[idx], unitDef.plinkoBallCost, gate.IsLocked, gate.UnlockProgress));
        }
    }
}
