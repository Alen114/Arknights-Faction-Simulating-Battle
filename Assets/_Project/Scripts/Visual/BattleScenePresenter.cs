using System.Collections.Generic;
using UnityEngine;
using ArknightsPlinko.Battle;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Visual
{
    public sealed class BattleScenePresenter : MonoBehaviour
    {
        private const int BattleBackgroundLayer = 12;
        private const int BattleUnitLayer = 13;
        private const int BattleVfxLayer = 14;

        private const float PurgeWaveOuterRimRatio = 0.94f;

        private static readonly Color BlueTowerColor = new Color(0.16f, 0.80f, 1.00f, 1f);
        private static readonly Color BlueTowerDeepColor = new Color(0.05f, 0.44f, 0.92f, 1f);
        private static readonly Color RedTowerColor = new Color(0.98f, 0.25f, 0.22f, 1f);
        private static readonly Color RedTowerDeepColor = new Color(0.84f, 0.08f, 0.10f, 1f);

        private sealed class UnitViewEntry
        {
            public IUnitVisual Visual;
            public SpriteRenderer HpBg;
            public SpriteRenderer HpFill;
            public SpriteRenderer ShieldFill;
            public UnitActionPhase LastPhase;
            public int LastAttackCycle;
        }

        private struct HitSpark
        {
            public GameObject Obj;
            public SpriteRenderer Renderer;
            public float Elapsed;
            public float Duration;
            public float StartScale;
            public float EndScale;
            public float SpinSpeedDeg;
            public Color BaseColor;
        }

        private sealed class PurgeWaveVisual
        {
            public GameObject PrimaryObj;
            public SpriteRenderer PrimaryRenderer;
            public GameObject EchoObj;
            public SpriteRenderer EchoRenderer;
            public float SpriteWorldSize;
            public float CurrentRadius;
            public float WaveSpeed;
            public float MaxRadius;
        }

        private sealed class ProjectileViewEntry
        {
            public GameObject Root;
            public Transform StarSpinTransform;
        }

        private sealed class GramophoneTowerRig
        {
            public GameObject Root;
            public Transform VisualPivot;
            public SpriteRenderer BodyRenderer;
            public Transform PrimaryHaloSpin;
            public SpriteRenderer PrimaryHaloRenderer;
            public float PrimaryHaloBaseScale;
            public Transform SecondaryHaloSpin;
            public SpriteRenderer SecondaryHaloRenderer;
            public float SecondaryHaloBaseScale;
            public Transform[] EnergyMotes;
            public SpriteRenderer[] EnergyMoteRenderers;
            public float[] EnergyMotePhases;
            public SpriteRenderer HpFillRenderer;
            public Vector3 RestScale;
            public float SpinDirection;
            public float PulseTimer;
            public float HitFlashTimer;
            public bool IsDestroyed;
            public Color CoreColor;
        }

        [Header("原生明日方舟 L-44 留声机防御塔与弹道/清屏特效")]
        [SerializeField] private Sprite leftGramophoneSprite;
        [SerializeField] private Sprite rightGramophoneSprite;
        [SerializeField] private Sprite blueHaloRingSprite;
        [SerializeField] private Sprite redHaloRingSprite;
        [SerializeField] private Sprite bluePurgeWaveSprite;
        [SerializeField] private Sprite redPurgeWaveSprite;
        [SerializeField] private Texture2D fxAttackTrail77Tex;
        [SerializeField] private Sprite fxAttackOrbSprite;
        [SerializeField] private Sprite fxAttackSparkSprite;
        [SerializeField] private Sprite fxAttackHitSprite;

        private static Sprite _sharedWhiteSprite;
        private static Sprite _sharedSparkSprite;
        private static Sprite _sharedOrbSprite;
        private static Material _sharedTrailMaterial;

        private BattleSimulation _sim;
        private MatchEventBus _bus;
        private float _laneOriginX;
        private float _laneBaseY;

        private readonly Dictionary<int, UnitViewEntry> _unitViews = new Dictionary<int, UnitViewEntry>();
        private readonly Dictionary<int, ProjectileViewEntry> _projectileViews = new Dictionary<int, ProjectileViewEntry>();
        private readonly HashSet<int> _seenScratch = new HashSet<int>();
        private readonly List<int> _removeScratch = new List<int>();
        private readonly Stack<GameObject> _sparkPool = new Stack<GameObject>();
        private readonly List<HitSpark> _activeSparks = new List<HitSpark>();
        private readonly List<PurgeWaveVisual> _activePurgeWaves = new List<PurgeWaveVisual>();
        private readonly List<Material> _ownedMaterials = new List<Material>();
        private Material _blueTrailMat;
        private Material _redTrailMat;
        private Material _additiveSpriteMat;
        private GramophoneTowerRig _leftTower;
        private GramophoneTowerRig _rightTower;

        public int ActiveUnitViewCount => _unitViews.Count;
        public int ActiveProjectileViewCount => _projectileViews.Count;

        public void ConfigureGramophoneAssets(
            Sprite leftBody,
            Sprite rightBody,
            Sprite blueHalo,
            Sprite redHalo,
            Sprite bluePurgeWave,
            Sprite redPurgeWave,
            Texture2D attackTrail77,
            Sprite attackOrbSprite,
            Sprite attackSparkSprite,
            Sprite attackHitSprite)
        {
            leftGramophoneSprite = leftBody;
            rightGramophoneSprite = rightBody;
            blueHaloRingSprite = blueHalo;
            redHaloRingSprite = redHalo;
            bluePurgeWaveSprite = bluePurgeWave;
            redPurgeWaveSprite = redPurgeWave;
            fxAttackTrail77Tex = attackTrail77;
            fxAttackOrbSprite = attackOrbSprite;
            fxAttackSparkSprite = attackSparkSprite;
            fxAttackHitSprite = attackHitSprite;
        }

        public void Initialize(
            BattleSimulation sim,
            MatchEventBus bus,
            Color leftColor,
            Color rightColor,
            float laneOriginX = 0f,
            float laneBaseY = 0f)
        {
            ClearAll();
            _sim = sim;
            _bus = bus;
            _laneOriginX = laneOriginX;
            _laneBaseY = laneBaseY;

            if (_bus != null)
            {
                _bus.Subscribe<UnitDamagedEvent>(OnUnitDamaged);
                _bus.Subscribe<UnitHealedEvent>(OnUnitHealed);
                _bus.Subscribe<TowerAttackedEvent>(OnTowerAttacked);
                _bus.Subscribe<BaseDamagedEvent>(OnBaseDamaged);
                _bus.Subscribe<BaseEmergencyPurgeEvent>(OnBaseEmergencyPurge);
            }

            if (_sim != null)
            {
                _blueTrailMat = CreateAdditiveFxMaterial(fxAttackTrail77Tex, new Color(0.50f, 0.88f, 1.00f, 0.90f));
                _redTrailMat = CreateAdditiveFxMaterial(fxAttackTrail77Tex, new Color(1.00f, 0.34f, 0.28f, 0.90f));
                _additiveSpriteMat = CreateAdditiveSpriteMaterial();

                // 左蓝 / 右红 原生明日方舟 L-44「留声机」防御塔（含双层旋转全息光环 + 上升能量微粒）
                _leftTower = BuildGramophoneTower(
                    "LeftGramophone_Blue", _laneOriginX - 0.10f, _laneBaseY - 0.42f,
                    leftGramophoneSprite, blueHaloRingSprite, BlueTowerColor, false);
                _rightTower = BuildGramophoneTower(
                    "RightGramophone_Red", _laneOriginX + _sim.LaneLength + 0.10f, _laneBaseY - 0.42f,
                    rightGramophoneSprite, redHaloRingSprite, RedTowerColor, true);
            }
        }

        public void SyncFromSimulation()
        {
            if (_sim == null) return;

            SyncUnits();
            SyncProjectiles();
            UpdateTowerAnimations(Time.deltaTime);
            UpdatePurgeWaves(Time.deltaTime);
            UpdateHitSparks(Time.deltaTime);
        }

        public void ClearAll()
        {
            if (_bus != null)
            {
                _bus.Unsubscribe<UnitDamagedEvent>(OnUnitDamaged);
                _bus.Unsubscribe<UnitHealedEvent>(OnUnitHealed);
                _bus.Unsubscribe<TowerAttackedEvent>(OnTowerAttacked);
                _bus.Unsubscribe<BaseDamagedEvent>(OnBaseDamaged);
                _bus.Unsubscribe<BaseEmergencyPurgeEvent>(OnBaseEmergencyPurge);
                _bus = null;
            }

            foreach (KeyValuePair<int, UnitViewEntry> kvp in _unitViews)
            {
                if (kvp.Value.Visual != null && kvp.Value.Visual.RootObject != null)
                {
                    SafeDestroy(kvp.Value.Visual.RootObject);
                }
            }
            _unitViews.Clear();

            foreach (KeyValuePair<int, ProjectileViewEntry> kvp in _projectileViews)
            {
                if (kvp.Value != null && kvp.Value.Root != null) SafeDestroy(kvp.Value.Root);
            }
            _projectileViews.Clear();

            for (int i = 0; i < _activeSparks.Count; i++)
            {
                if (_activeSparks[i].Obj != null)
                {
                    _activeSparks[i].Obj.SetActive(false);
                    _sparkPool.Push(_activeSparks[i].Obj);
                }
            }
            _activeSparks.Clear();

            for (int i = 0; i < _activePurgeWaves.Count; i++)
            {
                PurgeWaveVisual w = _activePurgeWaves[i];
                if (w != null)
                {
                    if (w.PrimaryObj != null) SafeDestroy(w.PrimaryObj);
                    if (w.EchoObj != null) SafeDestroy(w.EchoObj);
                }
            }
            _activePurgeWaves.Clear();

            if (_leftTower != null && _leftTower.Root != null)
            {
                SafeDestroy(_leftTower.Root);
            }
            _leftTower = null;

            if (_rightTower != null && _rightTower.Root != null)
            {
                SafeDestroy(_rightTower.Root);
            }
            _rightTower = null;

            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                if (_ownedMaterials[i] != null) SafeDestroy(_ownedMaterials[i]);
            }
            _ownedMaterials.Clear();
            _blueTrailMat = null;
            _redTrailMat = null;
            _additiveSpriteMat = null;

            _sim = null;
        }

        private void OnDestroy()
        {
            ClearAll();
        }

        private void OnUnitDamaged(UnitDamagedEvent evt)
        {
            Color c = evt.ShieldAbsorbed > 0f ? new Color(0.35f, 0.85f, 1f, 0.95f) : new Color(1f, 0.84f, 0.42f, 0.95f);
            Sprite hitSp = fxAttackHitSprite != null ? fxAttackHitSprite : GetSparkSprite();
            SpawnBurstVfx(
                new Vector3(_laneOriginX + evt.X, _laneBaseY + evt.VisualYOffset + 0.78f, 0f),
                hitSp, c, 0.25f, 0.98f, 0.20f, 160f, fxAttackHitSprite != null);
        }

        private void OnUnitHealed(UnitHealedEvent evt)
        {
            Sprite orbSp = fxAttackOrbSprite != null ? fxAttackOrbSprite : GetSparkSprite();
            SpawnBurstVfx(
                new Vector3(_laneOriginX + evt.X, _laneBaseY + evt.VisualYOffset + 0.65f, 0f),
                orbSp, new Color(0.28f, 0.98f, 0.64f, 0.92f), 0.28f, 1.25f, 0.30f, 0f, true);
        }

        private void OnTowerAttacked(TowerAttackedEvent evt)
        {
            GramophoneTowerRig rig = evt.Side == FactionSide.Left ? _leftTower : _rightTower;
            Color c = evt.Side == FactionSide.Left ? BlueTowerColor : RedTowerColor;
            if (rig != null)
            {
                rig.PulseTimer = 0.32f;
            }

            // Gramophone glowing upper acoustic core emission flash
            Vector3 emitterPos = new Vector3(_laneOriginX + evt.TowerX, _laneBaseY + 1.96f, 0f);
            if (fxAttackSparkSprite != null)
            {
                SpawnBurstVfx(emitterPos, fxAttackSparkSprite, Color.Lerp(c, Color.white, 0.42f), 0.38f, 1.90f, 0.24f, 220f, true);
            }
            SpawnBurstVfx(emitterPos, GetSparkSprite(), c, 0.34f, 1.85f, 0.28f, 0f, false);
        }

        private void OnBaseEmergencyPurge(BaseEmergencyPurgeEvent evt)
        {
            bool isLeft = evt.DefendingSide == FactionSide.Left;
            GramophoneTowerRig rig = isLeft ? _leftTower : _rightTower;
            if (rig != null)
            {
                rig.PulseTimer = 0.75f;
            }

            // Physically-synchronized expanding circular shockwave ring radiating from the Gramophone center across the entire screen
            Sprite waveSprite = isLeft ? bluePurgeWaveSprite : redPurgeWaveSprite;
            if (waveSprite == null) waveSprite = GetSparkSprite();

            Vector3 origin = new Vector3(_laneOriginX + evt.OriginX, _laneBaseY + 1.25f, 0f);
            Bounds b = waveSprite.bounds;
            float worldSize = Mathf.Max(0.01f, Mathf.Max(b.size.x, b.size.y));

            GameObject primaryObj = new GameObject("PurgeShockwavePrimary_" + evt.DefendingSide);
            primaryObj.transform.SetParent(transform, false);
            primaryObj.transform.position = origin;
            primaryObj.layer = BattleVfxLayer;
            SpriteRenderer primarySr = primaryObj.AddComponent<SpriteRenderer>();
            primarySr.sprite = waveSprite;
            primarySr.color = Color.white;
            primarySr.sortingOrder = 525;

            GameObject echoObj = new GameObject("PurgeShockwaveEcho_" + evt.DefendingSide);
            echoObj.transform.SetParent(transform, false);
            echoObj.transform.position = origin;
            echoObj.layer = BattleVfxLayer;
            SpriteRenderer echoSr = echoObj.AddComponent<SpriteRenderer>();
            echoSr.sprite = waveSprite;
            echoSr.color = new Color(1f, 1f, 1f, 0.62f);
            echoSr.sortingOrder = 524;

            PurgeWaveVisual visual = new PurgeWaveVisual
            {
                PrimaryObj = primaryObj,
                PrimaryRenderer = primarySr,
                EchoObj = echoObj,
                EchoRenderer = echoSr,
                SpriteWorldSize = worldSize,
                CurrentRadius = 0.35f,
                WaveSpeed = Mathf.Max(1f, evt.WaveSpeed),
                MaxRadius = Mathf.Max(10f, evt.MaxRadius)
            };
            ApplyPurgeWaveVisualScaleAndAlpha(visual);
            _activePurgeWaves.Add(visual);
        }

        private void OnBaseDamaged(BaseDamagedEvent evt)
        {
            GramophoneTowerRig rig = evt.Side == FactionSide.Left ? _leftTower : _rightTower;
            if (rig == null) return;
            rig.HitFlashTimer = 0.18f;
            if (rig.HpFillRenderer != null)
            {
                float ratio = evt.MaxHp > 0f ? Mathf.Clamp01(evt.CurrentHp / evt.MaxHp) : 0f;
                rig.HpFillRenderer.transform.localScale = new Vector3(1.85f * ratio, 0.12f, 1f);
            }
            if (evt.CurrentHp <= 0f)
            {
                rig.IsDestroyed = true;
            }
        }

        private void UpdatePurgeWaves(float dt)
        {
            if (_activePurgeWaves.Count == 0) return;
            for (int i = _activePurgeWaves.Count - 1; i >= 0; i--)
            {
                PurgeWaveVisual w = _activePurgeWaves[i];
                if (w == null || w.PrimaryObj == null)
                {
                    _activePurgeWaves.RemoveAt(i);
                    continue;
                }

                w.CurrentRadius += w.WaveSpeed * dt;
                if (w.CurrentRadius >= w.MaxRadius)
                {
                    if (w.PrimaryObj != null) SafeDestroy(w.PrimaryObj);
                    if (w.EchoObj != null) SafeDestroy(w.EchoObj);
                    _activePurgeWaves.RemoveAt(i);
                    continue;
                }

                ApplyPurgeWaveVisualScaleAndAlpha(w);
            }
        }

        private static void ApplyPurgeWaveVisualScaleAndAlpha(PurgeWaveVisual w)
        {
            // Align sprite's outer rim (r = 0.94) directly to simulation's exact CurrentRadius
            float primaryScale = (w.CurrentRadius * 2f / PurgeWaveOuterRimRatio) / w.SpriteWorldSize;
            float echoScale = primaryScale * 0.84f;

            w.PrimaryObj.transform.localScale = new Vector3(primaryScale, primaryScale, 1f);
            if (w.EchoObj != null)
            {
                w.EchoObj.transform.localScale = new Vector3(echoScale, echoScale, 1f);
            }

            float progress = Mathf.Clamp01(w.CurrentRadius / w.MaxRadius);
            float alpha = progress < 0.82f ? 0.96f : Mathf.Lerp(0.96f, 0f, (progress - 0.82f) / 0.18f);
            w.PrimaryRenderer.color = new Color(1f, 1f, 1f, alpha);
            if (w.EchoRenderer != null)
            {
                w.EchoRenderer.color = new Color(1f, 1f, 1f, alpha * 0.58f);
            }
        }

        private void SpawnBurstVfx(
            Vector3 worldPos,
            Sprite sprite,
            Color color,
            float startScale,
            float endScale,
            float duration,
            float spinDeg,
            bool useAdditive)
        {
            GameObject go = _sparkPool.Count > 0 ? _sparkPool.Pop() : CreateSparkObject();
            go.SetActive(true);
            go.transform.position = worldPos;
            go.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));

            SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
            Sprite resolved = sprite != null ? sprite : GetSparkSprite();
            sr.sprite = resolved;
            sr.color = color;
            if (useAdditive && _additiveSpriteMat != null)
            {
                sr.sharedMaterial = _additiveSpriteMat;
            }
            else if (sr.sharedMaterial == _additiveSpriteMat)
            {
                Material def = GetSharedTrailMaterial();
                if (def != null) sr.sharedMaterial = def;
            }

            Bounds b = resolved.bounds;
            float norm = 1f / Mathf.Max(0.01f, Mathf.Max(b.size.x, b.size.y));
            float s0 = startScale * norm;
            float s1 = endScale * norm;
            go.transform.localScale = Vector3.one * s0;

            _activeSparks.Add(new HitSpark
            {
                Obj = go,
                Renderer = sr,
                Elapsed = 0f,
                Duration = Mathf.Max(0.05f, duration),
                StartScale = s0,
                EndScale = s1,
                SpinSpeedDeg = spinDeg,
                BaseColor = color
            });
        }

        private void UpdateTowerAnimations(float dt)
        {
            TickSingleGramophone(_leftTower, dt);
            TickSingleGramophone(_rightTower, dt);
        }

        private static void TickSingleGramophone(GramophoneTowerRig rig, float dt)
        {
            if (rig == null || rig.VisualPivot == null) return;

            float pulseFrac = 0f;
            if (rig.PulseTimer > 0f)
            {
                rig.PulseTimer = Mathf.Max(0f, rig.PulseTimer - dt);
                pulseFrac = Mathf.Sin(Mathf.Clamp01(rig.PulseTimer / 0.32f) * Mathf.PI);
                rig.VisualPivot.localScale = new Vector3(
                    rig.RestScale.x * (1f + 0.045f * pulseFrac),
                    rig.RestScale.y * (1f + 0.055f * pulseFrac),
                    1f);
            }
            else
            {
                rig.VisualPivot.localScale = rig.RestScale;
            }

            float hitFrac = 0f;
            if (rig.HitFlashTimer > 0f)
            {
                rig.HitFlashTimer = Mathf.Max(0f, rig.HitFlashTimer - dt);
                hitFrac = rig.HitFlashTimer / 0.18f;
            }

            if (rig.BodyRenderer != null)
            {
                Color baseTint = rig.IsDestroyed ? new Color(0.45f, 0.45f, 0.48f, 0.85f) : Color.white;
                rig.BodyRenderer.color = Color.Lerp(baseTint, new Color(1.0f, 0.92f, 0.86f, 1f), hitFrac * 0.55f);
            }

            float spinBoost = 1f + pulseFrac * 1.45f;
            float haloBreath = 1f + Mathf.Sin(Time.time * 3.2f) * 0.03f + pulseFrac * 0.14f;

            if (rig.PrimaryHaloSpin != null)
            {
                if (!rig.IsDestroyed)
                {
                    rig.PrimaryHaloSpin.Rotate(0f, 0f, 118f * rig.SpinDirection * spinBoost * dt);
                }
                rig.PrimaryHaloSpin.localScale = Vector3.one * (rig.PrimaryHaloBaseScale * haloBreath);
                if (rig.PrimaryHaloRenderer != null)
                {
                    rig.PrimaryHaloRenderer.color = new Color(1f, 1f, 1f, rig.IsDestroyed ? 0.12f : (0.90f + pulseFrac * 0.10f));
                }
            }

            if (rig.SecondaryHaloSpin != null)
            {
                if (!rig.IsDestroyed)
                {
                    rig.SecondaryHaloSpin.Rotate(0f, 0f, -82f * rig.SpinDirection * spinBoost * dt);
                }
                rig.SecondaryHaloSpin.localScale = Vector3.one * (rig.SecondaryHaloBaseScale * (1f + pulseFrac * 0.10f));
                if (rig.SecondaryHaloRenderer != null)
                {
                    rig.SecondaryHaloRenderer.color = new Color(1f, 1f, 1f, rig.IsDestroyed ? 0.08f : 0.72f);
                }
            }

            if (rig.EnergyMotes != null && rig.EnergyMoteRenderers != null && rig.EnergyMotePhases != null)
            {
                for (int i = 0; i < rig.EnergyMotes.Length; i++)
                {
                    Transform mote = rig.EnergyMotes[i];
                    SpriteRenderer mr = rig.EnergyMoteRenderers[i];
                    if (mote == null || mr == null) continue;
                    if (rig.IsDestroyed)
                    {
                        mr.enabled = false;
                        continue;
                    }

                    rig.EnergyMotePhases[i] = (rig.EnergyMotePhases[i] + dt * 0.52f) % 1f;
                    float p = rig.EnergyMotePhases[i];
                    float angle = (p * 3.8f + i * 1.05f) * rig.SpinDirection;
                    float rx = 0.78f - p * 0.18f;
                    float mx = Mathf.Cos(angle) * rx;
                    float my = 0.55f + p * 2.45f;
                    mote.localPosition = new Vector3(mx, my, 0f);
                    float a = Mathf.Sin(p * Mathf.PI) * 0.88f;
                    mr.color = new Color(rig.CoreColor.r, rig.CoreColor.g, rig.CoreColor.b, a);
                }
            }
        }

        private void UpdateHitSparks(float dt)
        {
            for (int i = _activeSparks.Count - 1; i >= 0; i--)
            {
                HitSpark s = _activeSparks[i];
                if (s.Obj == null)
                {
                    _activeSparks.RemoveAt(i);
                    continue;
                }

                s.Elapsed += dt;
                float t = s.Elapsed / s.Duration;
                if (t >= 1f)
                {
                    s.Obj.SetActive(false);
                    _sparkPool.Push(s.Obj);
                    _activeSparks.RemoveAt(i);
                    continue;
                }

                float scale = Mathf.Lerp(s.StartScale, s.EndScale, t);
                s.Obj.transform.localScale = Vector3.one * scale;
                if (Mathf.Abs(s.SpinSpeedDeg) > 0.1f)
                {
                    s.Obj.transform.Rotate(0f, 0f, s.SpinSpeedDeg * dt);
                }
                s.Renderer.color = new Color(s.BaseColor.r, s.BaseColor.g, s.BaseColor.b, (1f - t) * s.BaseColor.a);
                _activeSparks[i] = s;
            }
        }

        private GameObject CreateSparkObject()
        {
            GameObject go = new GameObject("HitSpark");
            go.transform.SetParent(transform, false);
            go.layer = BattleVfxLayer;
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = GetSparkSprite();
            sr.sortingOrder = 550;
            return go;
        }

        private void SyncUnits()
        {
            _seenScratch.Clear();
            IReadOnlyList<BattleUnitState> units = _sim.Units;

            for (int i = 0; i < units.Count; i++)
            {
                BattleUnitState u = units[i];
                _seenScratch.Add(u.UnitId);

                if (!_unitViews.TryGetValue(u.UnitId, out UnitViewEntry entry))
                {
                    entry = CreateUnitEntry(u);
                    _unitViews[u.UnitId] = entry;
                }

                entry.Visual.SetWorldPosition(_laneOriginX + u.X, _laneBaseY + u.VisualYOffset);
                bool skillActive = u.Side == FactionSide.Left ? _sim.LeftSkill.IsActive : _sim.RightSkill.IsActive;
                entry.Visual.SetBuffHighlight(u.IsAlive && skillActive);

                if (u.Phase == UnitActionPhase.Dead)
                {
                    if (entry.LastPhase != UnitActionPhase.Dead)
                    {
                        entry.Visual.PlayDie();
                    }
                    entry.LastAttackCycle = u.AttackCycleId;
                }
                else if (u.AttackCycleId != entry.LastAttackCycle)
                {
                    entry.LastAttackCycle = u.AttackCycleId;
                    entry.Visual.PlayAttack(u.Definition.attackInterval);
                }
                else if (u.Phase != entry.LastPhase && u.Phase == UnitActionPhase.Move)
                {
                    entry.Visual.PlayMove();
                }

                entry.LastPhase = u.Phase;
                UpdateUnitBars(entry, u);
            }

            _removeScratch.Clear();
            foreach (int id in _unitViews.Keys)
            {
                if (!_seenScratch.Contains(id)) _removeScratch.Add(id);
            }

            for (int i = 0; i < _removeScratch.Count; i++)
            {
                int id = _removeScratch[i];
                UnitViewEntry entry = _unitViews[id];
                if (entry.Visual != null && entry.Visual.RootObject != null)
                {
                    SafeDestroy(entry.Visual.RootObject);
                }
                _unitViews.Remove(id);
            }
        }

        private void SyncProjectiles()
        {
            _seenScratch.Clear();
            IReadOnlyList<ProjectileState> projectiles = _sim.Projectiles;
            Sprite whiteSprite = GetWhiteSprite();
            Sprite orbSprite = fxAttackOrbSprite != null ? fxAttackOrbSprite : GetOrbSprite();
            float dt = Time.deltaTime;

            for (int i = 0; i < projectiles.Count; i++)
            {
                ProjectileState p = projectiles[i];
                _seenScratch.Add(p.ProjectileId);
                if (!_projectileViews.TryGetValue(p.ProjectileId, out ProjectileViewEntry entry))
                {
                    entry = CreateProjectileView(p, whiteSprite, orbSprite);
                    _projectileViews[p.ProjectileId] = entry;
                }

                float yH = p.IsTowerArtsShot ? (_laneBaseY + 1.96f) : (_laneBaseY + p.VisualYOffset + 0.65f);
                entry.Root.transform.position = new Vector3(_laneOriginX + p.X, yH, 0f);
                if (entry.StarSpinTransform != null)
                {
                    entry.StarSpinTransform.Rotate(0f, 0f, 380f * dt);
                }
            }

            _removeScratch.Clear();
            foreach (int id in _projectileViews.Keys)
            {
                if (!_seenScratch.Contains(id)) _removeScratch.Add(id);
            }

            for (int i = 0; i < _removeScratch.Count; i++)
            {
                int id = _removeScratch[i];
                if (_projectileViews[id] != null && _projectileViews[id].Root != null)
                {
                    SafeDestroy(_projectileViews[id].Root);
                }
                _projectileViews.Remove(id);
            }
        }

        private ProjectileViewEntry CreateProjectileView(ProjectileState p, Sprite whiteSprite, Sprite orbSprite)
        {
            GameObject obj = new GameObject((p.IsTowerArtsShot ? "GramophoneOrb_" : "Projectile_") + p.ProjectileId);
            obj.transform.SetParent(transform, false);
            obj.layer = BattleVfxLayer;

            Transform starSpin = null;

            if (p.IsTowerArtsShot)
            {
                bool isLeft = p.Side == FactionSide.Left;
                Color coreColor = isLeft ? BlueTowerColor : RedTowerColor;
                Color deepColor = isLeft ? BlueTowerDeepColor : RedTowerDeepColor;
                Color trailHead = isLeft ? new Color(0.55f, 0.90f, 1.00f, 1.00f) : new Color(1.00f, 0.56f, 0.56f, 1.00f);
                Color trailTail = isLeft ? new Color(0.00f, 0.38f, 1.00f, 0.00f) : new Color(1.00f, 0.00f, 0.00f, 0.00f);
                Material trailMat = (isLeft ? _blueTrailMat : _redTrailMat) ?? GetSharedTrailMaterial();

                GameObject haloGo = new GameObject("ArtsOrbHalo");
                haloGo.transform.SetParent(obj.transform, false);
                haloGo.layer = BattleVfxLayer;
                SpriteRenderer haloSr = haloGo.AddComponent<SpriteRenderer>();
                haloSr.sprite = orbSprite;
                haloSr.color = new Color(coreColor.r, coreColor.g, coreColor.b, 0.94f);
                if (_additiveSpriteMat != null) haloSr.sharedMaterial = _additiveSpriteMat;
                haloSr.sortingOrder = 490;
                Bounds hb = orbSprite.bounds;
                haloGo.transform.localScale = Vector3.one * (0.94f / Mathf.Max(0.01f, Mathf.Max(hb.size.x, hb.size.y)));

                GameObject starGo = new GameObject("ArtsStarCore");
                starGo.transform.SetParent(obj.transform, false);
                starGo.layer = BattleVfxLayer;
                SpriteRenderer starSr = starGo.AddComponent<SpriteRenderer>();
                Sprite sparkSp = fxAttackSparkSprite != null ? fxAttackSparkSprite : orbSprite;
                starSr.sprite = sparkSp;
                starSr.color = Color.Lerp(coreColor, Color.white, 0.65f);
                if (_additiveSpriteMat != null) starSr.sharedMaterial = _additiveSpriteMat;
                starSr.sortingOrder = 492;
                Bounds sb = sparkSp.bounds;
                starGo.transform.localScale = Vector3.one * (0.78f / Mathf.Max(0.01f, Mathf.Max(sb.size.x, sb.size.y)));
                starSpin = starGo.transform;

                TrailRenderer innerTrail = obj.AddComponent<TrailRenderer>();
                if (trailMat != null) innerTrail.sharedMaterial = trailMat;
                innerTrail.time = 0.16f;
                innerTrail.startWidth = 0.34f;
                innerTrail.endWidth = 0.02f;
                innerTrail.startColor = trailHead;
                innerTrail.endColor = trailTail;
                innerTrail.sortingOrder = 489;

                GameObject outerTrailGo = new GameObject("OuterTrail");
                outerTrailGo.transform.SetParent(obj.transform, false);
                outerTrailGo.layer = BattleVfxLayer;
                TrailRenderer outerTrail = outerTrailGo.AddComponent<TrailRenderer>();
                if (trailMat != null) outerTrail.sharedMaterial = trailMat;
                outerTrail.time = 0.24f;
                outerTrail.startWidth = 0.48f;
                outerTrail.endWidth = 0.04f;
                outerTrail.startColor = new Color(deepColor.r, deepColor.g, deepColor.b, 0.58f);
                outerTrail.endColor = new Color(deepColor.r, deepColor.g, deepColor.b, 0.00f);
                outerTrail.sortingOrder = 488;
            }
            else
            {
                SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
                TrailRenderer trail = obj.AddComponent<TrailRenderer>();
                Material tMat = GetSharedTrailMaterial();
                if (tMat != null) trail.sharedMaterial = tMat;

                Color boltColor = p.Side == FactionSide.Left ? new Color(1.00f, 0.42f, 0.28f) : new Color(1.00f, 0.78f, 0.24f);
                sr.sprite = whiteSprite;
                sr.color = Color.Lerp(boltColor, Color.white, 0.45f);
                sr.sortingOrder = 480;
                obj.transform.localScale = new Vector3(0.58f, 0.11f, 1f);

                trail.time = 0.12f;
                trail.startWidth = 0.14f;
                trail.endWidth = 0.01f;
                trail.startColor = new Color(boltColor.r, boltColor.g, boltColor.b, 0.85f);
                trail.endColor = new Color(boltColor.r, boltColor.g, boltColor.b, 0f);
                trail.sortingOrder = 479;
            }

            return new ProjectileViewEntry
            {
                Root = obj,
                StarSpinTransform = starSpin
            };
        }

        private UnitViewEntry CreateUnitEntry(BattleUnitState u)
        {
            IUnitVisual visual = UnitVisualFactory.CreateVisual(transform, u.Definition, u.Side);
            visual.PlayMove();

            Sprite whiteSprite = GetWhiteSprite();
            Transform root = visual.RootObject.transform;

            bool usesSpine = u.Definition != null
                && u.Definition.spineAnimationMap != null
                && u.Definition.spineAnimationMap.skeletonDataAsset != null;
            bool isBoss = u.Definition != null && u.Definition.archetype == UnitArchetype.Boss;
            float hpBarY = usesSpine
                ? (isBoss ? Mathf.Max(2.38f, 3.7f * u.Definition.visualScale) : Mathf.Max(1.85f, 3.3f * u.Definition.visualScale))
                : 1.45f * u.Definition.visualScale;

            float barWidth = isBoss ? 1.15f : 0.85f;

            GameObject hpBgObj = new GameObject("HpBg");
            hpBgObj.transform.SetParent(root, false);
            hpBgObj.transform.localPosition = new Vector3(0f, hpBarY, 0f);
            hpBgObj.transform.localScale = new Vector3(barWidth + 0.06f, 0.12f, 1f);
            hpBgObj.layer = BattleVfxLayer;
            SpriteRenderer hpBg = hpBgObj.AddComponent<SpriteRenderer>();
            hpBg.sprite = whiteSprite;
            hpBg.color = new Color(0.08f, 0.09f, 0.11f, 0.78f);
            hpBg.sortingOrder = 499;

            GameObject hpBar = new GameObject("HpBar");
            hpBar.transform.SetParent(root, false);
            hpBar.transform.localPosition = new Vector3(0f, hpBarY, 0f);
            hpBar.layer = BattleVfxLayer;
            SpriteRenderer hpFill = hpBar.AddComponent<SpriteRenderer>();
            hpFill.sprite = whiteSprite;
            hpFill.color = u.Side == FactionSide.Left ? new Color(0.32f, 0.85f, 0.42f) : new Color(0.95f, 0.32f, 0.28f);
            hpFill.sortingOrder = 500;

            GameObject shieldBar = new GameObject("ShieldBar");
            shieldBar.transform.SetParent(root, false);
            shieldBar.transform.localPosition = new Vector3(0f, hpBarY + 0.12f, 0f);
            shieldBar.layer = BattleVfxLayer;
            SpriteRenderer shieldFill = shieldBar.AddComponent<SpriteRenderer>();
            shieldFill.sprite = whiteSprite;
            shieldFill.color = new Color(0.28f, 0.80f, 1f);
            shieldFill.sortingOrder = 501;

            return new UnitViewEntry
            {
                Visual = visual,
                HpBg = hpBg,
                HpFill = hpFill,
                ShieldFill = shieldFill,
                LastPhase = UnitActionPhase.Move,
                LastAttackCycle = 0
            };
        }

        private static void UpdateUnitBars(UnitViewEntry entry, BattleUnitState u)
        {
            bool isBoss = u.Definition != null && u.Definition.archetype == UnitArchetype.Boss;
            float barWidth = isBoss ? 1.15f : 0.85f;
            float hpRatio = u.MaxHp > 0f ? Mathf.Clamp01(u.CurrentHp / u.MaxHp) : 0f;
            entry.HpBg.enabled = u.IsAlive;
            entry.HpFill.transform.localScale = new Vector3(barWidth * hpRatio, 0.08f, 1f);
            entry.HpFill.enabled = u.IsAlive;

            float shieldRatio = u.MaxShield > 0f ? Mathf.Clamp01(u.CurrentShield / u.MaxShield) : 0f;
            entry.ShieldFill.transform.localScale = new Vector3(barWidth * shieldRatio, 0.06f, 1f);
            entry.ShieldFill.enabled = u.IsAlive && u.CurrentShield > 0f;
        }

        private GramophoneTowerRig BuildGramophoneTower(
            string markerName,
            float x,
            float y,
            Sprite bodySprite,
            Sprite haloRingSprite,
            Color coreColor,
            bool faceLeft)
        {
            Sprite white = GetWhiteSprite();
            GameObject root = new GameObject(markerName);
            root.transform.SetParent(transform, false);
            root.transform.position = new Vector3(x, y, 0f);
            root.layer = BattleUnitLayer;

            GameObject pivotGo = new GameObject("GramophonePivot");
            pivotGo.transform.SetParent(root.transform, false);
            pivotGo.transform.localPosition = Vector3.zero;
            pivotGo.layer = BattleUnitLayer;

            // Main HD native 3D-rendered L-44 Gramophone sprite (official mesh + Leithanien texture + grounded socket pedestal)
            GameObject bodyGo = new GameObject("L44_Body");
            bodyGo.transform.SetParent(pivotGo.transform, false);
            bodyGo.layer = BattleUnitLayer;
            SpriteRenderer bodySr = bodyGo.AddComponent<SpriteRenderer>();
            if (bodySprite != null)
            {
                bodySr.sprite = bodySprite;
                bodySr.color = Color.white;
                Bounds b = bodySprite.bounds;
                float s = 3.55f / Mathf.Max(0.01f, b.size.y);
                bodyGo.transform.localScale = new Vector3(s, s, 1f);
                bodyGo.transform.localPosition = new Vector3(0f, 1.52f, 0f);
            }
            else
            {
                bodySr.sprite = white;
                bodySr.color = coreColor;
                bodyGo.transform.localScale = new Vector3(1.45f, 2.85f, 1f);
                bodyGo.transform.localPosition = new Vector3(0f, 1.42f, 0f);
            }
            bodySr.sortingOrder = 185;

            // Dual tilted 3D-perspective holographic spinning halo rings around the Gramophone acoustic head
            Sprite resolvedHalo = haloRingSprite != null ? haloRingSprite : GetSparkSprite();
            Bounds hb = resolvedHalo.bounds;
            float haloWorldUnit = Mathf.Max(0.01f, Mathf.Max(hb.size.x, hb.size.y));

            GameObject primaryTilt = new GameObject("HaloPrimaryTilt");
            primaryTilt.transform.SetParent(pivotGo.transform, false);
            primaryTilt.transform.localPosition = new Vector3(0f, 2.38f, 0f);
            primaryTilt.transform.localRotation = Quaternion.Euler(64f, 0f, faceLeft ? 8f : -8f);
            primaryTilt.layer = BattleVfxLayer;

            GameObject primarySpin = new GameObject("HaloPrimarySpin");
            primarySpin.transform.SetParent(primaryTilt.transform, false);
            primarySpin.layer = BattleVfxLayer;
            float primaryScale = 2.25f / haloWorldUnit;
            primarySpin.transform.localScale = Vector3.one * primaryScale;
            SpriteRenderer primarySr = primarySpin.AddComponent<SpriteRenderer>();
            primarySr.sprite = resolvedHalo;
            primarySr.color = haloRingSprite != null ? new Color(1f, 1f, 1f, 0.92f) : coreColor;
            primarySr.sortingOrder = 188;

            GameObject secondaryTilt = new GameObject("HaloSecondaryTilt");
            secondaryTilt.transform.SetParent(pivotGo.transform, false);
            secondaryTilt.transform.localPosition = new Vector3(0f, 2.14f, 0f);
            secondaryTilt.transform.localRotation = Quaternion.Euler(66f, 0f, faceLeft ? -5f : 5f);
            secondaryTilt.layer = BattleVfxLayer;

            GameObject secondarySpin = new GameObject("HaloSecondarySpin");
            secondarySpin.transform.SetParent(secondaryTilt.transform, false);
            secondarySpin.layer = BattleVfxLayer;
            float secondaryScale = 1.68f / haloWorldUnit;
            secondarySpin.transform.localScale = Vector3.one * secondaryScale;
            SpriteRenderer secondarySr = secondarySpin.AddComponent<SpriteRenderer>();
            secondarySr.sprite = resolvedHalo;
            secondarySr.color = haloRingSprite != null ? new Color(1f, 1f, 1f, 0.72f) : coreColor;
            secondarySr.sortingOrder = 186;

            // 6 rising square energy motes (Arknights L-44 iconic ascending blue/red pixel energy dust)
            const int moteCount = 6;
            Transform[] motes = new Transform[moteCount];
            SpriteRenderer[] moteRenderers = new SpriteRenderer[moteCount];
            float[] motePhases = new float[moteCount];
            for (int i = 0; i < moteCount; i++)
            {
                GameObject mGo = new GameObject("EnergyMote_" + i);
                mGo.transform.SetParent(pivotGo.transform, false);
                mGo.transform.localScale = Vector3.one * (0.10f + (i % 2) * 0.03f);
                mGo.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                mGo.layer = BattleVfxLayer;
                SpriteRenderer mSr = mGo.AddComponent<SpriteRenderer>();
                mSr.sprite = white;
                mSr.color = coreColor;
                mSr.sortingOrder = 189;
                motes[i] = mGo.transform;
                moteRenderers[i] = mSr;
                motePhases[i] = (float)i / moteCount;
            }

            // Overhead compact tower HP bar
            GameObject hpBg = new GameObject("TowerHpBg");
            hpBg.transform.SetParent(root.transform, false);
            hpBg.transform.localPosition = new Vector3(0f, 3.52f, 0f);
            hpBg.transform.localScale = new Vector3(1.94f, 0.18f, 1f);
            hpBg.layer = BattleVfxLayer;
            SpriteRenderer hpBgSr = hpBg.AddComponent<SpriteRenderer>();
            hpBgSr.sprite = white;
            hpBgSr.color = new Color(0.07f, 0.09f, 0.12f, 0.88f);
            hpBgSr.sortingOrder = 510;

            GameObject hpFill = new GameObject("TowerHpFill");
            hpFill.transform.SetParent(root.transform, false);
            hpFill.transform.localPosition = new Vector3(0f, 3.52f, 0f);
            hpFill.transform.localScale = new Vector3(1.85f, 0.12f, 1f);
            hpFill.layer = BattleVfxLayer;
            SpriteRenderer hpFillSr = hpFill.AddComponent<SpriteRenderer>();
            hpFillSr.sprite = white;
            hpFillSr.color = coreColor;
            hpFillSr.sortingOrder = 511;

            return new GramophoneTowerRig
            {
                Root = root,
                VisualPivot = pivotGo.transform,
                BodyRenderer = bodySr,
                PrimaryHaloSpin = primarySpin.transform,
                PrimaryHaloRenderer = primarySr,
                PrimaryHaloBaseScale = primaryScale,
                SecondaryHaloSpin = secondarySpin.transform,
                SecondaryHaloRenderer = secondarySr,
                SecondaryHaloBaseScale = secondaryScale,
                EnergyMotes = motes,
                EnergyMoteRenderers = moteRenderers,
                EnergyMotePhases = motePhases,
                HpFillRenderer = hpFillSr,
                RestScale = Vector3.one,
                SpinDirection = faceLeft ? -1f : 1f,
                CoreColor = coreColor
            };
        }

        private Material CreateAdditiveFxMaterial(Texture2D tex, Color tintColor)
        {
            Shader shader = Shader.Find("Legacy Shaders/Particles/Additive")
                ?? Shader.Find("Particles/Additive")
                ?? Shader.Find("Mobile/Particles/Additive")
                ?? Shader.Find("Sprites/Default");
            if (shader == null) return null;

            Material mat = new Material(shader);
            mat.name = "MT_GramophoneFx_Runtime";
            if (tex != null) mat.mainTexture = tex;
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", new Color(tintColor.r * 0.62f, tintColor.g * 0.62f, tintColor.b * 0.62f, tintColor.a));
            else if (mat.HasProperty("_Color")) mat.SetColor("_Color", tintColor);
            _ownedMaterials.Add(mat);
            return mat;
        }

        private Material CreateAdditiveSpriteMaterial()
        {
            Shader shader = Shader.Find("Legacy Shaders/Particles/Additive")
                ?? Shader.Find("Particles/Additive")
                ?? Shader.Find("Mobile/Particles/Additive")
                ?? Shader.Find("Sprites/Default");
            if (shader == null) return null;

            Material mat = new Material(shader);
            mat.name = "MT_GramophoneAdditiveSprite_Runtime";
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            else if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            _ownedMaterials.Add(mat);
            return mat;
        }

        private static void SafeDestroy(Object target)
        {
            if (target == null) return;
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
        }

        private static Sprite GetWhiteSprite()
        {
            if (_sharedWhiteSprite != null) return _sharedWhiteSprite;

            Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            Color[] cols = new Color[16];
            for (int i = 0; i < 16; i++) cols[i] = Color.white;
            tex.SetPixels(cols);
            tex.Apply();
            _sharedWhiteSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
            return _sharedWhiteSprite;
        }

        private static Sprite GetSparkSprite()
        {
            if (_sharedSparkSprite != null) return _sharedSparkSprite;

            const int size = 48;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - r) / r;
                    float dy = (y + 0.5f - r) / r;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float ring = Mathf.Clamp01(1f - Mathf.Abs(dist - 0.72f) * 5.2f);
                    float core = Mathf.Clamp01(1f - dist * 2.8f) * 0.6f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Max(ring, core))));
                }
            }
            tex.Apply();
            _sharedSparkSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            return _sharedSparkSprite;
        }

        private static Sprite GetOrbSprite()
        {
            if (_sharedOrbSprite != null) return _sharedOrbSprite;

            const int size = 48;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - r) / r;
                    float dy = (y + 0.5f - r) / r;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = dist < 0.45f ? 1f : (dist < 1f ? Mathf.Exp(-3.4f * ((dist - 0.45f) / 0.55f) * ((dist - 0.45f) / 0.55f)) : 0f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            _sharedOrbSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            return _sharedOrbSprite;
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
    }
}
