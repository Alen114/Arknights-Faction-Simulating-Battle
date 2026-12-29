using System.Collections.Generic;
using UnityEngine;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Plinko
{
    public sealed class FactionPlinkoRig : MonoBehaviour
    {
        private struct SplitBurstRing
        {
            public GameObject Obj;
            public SpriteRenderer Renderer;
            public float Elapsed;
            public float Duration;
            public float StartScale;
            public float EndScale;
            public Color BaseColor;
        }

        private struct SplitReturnOrb
        {
            public GameObject Obj;
            public SpriteRenderer Renderer;
            public Vector2 StartLocal;
            public Vector2 CornerLocal;
            public Vector2 CannonLocal;
            public float Delay;
            public float Elapsed;
            public float Duration;
            public bool IsPermanent;
            public bool GoldenHighlight;
        }

        [Header("高清棋盘精灵贴图（可选，留空自动回退）")]
        [SerializeField] private Sprite upperBoardPanelSprite;
        [SerializeField] private Sprite lowerBoardPanelSprite;
        [SerializeField] private Sprite pegMetalSprite;
        [SerializeField] private Sprite cannonHubSprite;
        [SerializeField] private Sprite cannonBarrelSprite;
        [SerializeField] private Sprite hazardRampSprite;
        [SerializeField] private Sprite orbGlowSprite;

        private static Sprite _sharedBurstRingSprite;
        private static Sprite _sharedReturnOrbSprite;

        private FactionSide _side;
        private FactionDefinitionSO _faction;
        private PlinkoBoardConfigSO _config;
        private MatchEventBus _bus;
        private DeterministicRng _rng;
        private PlinkoBallPool _pool;
        private PlinkoBoardBuildResult _board;
        private Transform _geometryRoot;
        private PhysicsMaterial2D _bounceMaterial;
        private int _ballLayer;

        private const float SplitReturnDurationSeconds = 0.88f;
        private const float SplitReturnStaggerSeconds = 0.14f;
        private const float SplitBurstFireSpacingSeconds = 0.14f;
        private const int MaxConcurrentSplitTransit = 12;

        private const int ReinforcementCost = 12;
        private int _reinforcementBalls;
        private readonly int[] _unitSlotCharges = new int[4];
        private System.Func<FactionSide, bool> _canDeployBoss;
        private readonly Stack<GameObject> _burstPool = new Stack<GameObject>();
        private readonly List<SplitBurstRing> _activeBursts = new List<SplitBurstRing>();
        private readonly Stack<GameObject> _returnOrbPool = new Stack<GameObject>();
        private readonly List<SplitReturnOrb> _activeReturnOrbs = new List<SplitReturnOrb>();
        private readonly Queue<bool> _splitImmediateBurstQueue = new Queue<bool>();
        private bool _isRunning;
        private float _elapsedSeconds;
        private float _upperLaunchTimer;
        private float _minimumUpperFireInterval;
        private float _lowerLaunchTimer;
        private float _splitBurstFireCooldown;
        private float _lastPublishedFireInterval = 5f;
        private float _pegSparkCooldown;
        private float _upperRecoil;
        private float _lowerRecoil;
        private int _lowerBonusQueuedCount;
        private float _mirrorX;

        public int UpperQueuedCount { get; private set; }
        public int LowerQueuedCount { get; private set; }
        public int ActiveBallCount => _pool != null ? _pool.ActiveCount : 0;
        public int ActivePermanentBallCount => _pool != null ? _pool.ActivePermanentCount : 0;
        public int ActiveSplitReturnCount => _activeReturnOrbs.Count;
        public int PendingSplitBurstCount => _splitImmediateBurstQueue.Count;
        public float ElapsedSeconds => _elapsedSeconds;
        public float CurrentUpperFireInterval => GetUpperFireIntervalSeconds(_elapsedSeconds, _minimumUpperFireInterval);
        public int TotalOwnedBalls => ActivePermanentBallCount + UpperQueuedCount + LowerQueuedCount + _activeReturnOrbs.Count + _splitImmediateBurstQueue.Count;
        public int TotalPooledBalls => _pool != null ? _pool.TotalCreatedCount : 0;

        /// <summary>
        /// 上层大炮纯时间分段发射间隔（不受 SUPPLY 限制）：
        /// 0-60s: 5s | 60-120s: 4s | 120-180s: 3s | 180-240s: 2s | 240s+: 1s
        /// </summary>
        public static float GetUpperFireIntervalSeconds(float elapsedSeconds, float minimumInterval = 0f)
        {
            float interval = elapsedSeconds < 60f ? 5f : elapsedSeconds < 120f ? 4f :
                elapsedSeconds < 180f ? 3f : elapsedSeconds < 240f ? 2f : 1f;
            return Mathf.Max(interval, minimumInterval);
        }

        public void ConfigureVisualSprites(
            Sprite upperPanel, Sprite lowerPanel, Sprite pegMetal,
            Sprite cannonHub, Sprite cannonBarrel, Sprite hazardRamp, Sprite orbGlow)
        {
            upperBoardPanelSprite = upperPanel;
            lowerBoardPanelSprite = lowerPanel;
            pegMetalSprite = pegMetal;
            cannonHubSprite = cannonHub;
            cannonBarrelSprite = cannonBarrel;
            hazardRampSprite = hazardRamp;
            orbGlowSprite = orbGlow;
        }

        public Vector3 GetUpperSlotWorldPos(int index)
        {
            if (_board != null && index >= 0 && index < _board.UpperSlotLabelLocalPositions.Length)
            {
                return transform.TransformPoint(_board.UpperSlotLabelLocalPositions[index]);
            }
            float m = _mirrorX == 0f ? 1f : _mirrorX;
            float localX = PlinkoBoardGenerator.GetUpperSlotCenterLocalX(Mathf.Clamp(index, 0, 2)) * m;
            return transform.TransformPoint(new Vector3(localX, PlinkoBoardGenerator.UpperCenterY - PlinkoBoardGenerator.UpperHeight * 0.5f + 0.26f, 0f));
        }

        public Vector3 GetLowerSlotWorldPos(int index)
        {
            if (_board != null && index >= 0 && index < _board.LowerSlotLabelLocalPositions.Length)
            {
                return transform.TransformPoint(_board.LowerSlotLabelLocalPositions[index]);
            }
            float slotW = PlinkoBoardGenerator.BoardWidth / 4f;
            float localX = ((1.5f - Mathf.Clamp(index, 0, 3)) * slotW) * (_mirrorX == 0f ? 1f : _mirrorX);
            return transform.TransformPoint(new Vector3(localX, PlinkoBoardGenerator.LowerCenterY - PlinkoBoardGenerator.LowerHeight * 0.5f + 0.16f, 0f));
        }

        public Vector3 GetSupplyBadgeWorldPos()
        {
            if (_board != null)
            {
                return transform.TransformPoint(_board.SupplyBadgeLocalPos);
            }
            float m = _mirrorX == 0f ? 1f : _mirrorX;
            return transform.TransformPoint(new Vector3(-2.90f * m, PlinkoBoardGenerator.UpperCenterY + PlinkoBoardGenerator.UpperHeight * 0.5f - 0.28f, 0f));
        }

        public void Initialize(FactionSide side, FactionDefinitionSO faction, PlinkoBoardConfigSO config, MatchEventBus bus,
            DeterministicRng rng, System.Func<FactionSide, bool> canDeployBoss = null, float minimumUpperFireInterval = 0f)
        {
            _canDeployBoss = canDeployBoss;
            _minimumUpperFireInterval = minimumUpperFireInterval;
            _side = side;
            _faction = faction;
            _config = config;
            _bus = bus;
            _rng = rng;
            _mirrorX = side == FactionSide.Left ? 1f : -1f;

            ClearBursts();
            ClearReturnOrbs(true);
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
            _ballLayer = side == FactionSide.Left ? 9 : 11;

            _bounceMaterial = new PhysicsMaterial2D("PlinkoBounce_" + side)
            {
                bounciness = config.ballBounciness,
                friction = 0.03f
            };

            Sprite board = Resources.Load<Sprite>("Broadcast/Board");
            Sprite ramp = Resources.Load<Sprite>("Broadcast/Ramp");
            PlinkoBoardVisualTheme theme = new PlinkoBoardVisualTheme
            {
                UpperBoardPanel = board != null ? board : upperBoardPanelSprite,
                LowerBoardPanel = board != null ? board : lowerBoardPanelSprite,
                PegMetal = pegMetalSprite,
                CannonHub = cannonHubSprite,
                CannonBarrel = cannonBarrelSprite,
                HazardRamp = ramp != null ? ramp : hazardRampSprite,
                OrbSoftGlow = orbGlowSprite
            };

            _board = PlinkoBoardGenerator.Build(_geometryRoot, _mirrorX, boardLayer, config, faction, _bounceMaterial, HandleSlotHit, theme, HandlePegHit);
            _pool = new PlinkoBallPool();
            int prewarm = Mathf.Min(Mathf.Max(20, config.maxTotalBallsPerSide + 8), config.maxActiveBallsPerSide);
            _pool.Initialize(_geometryRoot, _ballLayer, faction.themeColor, _bounceMaterial, prewarm, config.ballGravityScale, orbGlowSprite);

            ResetBoard();
        }

        private void OnDestroy()
        {
            ClearBursts();
            ClearReturnOrbs(true);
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
            if (_board != null)
            {
                if (_board.UpperPegTrack != null) _board.UpperPegTrack.SetRunning(running);
                if (_board.LowerPegTrack != null) _board.LowerPegTrack.SetRunning(running);
            }
        }

        public void ResetBoard()
        {
            _pool?.ReturnAll();
            ClearBursts();
            ClearReturnOrbs();
            _elapsedSeconds = 0f;
            // Fire the first opening ball promptly (~0.8s after match start), then strictly every 5s -> 4s -> 3s -> 2s -> 1s
            _upperLaunchTimer = 4.2f;
            _lowerLaunchTimer = 0f;
            _splitBurstFireCooldown = 0f;
            _lastPublishedFireInterval = CurrentUpperFireInterval;
            _pegSparkCooldown = 0f;
            _upperRecoil = 0f;
            _lowerRecoil = 0f;
            _lowerBonusQueuedCount = 0;
            _reinforcementBalls = 0;
            UpperQueuedCount = 0;
            LowerQueuedCount = 0;

            if (_board != null)
            {
                if (_board.UpperPegTrack != null) _board.UpperPegTrack.ResetTrack();
                if (_board.LowerPegTrack != null) _board.LowerPegTrack.ResetTrack();
                if (_board.LowerLockWall != null) ApplyWallSchedule();
            }

            for (int i = 0; i < 4; i++)
            {
                _unitSlotCharges[i] = 0;
                if (_board != null && _board.UnitGates[i] != null)
                {
                    if (_board.LowerLockWall != null)
                    {
                        _board.UnitGates[i].SyncExternalLockState(
                            _board.LowerLockWall.IsSlotLocked(i),
                            _board.LowerLockWall.GetSlotUnlockProgress(i));
                    }
                    else
                    {
                        _board.UnitGates[i].ResetUnlock(_faction.roster[i].unlockAtSeconds);
                    }
                    PublishSlotCharge(i);
                }
            }

            PublishReinforcementCharge();
            UpdateCannonVisualAngles();
            PublishSupplyState();
        }

        private void ApplyWallSchedule()
        {
            // A saved episode has no "previous" roster to diff against. Rebuild
            // its timeline from the same three timestamps used for live edits.
            var roster = _faction.roster;
            _board.LowerLockWall.ApplyUnlockSchedule(roster[1].unlockAtSeconds,
                roster[2].unlockAtSeconds, roster[3].unlockAtSeconds, _elapsedSeconds);
        }

        public void ApplyLiveTuning(FactionDefinitionSO previous)
        {
            if (_board == null || previous == null) return;
            bool scheduleChanged = false;
            for (int i = 1; i < 4; ++i)
                if (_faction.roster[i].unlockAtSeconds != previous.roster[i].unlockAtSeconds) scheduleChanged = true;
            if (scheduleChanged && _board.LowerLockWall != null) ApplyWallSchedule();
            for (int i = 0; i < 4; ++i)
            {
                var unit = _faction.roster[i];
                // An edit cannot create a paid order. The next valid ball may
                // finish the new cost. Leave unrelated T4 reserves untouched.
                if (unit.plinkoBallCost != previous.roster[i].plinkoBallCost)
                    _unitSlotCharges[i] = Mathf.Min(_unitSlotCharges[i], Mathf.Max(0, unit.plinkoBallCost - 1));
                if (scheduleChanged)
                {
                    var gate = _board.UnitGates[i];
                    gate.ResetUnlock(unit.unlockAtSeconds);
                    var wall = _board.LowerLockWall;
                    if (wall != null) gate.SyncExternalLockState(wall.IsSlotLocked(i), wall.GetSlotUnlockProgress(i));
                    else gate.UpdateUnlock(_elapsedSeconds);
                }
                PublishSlotCharge(i);
            }
        }

        public PlinkoSlotGate GetUnitGate(int slotIndex)
        {
            return _board != null && slotIndex >= 0 && slotIndex < 4 ? _board.UnitGates[slotIndex] : null;
        }

        public PlinkoSlidingLockWall GetLowerLockWall()
        {
            return _board != null ? _board.LowerLockWall : null;
        }

        public bool TryGetLockWallOverlayState(out Vector3 curtainCenterWorld, out float lockedWidthFraction, out float unlockProgress)
        {
            if (_board != null && _board.LowerLockWall != null)
            {
                return _board.LowerLockWall.TryGetOverlayState(out curtainCenterWorld, out lockedWidthFraction, out unlockProgress);
            }
            curtainCenterWorld = Vector3.zero;
            lockedWidthFraction = 0f;
            unlockProgress = 1f;
            return false;
        }

        public void ForceSpawnUpperBall(Vector2 localPos, Vector2 velocity)
        {
            SpawnBallInternal(true, transform.TransformPoint(localPos), velocity, false, false, 0f, false);
            PublishSupplyState();
        }

        public void ForceSpawnLowerBall(Vector2 localPos, Vector2 velocity)
        {
            SpawnBallInternal(false, transform.TransformPoint(localPos), velocity, false, false, 0f, false);
            PublishSupplyState();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_pegSparkCooldown > 0f) _pegSparkCooldown = Mathf.Max(0f, _pegSparkCooldown - dt);

            // Smooth cannon barrel recoil springback
            if (_upperRecoil > 0f)
            {
                _upperRecoil = Mathf.Max(0f, _upperRecoil - dt * 7.5f);
                if (_board != null && _board.UpperCannonBarrel != null)
                {
                    _board.UpperCannonBarrel.localPosition = new Vector3(0.28f - _upperRecoil * 0.13f, 0f, 0f);
                }
            }
            if (_lowerRecoil > 0f)
            {
                _lowerRecoil = Mathf.Max(0f, _lowerRecoil - dt * 7.5f);
                if (_board != null && _board.LowerCannonBarrel != null)
                {
                    _board.LowerCannonBarrel.localPosition = new Vector3(0.28f - _lowerRecoil * 0.13f, 0f, 0f);
                }
            }

            if (_activeBursts.Count == 0) return;
            for (int i = _activeBursts.Count - 1; i >= 0; i--)
            {
                SplitBurstRing r = _activeBursts[i];
                if (r.Obj == null)
                {
                    _activeBursts.RemoveAt(i);
                    continue;
                }
                r.Elapsed += dt;
                float t = r.Elapsed / r.Duration;
                if (t >= 1f)
                {
                    r.Obj.SetActive(false);
                    _burstPool.Push(r.Obj);
                    _activeBursts.RemoveAt(i);
                    continue;
                }
                float scale = Mathf.Lerp(r.StartScale, r.EndScale, 1f - (1f - t) * (1f - t));
                r.Obj.transform.localScale = PlinkoLayout.ArtScale * scale;
                r.Renderer.color = new Color(r.BaseColor.r, r.BaseColor.g, r.BaseColor.b, (1f - t) * r.BaseColor.a);
                _activeBursts[i] = r;
            }
        }

        private void FixedUpdate()
        {
            if (!_isRunning || _config == null || _board == null) return;

            float dt = Time.fixedDeltaTime;
            _elapsedSeconds += dt;
            if (_canDeployBoss != null && _unitSlotCharges[3] >= _faction.roster[3].plinkoBallCost &&
                _canDeployBoss(_side))
            {
                _unitSlotCharges[3] = 0;
                RequestDeployment(3);
                PublishSlotCharge(3);
            }
            if (_splitBurstFireCooldown > 0f) _splitBurstFireCooldown = Mathf.Max(0f, _splitBurstFireCooldown - dt);
            UpdateCannonVisualAngles();
            UpdateReturnOrbs(dt);

            if (_board.LowerLockWall != null)
            {
                _board.LowerLockWall.UpdateWall(_elapsedSeconds);
            }

            for (int i = 0; i < 4; i++)
            {
                bool wasLocked = _board.UnitGates[i].IsLocked;
                if (_board.LowerLockWall != null)
                {
                    _board.UnitGates[i].SyncExternalLockState(
                        _board.LowerLockWall.IsSlotLocked(i),
                        _board.LowerLockWall.GetSlotUnlockProgress(i));
                }
                else
                {
                    _board.UnitGates[i].UpdateUnlock(_elapsedSeconds);
                }
                if (wasLocked || _board.UnitGates[i].IsLocked) PublishSlotCharge(i);
            }

            // The episode can slow regular shots without throttling split returns.
            float upperInterval = CurrentUpperFireInterval;
            if (!Mathf.Approximately(upperInterval, _lastPublishedFireInterval))
            {
                _lastPublishedFireInterval = upperInterval;
                PublishSupplyState();
            }

            _upperLaunchTimer += dt;
            if (_upperLaunchTimer >= upperInterval && ActiveBallCount < _config.maxActiveBallsPerSide)
            {
                _upperLaunchTimer -= upperInterval;
                if (_upperLaunchTimer > upperInterval) _upperLaunchTimer = 0f;
                LaunchFromCannon(true, false);
                PublishSupplyState();
            }

            // 2. Split-returned balls immediately burst-fire back-to-back as soon as they reach the upper cannon!
            if (_splitImmediateBurstQueue.Count > 0
                && _splitBurstFireCooldown <= 0f
                && ActiveBallCount < _config.maxActiveBallsPerSide)
            {
                bool isGoldenSplitTwin = _splitImmediateBurstQueue.Dequeue();
                _splitBurstFireCooldown = SplitBurstFireSpacingSeconds;
                LaunchFromCannon(true, isGoldenSplitTwin);
                PublishSupplyState();
            }

            int totalLowerWaiting = LowerQueuedCount + _lowerBonusQueuedCount;
            float lowerInterval = Mathf.Lerp(_config.lowerLaunchInterval, 0.24f, Mathf.Clamp01((totalLowerWaiting - 1f) / 6f));
            _lowerLaunchTimer += dt;
            if (totalLowerWaiting > 0 && _lowerLaunchTimer >= lowerInterval && ActiveBallCount < _config.maxActiveBallsPerSide)
            {
                _lowerLaunchTimer = 0f;
                bool isBonusShot = false;
                if (LowerQueuedCount > 0)
                {
                    LowerQueuedCount--;
                }
                else
                {
                    _lowerBonusQueuedCount--;
                    isBonusShot = true;
                }
                LaunchFromCannon(false, isBonusShot);
                PublishSupplyState();
            }
        }

        private void UpdateCannonVisualAngles()
        {
            if (_board == null || _config == null) return;

            if (_board.UpperCannonPivot != null)
            {
                float upperDeg = _config.EvaluateLaunchAngleDeg(true, _elapsedSeconds);
                float worldDeg = _mirrorX > 0f ? upperDeg : (180f - upperDeg);
                _board.UpperCannonPivot.localRotation = Quaternion.Euler(0f, 0f, worldDeg);
            }

            if (_board.LowerCannonPivot != null)
            {
                float lowerDeg = _config.EvaluateLaunchAngleDeg(false, _elapsedSeconds);
                float worldDeg = _mirrorX > 0f ? (180f - lowerDeg) : lowerDeg;
                _board.LowerCannonPivot.localRotation = Quaternion.Euler(0f, 0f, worldDeg);
            }
        }

        private void LaunchFromCannon(bool isUpper, bool isTemporaryBonus)
        {
            Vector2 localOrigin = isUpper ? _board.UpperLauncherLocalPos : _board.LowerLauncherLocalPos;
            float baseDirX = isUpper ? _mirrorX : -_mirrorX;
            float angleDeg = _config.EvaluateLaunchAngleDeg(isUpper, _elapsedSeconds, _rng.NextFloat(-4f, 4f));
            float rad = angleDeg * Mathf.Deg2Rad;

            Vector2 dir = new Vector2(baseDirX * Mathf.Cos(rad), Mathf.Sin(rad)).normalized;
            float baseSpeed = isUpper ? _config.upperLaunchSpeed : _config.lowerLaunchSpeed;
            float variance = isUpper ? _config.upperLaunchSpeedVariance : _config.lowerLaunchSpeedVariance;
            float speed = Mathf.Max(2.5f, baseSpeed + _rng.NextFloat(-variance, variance));

            Vector2 muzzleLocal = localOrigin + dir * 0.34f;
            Vector3 muzzleWorld = transform.TransformPoint(muzzleLocal);
            SpawnBallInternal(isUpper, muzzleWorld, dir * speed, isTemporaryBonus, isTemporaryBonus, 0f, isTemporaryBonus);

            // Snappy barrel recoil + crisp faction muzzle puff ring
            if (isUpper) _upperRecoil = 1f;
            else _lowerRecoil = 1f;
            Color muzzleCol = _faction != null ? Color.Lerp(_faction.themeColor, Color.white, 0.35f) : Color.white;
            muzzleCol.a = 0.78f;
            SpawnSplitBurstRing(muzzleWorld, muzzleCol, 0.12f, 0.56f, 0.16f);
        }

        private void HandlePegHit(Vector3 worldPos)
        {
            if (!_isRunning || _pegSparkCooldown > 0f) return;
            _pegSparkCooldown = 0.045f;
            SpawnSplitBurstRing(worldPos, new Color(0.60f, 0.90f, 1.00f, 0.62f), 0.18f, 0.54f, 0.16f);
        }

        private void SpawnBallInternal(
            bool isUpper,
            Vector2 worldPos,
            Vector2 velocity,
            bool isSplitClone,
            bool isTemporaryBonus,
            float triggerIgnoreDuration,
            bool goldenHighlight)
        {
            PlinkoBallAgent ball = _pool.Rent();
            ball.Configure(isUpper, transform.position, _config, _rng, HandleBallExpired, isSplitClone, isTemporaryBonus, triggerIgnoreDuration);
            ball.ApplyVisualTint(_pool.BaseTint, goldenHighlight);
            ball.Launch(worldPos, velocity);
        }

        private void HandleBallExpired(PlinkoBallAgent ball, bool wasUpper)
        {
            if (!_pool.Return(ball)) return;
            if (!_isRunning)
            {
                PublishSupplyState();
                return;
            }
            if (!wasUpper)
            {
                LowerQueuedCount = Mathf.Min(_config.maxQueuedBallsPerSide, LowerQueuedCount + 1);
            }
            PublishSupplyState();
        }

        private void HandleSlotHit(PlinkoSlotTrigger slot, PlinkoBallAgent ball)
        {
            bool wasClone = ball.IsSplitClone;
            bool wasTemp = ball.IsTemporaryBonus;
            Vector3 hitWorldPos = ball.transform.position;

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
                        HandleSplitSlotHit(hitWorldPos, wasClone, wasTemp);
                        break;

                    case PlinkoSlotType.Unit:
                        LowerQueuedCount = Mathf.Min(_config.maxQueuedBallsPerSide, LowerQueuedCount + 1);
                        break;
                }

                PublishSupplyState();
                return;
            }

            int idx = slot.UnitSlotIndex;
            if (idx < 0 || idx >= 4) return;
            Vector3 hitLocalPos = transform.InverseTransformPoint(hitWorldPos);
            bool blockedByWall = _board.LowerLockWall != null && _board.LowerLockWall.IsLocalXLocked(hitLocalPos.x);
            if (_board.UnitGates[idx].IsLocked || blockedByWall)
            {
                LowerQueuedCount = Mathf.Min(_config.maxQueuedBallsPerSide, LowerQueuedCount + 1);
                PublishSupplyState();
                return;
            }

            CreditUnitSlot(idx);
            PublishSupplyState();
        }

        private void CreditUnitSlot(int idx)
        {
            UnitDefinitionSO unitDef = _faction.roster[idx];
            // A full T4 slot holds one reserve. Further hits still count towards infantry.
            int cost = unitDef.plinkoBallCost;
            _unitSlotCharges[idx] = Mathf.Min(_unitSlotCharges[idx] + 1, cost);
            if (_unitSlotCharges[idx] >= cost && (idx != 3 || _canDeployBoss == null || _canDeployBoss(_side)))
            {
                _unitSlotCharges[idx] = 0;
                RequestDeployment(idx);
            }
            PublishSlotCharge(idx);

            // The ball keeps its original slot credit, even when both deployments trigger together.
            if (idx > 0)
            {
                if (++_reinforcementBalls >= ReinforcementCost)
                {
                    _reinforcementBalls = 0;
                    RequestDeployment(0);
                }
                PublishReinforcementCharge();
            }
        }

        private void PublishReinforcementCharge()
        {
            _bus?.Publish(new ReinforcementChargeChangedEvent(_side, _reinforcementBalls, ReinforcementCost));
        }

        private void RequestDeployment(int idx)
        {
            _bus.Publish(new UnitSpawnRequestedEvent(_side, _faction.roster[idx]));
            // Radiant summon burst over the unit standee when a unit deploys (extra dramatic for T3/T4!)
            Vector3 standeeWorld = GetLowerSlotWorldPos(idx) + new Vector3(0f, 0.56f, 0f);
            Color summonCol = idx >= 3
                ? new Color(1.00f, 0.86f, 0.34f, 0.96f)
                : Color.Lerp(_faction.themeColor, Color.white, 0.30f);
            SpawnSplitBurstRing(standeeWorld, summonCol, 0.24f, idx >= 2 ? 1.85f : 1.35f, 0.36f);
            if (idx >= 2)
            {
                SpawnSplitBurstRing(standeeWorld, new Color(1f, 1f, 1f, 0.85f), 0.16f, 1.25f, 0.24f);
            }
        }

        private void HandleSplitSlotHit(Vector3 hitWorldPos, bool wasClone, bool wasTemp)
        {
            // Always show a bright golden split shockwave right where the ball entered SPLIT
            SpawnSplitBurstRing(hitWorldPos, new Color(1.00f, 0.82f, 0.22f, 0.95f), 0.26f, 1.55f, 0.34f);

            // Safety cap against pathological rapid chain loops while allowing normal split balls to work cleanly
            if (_activeReturnOrbs.Count + _splitImmediateBurstQueue.Count >= MaxConcurrentSplitTransit)
            {
                return;
            }

            // Carry 2 balls visibly & steadily along the bottom return rail and up the outer wall straight into the upper cannon;
            // upon arrival, the upper cannon immediately rapid-fires both balls back-to-back!
            Vector3 hitLocal = transform.InverseTransformPoint(hitWorldPos);
            float splitCenterX = PlinkoBoardGenerator.GetUpperSlotCenterLocalX(1) * _mirrorX;
            float halfTravel = PlinkoBoardGenerator.GetUpperSlotWidth(1) * 0.5f - 0.20f;
            float clampedX = Mathf.Clamp(hitLocal.x, splitCenterX - halfTravel, splitCenterX + halfTravel);
            float bottomRailY = PlinkoBoardGenerator.UpperCenterY - PlinkoBoardGenerator.UpperHeight * 0.5f + 0.14f;
            Vector2 startLocal = new Vector2(clampedX, bottomRailY);
            Vector2 cornerLocal = new Vector2(-3.58f * _mirrorX, bottomRailY);
            Vector2 cannonLocal = _board != null ? _board.UpperLauncherLocalPos : new Vector2(-3.42f * _mirrorX, bottomRailY + 1.07f);

            // Ball #1 (faction orb) + Ball #2 (golden split twin) glide back steadily and fire immediately back-to-back on arrival!
            EnqueueSplitReturnOrb(startLocal, cornerLocal, cannonLocal, 0.00f, SplitReturnDurationSeconds, false);
            EnqueueSplitReturnOrb(startLocal, cornerLocal, cannonLocal, SplitReturnStaggerSeconds, SplitReturnDurationSeconds, true);
        }

        private void EnqueueSplitReturnOrb(
            Vector2 startLocal,
            Vector2 cornerLocal,
            Vector2 cannonLocal,
            float delay,
            float duration,
            bool goldenHighlight)
        {
            GameObject go = null;
            while (_returnOrbPool.Count > 0 && go == null)
            {
                go = _returnOrbPool.Pop();
            }
            if (go == null)
            {
                go = CreateReturnOrbObject();
            }

            SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
            Color col = goldenHighlight
                ? new Color(1.00f, 0.84f, 0.22f, 0.98f)
                : (_faction != null ? Color.Lerp(_faction.themeColor, Color.white, 0.22f) : Color.white);
            sr.color = col;
            go.transform.localPosition = new Vector3(startLocal.x, startLocal.y, 0f);
            go.SetActive(delay <= 0.001f);

            _activeReturnOrbs.Add(new SplitReturnOrb
            {
                Obj = go,
                Renderer = sr,
                StartLocal = startLocal,
                CornerLocal = cornerLocal,
                CannonLocal = cannonLocal,
                Delay = Mathf.Max(0f, delay),
                Elapsed = 0f,
                Duration = Mathf.Max(0.10f, duration),
                IsPermanent = !goldenHighlight,
                GoldenHighlight = goldenHighlight
            });
        }

        private void UpdateReturnOrbs(float dt)
        {
            if (_activeReturnOrbs.Count == 0) return;

            bool stateChanged = false;
            for (int i = _activeReturnOrbs.Count - 1; i >= 0; i--)
            {
                SplitReturnOrb orb = _activeReturnOrbs[i];
                if (orb.Delay > 0f)
                {
                    orb.Delay -= dt;
                    if (orb.Delay <= 0f && orb.Obj != null)
                    {
                        orb.Obj.SetActive(true);
                    }
                    _activeReturnOrbs[i] = orb;
                    continue;
                }

                orb.Elapsed += dt;
                float t = Mathf.Clamp01(orb.Elapsed / orb.Duration);
                if (t >= 1f)
                {
                    if (orb.Obj != null)
                    {
                        orb.Obj.SetActive(false);
                        _returnOrbPool.Push(orb.Obj);
                    }
                    _activeReturnOrbs.RemoveAt(i);

                    // Queue for immediate back-to-back firing straight out of the upper cannon!
                    _splitImmediateBurstQueue.Enqueue(orb.GoldenHighlight);

                    // Crisp reload glint right on the upper cannon hub when each returned ball arrives
                    Color glintCol = orb.GoldenHighlight
                        ? new Color(1.00f, 0.85f, 0.24f, 0.88f)
                        : (_faction != null ? Color.Lerp(_faction.themeColor, Color.white, 0.35f) : Color.white);
                    SpawnSplitBurstRing(transform.TransformPoint(orb.CannonLocal), glintCol, 0.14f, 0.48f, 0.16f);
                    stateChanged = true;
                    continue;
                }

                // 2-segment return rail: glide steadily along the bottom rail, then climb up the outer wall into the upper cannon!
                Vector2 pos;
                const float railSplit = 0.65f;
                if (t < railSplit)
                {
                    float u = t / railSplit;
                    float eased = u * (2f - u);
                    pos = new Vector2(
                        Mathf.Lerp(orb.StartLocal.x, orb.CornerLocal.x, eased),
                        Mathf.Lerp(orb.StartLocal.y, orb.CornerLocal.y, eased));
                }
                else
                {
                    float u = (t - railSplit) / (1f - railSplit);
                    float eased = u * u * (3f - 2f * u);
                    pos = new Vector2(
                        Mathf.Lerp(orb.CornerLocal.x, orb.CannonLocal.x, eased),
                        Mathf.Lerp(orb.CornerLocal.y, orb.CannonLocal.y, eased));
                }

                if (orb.Obj != null)
                {
                    orb.Obj.transform.localPosition = new Vector3(pos.x, pos.y, 0f);
                }
                _activeReturnOrbs[i] = orb;
            }

            if (stateChanged)
            {
                PublishSupplyState();
            }
        }

        private GameObject CreateReturnOrbObject()
        {
            GameObject go = new GameObject("SplitReturnOrb");
            go.transform.SetParent(_geometryRoot != null ? _geometryRoot : transform, false);
            go.layer = _ballLayer;
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            Sprite sp = orbGlowSprite != null ? orbGlowSprite : GetSharedReturnOrbSprite();
            sr.sprite = sp;
            sr.sortingOrder = 19;
            Bounds b = sp.bounds;
            float scale = 0.28f / Mathf.Max(0.01f, Mathf.Max(b.size.x, b.size.y));
            go.transform.localScale = PlinkoLayout.ArtScale * scale;
            return go;
        }

        private void ClearReturnOrbs(bool clearPool = false)
        {
            for (int i = 0; i < _activeReturnOrbs.Count; i++)
            {
                if (_activeReturnOrbs[i].Obj != null)
                {
                    _activeReturnOrbs[i].Obj.SetActive(false);
                    _returnOrbPool.Push(_activeReturnOrbs[i].Obj);
                }
            }
            _activeReturnOrbs.Clear();
            _splitImmediateBurstQueue.Clear();
            if (clearPool)
            {
                _returnOrbPool.Clear();
            }
        }

        private static Sprite GetSharedReturnOrbSprite()
        {
            if (_sharedReturnOrbSprite != null) return _sharedReturnOrbSprite;
            const int size = 32;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - r) / r;
                    float dy = (y + 0.5f - r) / r;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = dist < 0.72f ? 1f : Mathf.Clamp01((1f - dist) / 0.28f);
                    float highlight = Mathf.Clamp01(1f - Mathf.Sqrt((dx + 0.22f) * (dx + 0.22f) + (dy - 0.22f) * (dy - 0.22f)) * 1.4f);
                    float rgb = Mathf.Lerp(0.86f, 1f, highlight);
                    tex.SetPixel(x, y, new Color(rgb, rgb, rgb, alpha));
                }
            }
            tex.Apply();
            _sharedReturnOrbSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            return _sharedReturnOrbSprite;
        }

        private void SpawnSplitBurstRing(Vector3 worldPos, Color color, float startScale, float endScale, float duration)
        {
            if (_geometryRoot == null) return;
            GameObject go;
            if (_burstPool.Count > 0)
            {
                go = _burstPool.Pop();
                if (go == null) go = CreateBurstRingObject();
            }
            else
            {
                go = CreateBurstRingObject();
            }

            go.SetActive(true);
            go.transform.position = new Vector3(worldPos.x, worldPos.y, 0f);
            go.transform.localScale = PlinkoLayout.ArtScale * startScale;
            SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
            sr.color = color;

            _activeBursts.Add(new SplitBurstRing
            {
                Obj = go,
                Renderer = sr,
                Elapsed = 0f,
                Duration = Mathf.Max(0.05f, duration),
                StartScale = startScale,
                EndScale = endScale,
                BaseColor = color
            });
        }

        private GameObject CreateBurstRingObject()
        {
            GameObject go = new GameObject("SplitBurstRing");
            go.transform.SetParent(_geometryRoot, false);
            go.layer = _ballLayer;
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = GetSharedBurstRingSprite();
            sr.sortingOrder = 19;
            return go;
        }

        private void ClearBursts()
        {
            for (int i = 0; i < _activeBursts.Count; i++)
            {
                if (_activeBursts[i].Obj != null)
                {
                    _activeBursts[i].Obj.SetActive(false);
                    _burstPool.Push(_activeBursts[i].Obj);
                }
            }
            _activeBursts.Clear();
            _burstPool.Clear();
        }

        private static Sprite GetSharedBurstRingSprite()
        {
            if (_sharedBurstRingSprite != null) return _sharedBurstRingSprite;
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
                    float ring = Mathf.Clamp01(1f - Mathf.Abs(d - 0.74f) * 5.6f);
                    float glow = Mathf.Clamp01(1f - d * 1.9f) * 0.45f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Max(ring, glow))));
                }
            }
            tex.Apply();
            _sharedBurstRingSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            return _sharedBurstRingSprite;
        }

        private void PublishSlotCharge(int idx)
        {
            UnitDefinitionSO unitDef = _faction.roster[idx];
            PlinkoSlotGate gate = _board.UnitGates[idx];
            _bus.Publish(new UnitChargeChangedEvent(
                _side, idx, _unitSlotCharges[idx], unitDef.plinkoBallCost, gate.IsLocked, gate.UnlockProgress));
        }

        private void PublishSupplyState()
        {
            if (_bus == null || _config == null) return;
            _bus.Publish(new PlinkoSupplyChangedEvent(
                _side,
                UpperQueuedCount,
                LowerQueuedCount,
                ActiveBallCount,
                TotalOwnedBalls,
                _config.maxTotalBallsPerSide,
                CurrentUpperFireInterval));
        }
    }
}
