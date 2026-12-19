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

        [Header("高清棋盘精灵贴图（可选，留空自动回退）")]
        [SerializeField] private Sprite upperBoardPanelSprite;
        [SerializeField] private Sprite lowerBoardPanelSprite;
        [SerializeField] private Sprite pegMetalSprite;
        [SerializeField] private Sprite cannonHubSprite;
        [SerializeField] private Sprite cannonBarrelSprite;
        [SerializeField] private Sprite hazardRampSprite;
        [SerializeField] private Sprite orbGlowSprite;

        private static Sprite _sharedBurstRingSprite;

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

        private readonly int[] _unitSlotCharges = new int[4];
        private readonly Stack<GameObject> _burstPool = new Stack<GameObject>();
        private readonly List<SplitBurstRing> _activeBursts = new List<SplitBurstRing>();
        private bool _isRunning;
        private float _elapsedSeconds;
        private float _supplyTimer;
        private float _upperLaunchTimer;
        private float _lowerLaunchTimer;
        private float _splitGrowthCooldown;
        private float _splitBurstCooldown;
        private int _lowerBonusQueuedCount;
        private int _lowerShotCounter;
        private float _mirrorX;

        public int UpperQueuedCount { get; private set; }
        public int LowerQueuedCount { get; private set; }
        public int ActiveBallCount => _pool != null ? _pool.ActiveCount : 0;
        public int ActivePermanentBallCount => _pool != null ? _pool.ActivePermanentCount : 0;
        public int TotalOwnedBalls => ActivePermanentBallCount + UpperQueuedCount + LowerQueuedCount;
        public int TotalPooledBalls => _pool != null ? _pool.TotalCreatedCount : 0;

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
            float slotW = PlinkoBoardGenerator.BoardWidth / 3f;
            float localX = (-slotW + Mathf.Clamp(index, 0, 2) * slotW) * (_mirrorX == 0f ? 1f : _mirrorX);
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

        public void Initialize(FactionSide side, FactionDefinitionSO faction, PlinkoBoardConfigSO config, MatchEventBus bus, DeterministicRng rng)
        {
            _side = side;
            _faction = faction;
            _config = config;
            _bus = bus;
            _rng = rng;
            _mirrorX = side == FactionSide.Left ? 1f : -1f;

            ClearBursts();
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

            PlinkoBoardVisualTheme theme = new PlinkoBoardVisualTheme
            {
                UpperBoardPanel = upperBoardPanelSprite,
                LowerBoardPanel = lowerBoardPanelSprite,
                PegMetal = pegMetalSprite,
                CannonHub = cannonHubSprite,
                CannonBarrel = cannonBarrelSprite,
                HazardRamp = hazardRampSprite,
                OrbSoftGlow = orbGlowSprite
            };

            _board = PlinkoBoardGenerator.Build(_geometryRoot, _mirrorX, boardLayer, config, faction, _bounceMaterial, HandleSlotHit, theme);
            _pool = new PlinkoBallPool();
            int prewarm = Mathf.Min(Mathf.Max(20, config.maxTotalBallsPerSide + 8), config.maxActiveBallsPerSide);
            _pool.Initialize(_geometryRoot, _ballLayer, faction.themeColor, _bounceMaterial, prewarm, config.ballGravityScale, orbGlowSprite);

            ResetBoard();
        }

        private void OnDestroy()
        {
            ClearBursts();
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
            ClearBursts();
            _elapsedSeconds = 0f;
            _supplyTimer = 0f;
            _upperLaunchTimer = 0f;
            _lowerLaunchTimer = 0f;
            _splitGrowthCooldown = 0f;
            _splitBurstCooldown = 0f;
            _lowerBonusQueuedCount = 0;
            _lowerShotCounter = 0;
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

            UpdateCannonVisualAngles();
            PublishSupplyState();
        }

        public PlinkoSlotGate GetUnitGate(int slotIndex)
        {
            return _board != null && slotIndex >= 0 && slotIndex < 4 ? _board.UnitGates[slotIndex] : null;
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
            if (_activeBursts.Count == 0) return;
            float dt = Time.deltaTime;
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
                r.Obj.transform.localScale = Vector3.one * scale;
                r.Renderer.color = new Color(r.BaseColor.r, r.BaseColor.g, r.BaseColor.b, (1f - t) * r.BaseColor.a);
                _activeBursts[i] = r;
            }
        }

        private void FixedUpdate()
        {
            if (!_isRunning || _config == null || _board == null) return;

            float dt = Time.fixedDeltaTime;
            _elapsedSeconds += dt;
            if (_splitGrowthCooldown > 0f) _splitGrowthCooldown = Mathf.Max(0f, _splitGrowthCooldown - dt);
            if (_splitBurstCooldown > 0f) _splitBurstCooldown = Mathf.Max(0f, _splitBurstCooldown - dt);
            UpdateCannonVisualAngles();

            for (int i = 0; i < 4; i++)
            {
                bool wasLocked = _board.UnitGates[i].IsLocked;
                _board.UnitGates[i].UpdateUnlock(_elapsedSeconds);
                if (wasLocked) PublishSlotCharge(i);
            }

            // Gentle periodic ramp-up drip guarantees steady progression even on unlucky RNG
            _supplyTimer += dt;
            if (_supplyTimer >= _config.upperSupplyInterval)
            {
                _supplyTimer -= _config.upperSupplyInterval;
                if (TotalOwnedBalls < _config.maxTotalBallsPerSide && UpperQueuedCount < _config.maxQueuedBallsPerSide)
                {
                    UpperQueuedCount++;
                    PublishSupplyState();
                }
            }

            // Calm opening (~2.95s/shot => ~1 unit every 6-8s) smoothly accelerating to brisk late-game cap (0.60s/shot)
            float rampFrac = Mathf.Clamp01((TotalOwnedBalls - 1f) / Mathf.Max(1f, _config.maxTotalBallsPerSide - 1f));
            float upperInterval = Mathf.Lerp(2.95f, 0.60f, Mathf.Pow(rampFrac, 0.90f));
            int maxConcurrentUpper = Mathf.Clamp(2 + TotalOwnedBalls / 4, 2, 4);

            _upperLaunchTimer += dt;
            if (UpperQueuedCount > 0
                && _upperLaunchTimer >= upperInterval
                && _pool.ActiveUpperCount < maxConcurrentUpper
                && ActiveBallCount < _config.maxActiveBallsPerSide)
            {
                _upperLaunchTimer = 0f;
                UpperQueuedCount--;
                LaunchFromCannon(true, false);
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

        private static float GetNextSplitGrowthCooldown(int newOwnedCount)
        {
            if (newOwnedCount < 5) return 14.0f;
            if (newOwnedCount < 8) return 20.0f;
            if (newOwnedCount < 10) return 26.0f;
            return 32.0f;
        }

        private float GetCurrentLaunchAngleDeg(bool isUpper)
        {
            float baseAngle = isUpper ? _config.upperLaunchBaseAngle : _config.lowerLaunchBaseAngle;
            float swingAmp = isUpper ? _config.launcherSwingAngle : Mathf.Min(_config.launcherSwingAngle, 15f);
            float phase = isUpper ? 0f : 1.7f;
            float swing = Mathf.Sin(_elapsedSeconds * _config.launcherSwingSpeed + phase) * swingAmp;
            return Mathf.Clamp(baseAngle + swing, 14f, 70f);
        }

        private void UpdateCannonVisualAngles()
        {
            if (_board == null || _config == null) return;

            if (_board.UpperCannonPivot != null)
            {
                float upperDeg = GetCurrentLaunchAngleDeg(true);
                float worldDeg = _mirrorX > 0f ? upperDeg : (180f - upperDeg);
                _board.UpperCannonPivot.localRotation = Quaternion.Euler(0f, 0f, worldDeg);
            }

            if (_board.LowerCannonPivot != null)
            {
                float lowerDeg = GetCurrentLaunchAngleDeg(false);
                float worldDeg = _mirrorX > 0f ? (180f - lowerDeg) : lowerDeg;
                _board.LowerCannonPivot.localRotation = Quaternion.Euler(0f, 0f, worldDeg);
            }
        }

        private void LaunchFromCannon(bool isUpper, bool isTemporaryBonus)
        {
            Vector2 localOrigin = isUpper ? _board.UpperLauncherLocalPos : _board.LowerLauncherLocalPos;
            float baseDirX = isUpper ? _mirrorX : -_mirrorX;
            float angleDeg = GetCurrentLaunchAngleDeg(isUpper) + _rng.NextFloat(-4f, 4f);
            float rad = Mathf.Clamp(angleDeg, 14f, 70f) * Mathf.Deg2Rad;

            Vector2 dir = new Vector2(baseDirX * Mathf.Cos(rad), Mathf.Sin(rad)).normalized;
            float baseSpeed = isUpper ? _config.upperLaunchSpeed : _config.lowerLaunchSpeed;
            float variance = isUpper ? _config.upperLaunchSpeedVariance : _config.lowerLaunchSpeedVariance;
            float speed = Mathf.Max(2.5f, baseSpeed + _rng.NextFloat(-variance, variance));

            // Once T3/T4 unlock on the lower board, weave long-arc high-speed shots so outer T3 & T4 Boss slots get steady ball flow
            if (!isUpper && _board != null)
            {
                _lowerShotCounter++;
                bool t4Unlocked = _board.UnitGates[3] != null && !_board.UnitGates[3].IsLocked;
                bool t3Unlocked = _board.UnitGates[2] != null && !_board.UnitGates[2].IsLocked;
                if (t4Unlocked && (_lowerShotCounter % 3 == 0))
                {
                    float highRad = Mathf.Clamp(41f + _rng.NextFloat(-4f, 5f), 32f, 52f) * Mathf.Deg2Rad;
                    dir = new Vector2(baseDirX * Mathf.Cos(highRad), Mathf.Sin(highRad)).normalized;
                    speed = Mathf.Max(speed, 11.4f + _rng.NextFloat(0.2f, 1.8f));
                }
                else if (t3Unlocked && (_lowerShotCounter % 3 == 1))
                {
                    float midRad = Mathf.Clamp(35f + _rng.NextFloat(-4f, 4f), 26f, 46f) * Mathf.Deg2Rad;
                    dir = new Vector2(baseDirX * Mathf.Cos(midRad), Mathf.Sin(midRad)).normalized;
                    speed = Mathf.Max(speed, 9.8f + _rng.NextFloat(0f, 1.4f));
                }
            }

            Vector2 muzzleLocal = localOrigin + dir * 0.34f;
            SpawnBallInternal(isUpper, transform.TransformPoint(muzzleLocal), dir * speed, isTemporaryBonus, isTemporaryBonus, 0f, isTemporaryBonus);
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
            bool wasTemp = ball.IsTemporaryBonus;
            if (!_pool.Return(ball)) return;
            if (!_isRunning || wasTemp)
            {
                PublishSupplyState();
                return;
            }
            if (wasUpper) UpperQueuedCount = Mathf.Min(_config.maxQueuedBallsPerSide, UpperQueuedCount + 1);
            else LowerQueuedCount = Mathf.Min(_config.maxQueuedBallsPerSide, LowerQueuedCount + 1);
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
                        if (!wasTemp)
                        {
                            UpperQueuedCount = Mathf.Min(_config.maxQueuedBallsPerSide, UpperQueuedCount + 1);
                        }
                        break;

                    case PlinkoSlotType.Split:
                        HandleSplitSlotHit(hitWorldPos, wasClone, wasTemp);
                        break;

                    case PlinkoSlotType.Unit:
                        if (!wasTemp)
                        {
                            LowerQueuedCount = Mathf.Min(_config.maxQueuedBallsPerSide, LowerQueuedCount + 1);
                        }
                        else if (_lowerBonusQueuedCount < 8)
                        {
                            _lowerBonusQueuedCount++;
                        }
                        break;
                }

                PublishSupplyState();
                return;
            }

            int idx = slot.UnitSlotIndex;
            if (idx < 0 || idx >= 4) return;
            if (_board.UnitGates[idx].IsLocked)
            {
                if (!wasTemp) LowerQueuedCount = Mathf.Min(_config.maxQueuedBallsPerSide, LowerQueuedCount + 1);
                else if (_lowerBonusQueuedCount < 8) _lowerBonusQueuedCount++;
                PublishSupplyState();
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

            if (!wasTemp)
            {
                UpperQueuedCount = Mathf.Min(_config.maxQueuedBallsPerSide, UpperQueuedCount + 1);
            }
            PublishSupplyState();
        }

        private void HandleSplitSlotHit(Vector3 hitWorldPos, bool wasClone, bool wasTemp)
        {
            // Always show a bright golden split shockwave right where the ball entered SPLIT
            SpawnSplitBurstRing(hitWorldPos, new Color(1.00f, 0.82f, 0.22f, 0.95f), 0.26f, 1.55f, 0.34f);

            // Prevent runaway chain loops from clones bouncing straight back into SPLIT
            if (wasClone || _splitBurstCooldown > 0f || ActiveBallCount + 2 > _config.maxActiveBallsPerSide)
            {
                if (!wasTemp)
                {
                    int toAdd = 1;
                    int ownedAfterReturn = TotalOwnedBalls + 1;
                    if (ownedAfterReturn < _config.maxTotalBallsPerSide && _splitGrowthCooldown <= 0f)
                    {
                        toAdd++;
                        _splitGrowthCooldown = GetNextSplitGrowthCooldown(ownedAfterReturn + 1);
                    }
                    UpperQueuedCount = Mathf.Min(_config.maxQueuedBallsPerSide, UpperQueuedCount + toAdd);
                }
                return;
            }

            _splitBurstCooldown = 0.90f;

            // Check whether this split permanently grows SUPPLY (immediate on 1st split hit, then smooth paced cooldown)
            bool grantPermanentGrowth = !wasTemp
                && (TotalOwnedBalls + 1) < _config.maxTotalBallsPerSide
                && _splitGrowthCooldown <= 0f;
            if (grantPermanentGrowth)
            {
                _splitGrowthCooldown = GetNextSplitGrowthCooldown(TotalOwnedBalls + 2);
            }

            // Visually erupt 2 twin balls upward in a symmetric V-fountain cleanly above the SPLIT slot trigger!
            Vector3 hitLocal = transform.InverseTransformPoint(hitWorldPos);
            float clampedX = Mathf.Clamp(hitLocal.x, -0.95f, 0.95f);
            float burstY = PlinkoBoardGenerator.UpperCenterY - PlinkoBoardGenerator.UpperHeight * 0.5f + 0.72f;

            float jitterL = _rng != null ? _rng.NextFloat(-0.35f, 0.35f) : 0f;
            float jitterR = _rng != null ? _rng.NextFloat(-0.35f, 0.35f) : 0f;
            float vy = 5.85f + (_rng != null ? _rng.NextFloat(-0.25f, 0.35f) : 0f);

            Vector2 leftOrigin = transform.TransformPoint(new Vector3(clampedX - 0.16f, burstY, 0f));
            Vector2 rightOrigin = transform.TransformPoint(new Vector3(clampedX + 0.16f, burstY, 0f));

            // Ball #1 (arcs toward SKILL wing; preserves permanent ownership of incoming ball)
            SpawnBallInternal(
                true, leftOrigin, new Vector2(-2.75f * _mirrorX + jitterL, vy),
                isSplitClone: true, isTemporaryBonus: wasTemp, triggerIgnoreDuration: 0.20f, goldenHighlight: false);

            // Ball #2 (radiant golden split twin arcing toward UNIT wing; permanent if growing SUPPLY, else temporary bonus twin!)
            SpawnBallInternal(
                true, rightOrigin, new Vector2(2.75f * _mirrorX + jitterR, vy),
                isSplitClone: true, isTemporaryBonus: !grantPermanentGrowth, triggerIgnoreDuration: 0.20f, goldenHighlight: true);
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
            go.transform.localScale = Vector3.one * startScale;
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
                _side, UpperQueuedCount, LowerQueuedCount, ActiveBallCount, TotalOwnedBalls, _config.maxTotalBallsPerSide));
        }
    }
}
