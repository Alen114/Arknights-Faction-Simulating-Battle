using System.Collections.Generic;
using UnityEngine;
using ArknightsPlinko.Battle;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;
using ArknightsPlinko.Plinko;
using ArknightsPlinko.Visual;

namespace ArknightsPlinko.UI
{
    public sealed class MatchController : MonoBehaviour
    {
        [SerializeField] private MatchSetupSO defaultMatchSetup;
        [SerializeField] private FactionPlinkoRig leftPlinkoRig;
        [SerializeField] private FactionPlinkoRig rightPlinkoRig;
        [SerializeField] private BattleScenePresenter battlePresenter;
        [SerializeField] private Camera battleCamera;
        [SerializeField] private FrontlineCameraController cameraController;
        [SerializeField] private TacticalMapUI tacticalMap;
        [SerializeField] private FloatingDamageTextPool damagePopups;
        [SerializeField] private MatchHudController hudController;
        [SerializeField] private float battleLaneOriginX = 0f;
        [SerializeField] private float battleLaneBaseY = -12f;

        [SerializeField, Range(0f, 1f)] private float sfxVolume = 0.8f;
        private BattleAudio _audio;
        private float _stageSize;
        private Color _leftAccent, _rightAccent;
        private MatchSetupSO _activeSetup;
        private RuntimeRoster _roster;
        private MatchTuning _tuning;
        public MatchTuning Tuning => _roster == null ? null : _tuning ?? (_tuning = new MatchTuning(this, _roster.Setup));
        public int CurrentSeed { get; private set; }
        public float CurrentSpeed => _timeScale?.CurrentScale ?? 1f;
        public MatchSetupSO PlayingSetup => _roster?.Setup ?? _activeSetup;
        private MatchSetupSO _ownedRuntimeSetup;
        private MatchEventBus _bus;
        private TimeScaleController _timeScale;
        private DeterministicRng _rng;

        public MatchPhase Phase { get; private set; } = MatchPhase.Setup;
        public BattleSimulation Simulation { get; private set; }
        public MatchEventBus EventBus => _bus;
        public MatchSetupSO ActiveSetup => _activeSetup;
        public MatchSetupSO DefaultSetup => defaultMatchSetup;
        public event System.Action<MatchSetupSO> MatchStarted;

        public void ConfigureReferences(
            MatchSetupSO setup, FactionPlinkoRig leftRig, FactionPlinkoRig rightRig,
            BattleScenePresenter presenter, Camera bCam, FrontlineCameraController camCtrl,
            TacticalMapUI mapUi, FloatingDamageTextPool popups, MatchHudController hud)
        {
            defaultMatchSetup = setup;
            leftPlinkoRig = leftRig;
            rightPlinkoRig = rightRig;
            battlePresenter = presenter;
            battleCamera = bCam;
            cameraController = camCtrl;
            tacticalMap = mapUi;
            damagePopups = popups;
            hudController = hud;
        }

        private void Start()
        {
            if (Phase == MatchPhase.Setup && defaultMatchSetup != null)
            {
                StartMatch(defaultMatchSetup);
            }
        }

        private void OnDestroy()
        {
            CleanupCurrentMatch();
            TimeScaleController.ResetGlobalTime();
        }

        public bool StartMatch(MatchSetupSO setup)
        {
            bool reusingOwned = setup != null && setup == _ownedRuntimeSetup;
            return StartMatchInternal(setup, reusingOwned);
        }

        public void RestartMatch() => Replay(false);

        public void Replay(bool sameSeed)
        {
            MatchSetupSO target = _activeSetup != null ? _activeSetup : defaultMatchSetup;
            if (target != null)
            {
                StartMatchInternal(target, target == _ownedRuntimeSetup, _roster != null, sameSeed ? (int?)CurrentSeed : null);
            }
        }

        internal void ApplyTuning(MatchSetupSO previous)
        {
            Simulation.ApplyLiveTuning(previous);
            if (hudController != null) hudController.RefreshTowers(Simulation);
            if (leftPlinkoRig != null) leftPlinkoRig.ApplyLiveTuning(previous.leftFaction);
            if (rightPlinkoRig != null) rightPlinkoRig.ApplyLiveTuning(previous.rightFaction);
            if (battlePresenter != null) battlePresenter.SyncFromSimulation(0f);
        }

        public void SelectFactionAndRestart(FactionSide side, FactionDefinitionSO faction)
        {
            MatchSetupSO baseSetup = _activeSetup != null ? _activeSetup : defaultMatchSetup;
            if (baseSetup == null || faction == null) return;

            MatchSetupSO runtimeSetup = ScriptableObject.Instantiate(baseSetup);
            if (side == FactionSide.Left) runtimeSetup.leftFaction = faction;
            else runtimeSetup.rightFaction = faction;

            StartMatchInternal(runtimeSetup, true);
        }

        public void SetTimeScale(float scale)
        {
            if (_timeScale != null)
            {
                float previous = _timeScale.CurrentScale;
                _timeScale.SetScale(scale);
                if (previous != _timeScale.CurrentScale) _audio?.OnSpeedChanged(_timeScale.CurrentScale);
            }
        }

        public void ManualSpawnUnit(FactionSide side, int slotIndex)
        {
            if (Phase != MatchPhase.Running || Simulation == null || _activeSetup == null) return;
            FactionDefinitionSO faction = side == FactionSide.Left ? PlayingSetup.leftFaction : PlayingSetup.rightFaction;
            if (faction == null || faction.roster == null || slotIndex < 0 || slotIndex >= faction.roster.Length) return;
            Simulation.EnqueueSpawn(side, faction.roster[slotIndex]);
        }

        public void CleanupMatch()
        {
            CleanupCurrentMatch(false);
            Phase = MatchPhase.Setup;
        }

        private bool StartMatchInternal(MatchSetupSO setup, bool takeOwnership, bool keepRoster = false, int? replaySeed = null)
        {
            bool preserveOwned = setup != null && setup == _ownedRuntimeSetup;

            if (!MatchValidator.Validate(setup, out List<string> errors))
            {
                Debug.LogError("[MatchController] 配置校验失败，已阻断启动：\n- " + string.Join("\n- ", errors));
                if (takeOwnership && setup != null && setup != _ownedRuntimeSetup)
                {
                    SafeDestroyObject(setup);
                }
                return false;
            }

            // Reject an invalid preset before tearing down the current recording.
            CleanupCurrentMatch(preserveOwned, keepRoster);
            Phase = MatchPhase.Setup;

            if (takeOwnership)
            {
                _ownedRuntimeSetup = setup;
            }

            _activeSetup = setup;
            if (!keepRoster) _roster = new RuntimeRoster(setup);
            setup = _roster.Setup;
            _bus = new MatchEventBus();
            _timeScale = new TimeScaleController();
            _timeScale.Reset();

            int seed = CurrentSeed = replaySeed ?? (setup.useFixedSeed ? setup.randomSeed : System.Environment.TickCount);
            _rng = new DeterministicRng(seed);

            if (hudController != null)
            {
                hudController.Bind(setup, _bus);
            }

            Simulation = new BattleSimulation(setup, _bus, _rng);
            Simulation.CustomWindupResolver = UnitVisualFactory.ResolveWindupSeconds;
            _leftAccent = MatchHudController.Accent(setup.leftFaction);
            _rightAccent = MatchHudController.Accent(setup.rightFaction);
            if (Application.isPlaying)
            {
                if (_audio == null) _audio = new BattleAudio(transform);
                _audio.Bind(_bus, sfxVolume, Simulation.SingleLine, setup);
            }

            _bus.Subscribe<UnitDamagedEvent>(OnUnitDamaged);
            _bus.Subscribe<UnitHealedEvent>(OnUnitHealed);
            _bus.Subscribe<MatchEndedEvent>(OnMatchEnded);

            System.Func<FactionSide, bool> bossGate = null;
            if (setup.secondBossUnlockAtSeconds > 0f) bossGate = Simulation.CanDeployBoss;
            if (leftPlinkoRig != null)
            {
                leftPlinkoRig.Initialize(FactionSide.Left, setup.leftFaction, setup.plinkoConfig, _bus,
                    new DeterministicRng(seed + 101), bossGate, setup.minimumUpperFireInterval);
                leftPlinkoRig.SetRunning(true);
            }
            if (rightPlinkoRig != null)
            {
                rightPlinkoRig.Initialize(FactionSide.Right, setup.rightFaction, setup.plinkoConfig, _bus,
                    new DeterministicRng(seed + 202), bossGate, setup.minimumUpperFireInterval);
                rightPlinkoRig.SetRunning(true);
            }

            if (battlePresenter != null)
            {
                battlePresenter.Initialize(Simulation, _bus, _leftAccent, _rightAccent, battleLaneOriginX, battleLaneBaseY);
                battlePresenter.BroadcastCamera = battleCamera;
            }
            if (damagePopups != null) damagePopups.SetCamera(battleCamera, Simulation.SingleLine && battlePresenter != null, Simulation.HasEpisodeThreeFactions);
            if (cameraController != null)
            {
                if (battleCamera != null)
                {
                    if (_stageSize <= 0) _stageSize = battleCamera.orthographicSize;
                    battleCamera.orthographicSize = _stageSize;
                }
                BroadcastStage.Install(battleCamera, battleLaneOriginX, battleLaneBaseY, setup.laneLength);
                if (Simulation.SingleLine && battleCamera != null)
                {
                    // Keep the top of the backdrop fixed, and give the ground line less empty floor.
                    battleCamera.orthographicSize = _stageSize * .94f;
                    var position = battleCamera.transform.position;
                    position.y = battleLaneBaseY + 1.98f + _stageSize * .06f;
                    battleCamera.transform.position = position;
                }
                cameraController.Configure(battleCamera, setup.laneLength, battleLaneOriginX);
            }
            if (tacticalMap != null)
            {
                tacticalMap.Initialize(setup.leftFaction.themeColor, setup.rightFaction.themeColor);
            }
            if (hudController != null)
                hudController.PrepareTowerFeeds(Simulation, battleCamera, battleLaneOriginX, battleLaneBaseY);

            if (hudController != null) hudController.RefreshTowers(Simulation);
            Phase = MatchPhase.Running;
            if (keepRoster && _tuning != null && _tuning.Changed)
            {
                if (leftPlinkoRig != null) leftPlinkoRig.ApplyLiveTuning(_activeSetup.leftFaction);
                if (rightPlinkoRig != null) rightPlinkoRig.ApplyLiveTuning(_activeSetup.rightFaction);
            }
            MatchStarted?.Invoke(_activeSetup);
            return true;
        }

        private void FixedUpdate()
        {
            if (Phase != MatchPhase.Running || Simulation == null) return;
            Simulation.Tick(Time.fixedDeltaTime);
            if (hudController != null) hudController.ObserveTowerEntries(Simulation);
        }

        private void LateUpdate()
        {
            if (Simulation == null) return;
            _audio?.UpdateMix(sfxVolume);
            if (hudController != null && leftPlinkoRig != null) hudController.SetClock(Mathf.FloorToInt(leftPlinkoRig.ElapsedSeconds));
            if (battlePresenter != null) battlePresenter.SyncFromSimulation();
            if (cameraController != null)
            {
                // In offline capture, time between rendered frames on the host can be
                // far shorter (or longer) than one frame of the resulting recording.
                float dt = Simulation.SingleLine && !cameraController.IsManualOverride && Time.captureDeltaTime > 0
                    ? Time.captureDeltaTime : Time.unscaledDeltaTime;
                cameraController.UpdateTracking(Simulation.Units, dt);
            }
            if (Simulation.SingleLine && battlePresenter != null && damagePopups != null)
                damagePopups.PlaceAboveMeters(battlePresenter.CombatTextObstacles);
            if (tacticalMap != null) tacticalMap.Refresh(Simulation, battleCamera, battleLaneOriginX);
            if (hudController != null) hudController.RefreshTowerFeeds(Simulation);
        }

        private Vector3 CombatTextPosition(int id, float x, float offset, bool fromVictim = false)
        {
            var feet = new Vector3(battleLaneOriginX + x, battleLaneBaseY + offset, 0f);
            if (battlePresenter == null) return feet + Vector3.up * (fromVictim ? .86f : 2.16f);
            if (fromVictim) return feet + (Vector3)battlePresenter.DamageTextOffset(id);
            return feet + new Vector3(battlePresenter.UnitDisplayShift(id), battlePresenter.CombatTextHeight(id));
        }

        private void OnUnitDamaged(UnitDamagedEvent evt)
        {
            if (damagePopups != null)
            {
                bool singleLine = Simulation.SingleLine;
                bool purge = evt.HitKind == HitEffectKind.TowerPurge;
                if (singleLine && (purge || evt.DamageDealt == 1f))
                {
                    // Ember and relic contacts cost one durability. A tower sweep already shows the
                    // whole line falling, so reserve its numbers for the key actors.
                    var units = Simulation.Units;
                    for (int i = 0; i < units.Count; i++)
                    {
                        var victim = units[i];
                        if (victim.UnitId != evt.UnitId) continue;
                        if (victim.IsEmber || victim.IsRelic ||
                            (purge && !victim.IsCleaner && victim.Definition.archetype != UnitArchetype.Boss)) return;
                        break;
                    }
                }
                damagePopups.Spawn(
                    CombatTextPosition(evt.UnitId, evt.X, evt.VisualYOffset, Simulation.HasEpisodeThreeFactions),
                    evt.DamageDealt,
                    evt.SourceSide == FactionSide.Left ? _leftAccent : _rightAccent,
                    subdued: singleLine && IsRoutineHit(evt),
                    wrapCrowdedHits: singleLine);
            }
        }

        private bool IsRoutineHit(UnitDamagedEvent hit)
        {
            if (hit.HitKind == HitEffectKind.TowerArts || hit.HitKind == HitEffectKind.ScorchTick) return true;
            // A Boss follow-up can deal less than 90, and tower purges have no attacker ID.
            if (string.IsNullOrEmpty(hit.SourceDefinitionId)) return false;
            if (hit.HitKind != HitEffectKind.MeleeSlash && hit.HitKind != HitEffectKind.HeavySlam &&
                hit.HitKind != HitEffectKind.ArrowPierce && hit.HitKind != HitEffectKind.ArtsBurst)
                return false;

            var faction = hit.SourceSide == FactionSide.Left ? _activeSetup.leftFaction : _activeSetup.rightFaction;
            foreach (var unit in faction.roster)
                if (unit.unitId == hit.SourceDefinitionId)
                    return unit.tier < 4 && unit.archetype != UnitArchetype.Boss;
            return false;
        }

        private void OnUnitHealed(UnitHealedEvent evt)
        {
            if (damagePopups != null)
            {
                damagePopups.SpawnHeal(
                    CombatTextPosition(evt.UnitId, evt.X, evt.VisualYOffset),
                    evt.HealAmount);
            }
        }

        private void OnMatchEnded(MatchEndedEvent evt)
        {
            Phase = MatchPhase.Ended;
            if (leftPlinkoRig != null) leftPlinkoRig.SetRunning(false);
            if (rightPlinkoRig != null) rightPlinkoRig.SetRunning(false);
        }

        private void CleanupCurrentMatch(bool preserveOwnedSetup = false, bool keepRoster = false)
        {
            _audio?.Stop();
            if (hudController != null) hudController.Unbind();
            if (damagePopups != null) damagePopups.ClearAll();
            if (tacticalMap != null) tacticalMap.Clear();
            if (battlePresenter != null) battlePresenter.ClearAll();
            if (leftPlinkoRig != null) leftPlinkoRig.SetRunning(false);
            if (rightPlinkoRig != null) rightPlinkoRig.SetRunning(false);

            if (_bus != null)
            {
                _bus.Unsubscribe<UnitDamagedEvent>(OnUnitDamaged);
                _bus.Unsubscribe<UnitHealedEvent>(OnUnitHealed);
                _bus.Unsubscribe<MatchEndedEvent>(OnMatchEnded);
                _bus.Clear();
                _bus = null;
            }

            if (Simulation != null)
            {
                Simulation.Dispose();
                Simulation = null;
            }

            if (!keepRoster)
            {
                _roster?.Dispose();
                _roster = null;
                _tuning = null;
            }
            if (!preserveOwnedSetup && _ownedRuntimeSetup != null)
            {
                if (_activeSetup == _ownedRuntimeSetup)
                {
                    _activeSetup = null;
                }
                SafeDestroyObject(_ownedRuntimeSetup);
                _ownedRuntimeSetup = null;
            }
        }

        private static void SafeDestroyObject(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
