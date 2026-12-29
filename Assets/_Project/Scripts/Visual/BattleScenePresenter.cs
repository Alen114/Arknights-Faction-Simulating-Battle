using System.Collections.Generic;
using UnityEngine;
using ArknightsPlinko.Battle;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Visual
{
    public sealed partial class BattleScenePresenter : MonoBehaviour
    {
        private const int BattleBackgroundLayer = 12;
        private const int BattleUnitLayer = 13;
        private const int BattleVfxLayer = 14;

        private const float PurgeWaveOuterRimRatio = 0.94f;
        private const float DeathDarkenDuration = 0.24f;
        private const float DeathDissolveDuration = 0.68f;

        private static readonly Color BlueTowerColor = new Color(0.16f, 0.80f, 1.00f, 1f);
        private static readonly Color BlueTowerDeepColor = new Color(0.05f, 0.44f, 0.92f, 1f);
        private static readonly Color RedTowerColor = new Color(0.98f, 0.25f, 0.22f, 1f);
        private static readonly Color RedTowerDeepColor = new Color(0.84f, 0.08f, 0.10f, 1f);

        private Color _leftHpColor;
        private Color _rightHpColor;
        private static readonly Color HpTrailColor = new Color32(237, 239, 238, 225);
        private static readonly Color ShieldBarColor = new Color(0.32f, 0.84f, 1.00f, 1f);
        private static readonly Color BarFrameColor = new Color32(48, 53, 57, 100);
        private static readonly Color BarWellColor = new Color32(59, 64, 68, 226);

        private sealed class UnitViewEntry
        {
            public IUnitVisual Visual;
            public SpriteRenderer GroundShadow;
            public Vector3 GroundShadowBaseScale;
            public SpriteRenderer HpFrame;
            public SpriteRenderer HpWell;
            public SpriteRenderer HpTrail;
            public SpriteRenderer HpFill;
            public SpriteRenderer ShieldFill;
            public GameObject SealFx, TerrorFx, AuraFx, BuffFx, BurnFx, OfferingTrail;
            public SpriteRenderer Gauge;
            public bool Ember, EmberRising, NativeExit;
            public int LeaderExitDirection;
            public int WolfSwipeCycle = -1;
            public int WolfFollowCycle = -1;
            public Transform MenaceRipple;
            public float MenaceAge;
            public GameObject LeftPawFx, RightPawFx, ForearmFx, ChestFx, MenaceFx;
            public int ReleaseCycle = -1;
            public GameObject EyeFx, TailFx, WaistFx, WeaponFx, SpearFx, FingerFx, FingerGlowFx;
            public GameObject[] BrokenBlades;
            public int HalberdSwingCycle = -1;
            public bool HalberdPowered;
            public GameObject HalberdArc;
            public GameObject LampConcealFx;
            public Renderer LampSmoke;
            public GameObject RelicGlow, Passenger, Evolution, EvolutionMark, SeaVeil, Numb;
            public bool EvolutionCast;
            public SpriteRenderer NeuralLight;
            public int LastLinkLossFrame = -1;
            public float Metamorphosis = -1f;
            public bool Relic;
            public int Empowerment;
            public SpriteRenderer Fracture;
            public SpriteRenderer Bind;
            public SpriteRenderer Veil;
            public GameObject PrimaryFx, SecondaryFx, BindFx, StunFx, CastTrail, StealthFx, SponsorFx, InvincibleFx;
            public bool BladeSeen, SecondForm;
            public int ReviveStep;
            public bool WasEnraged;
            public int ReturnedBlades;
            public bool Hovering;
            public float BarWidth;
            public float BarHeight;
            public float BarY, RestBarY;
            public float DisplayTrailRatio = 1f;
            public float TrailHoldTimer;
            public float LastHpRatio = 1f;
            public UnitActionPhase LastPhase;
            public int LastAttackCycle;
            public bool IsDying;
            public bool ShardsSpawned;
            public bool DeathComplete;
            public float DeathElapsed;
            public float DieClipDuration;
            public bool IsBoss;
            public float VisualScale, AttachmentScale = 1f;
            public float LastSimX, DisplayShift, DamageAnchorY;
            public float ScorchSize;
            public Vector3 LastWorldPos;
        }

        private struct HitSpark
        {
            public GameObject Obj;
            public SpriteRenderer Renderer;
            public Vector3 Pos;
            public Vector2 Vel;
            public float Drag;
            public float Elapsed;
            public float Duration;
            public float StartScale;
            public float EndScale;
            public float ScaleYSign;
            public Sprite[] Frames;
            public float FadeDelayRatio;
            public float SpinSpeedDeg;
            public Color BaseColor;
        }

        private struct DeathShardParticle
        {
            public GameObject Obj;
            public SpriteRenderer Renderer;
            public Vector3 Pos;
            public Vector2 Vel;
            public float Elapsed;
            public float Duration;
            public float StartScale;
            public float SpinDeg;
            public float SwayPhase;
            public float SwayAmp;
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
            public Transform VisualTransform;
            public Transform StarSpinTransform;
            public bool FollowsFlightAngle;
            public Vector3 BowOffset;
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
            public SpriteRenderer HpFrameRenderer;
            public SpriteRenderer HpTrailRenderer;
            public SpriteRenderer HpFillRenderer;
            public GameObject PurgeNotchObj;
            public float HpBarWidth;
            public float CurrentHpRatio;
            public float TrailHpRatio;
            public float TrailHoldTimer;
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

        [Header("原生明日方舟战斗质感素材（阴影 / 死亡消散碎片 / 弩矢 / Boss菱标）")]
        [SerializeField] private Sprite unitGroundShadowSprite;
        [SerializeField] private Sprite deathShardSprite;
        [SerializeField] private Texture2D deathDissolveNoiseTex;
        [SerializeField] private Shader spineDeathDissolveShader;
        [SerializeField] private Sprite crossbowBoltSprite;
        [SerializeField] private Sprite fractureIcon;

        [Header("原生明日方舟实体弹丸 / 拖尾 / 打击命中特效")]
        [SerializeField] private Sprite classicArrowSprite;
        [SerializeField] private Sprite tacticalArrowSprite;
        [SerializeField] private Sprite mortarShellSprite;
        [SerializeField] private Texture2D fxTrailSmoothTex;
        [SerializeField] private Texture2D fxTrailMortarTex;
        [SerializeField] private Texture2D fxTrailArtsTex;
        [SerializeField] private Sprite fxHitMeleeSlashSprite;
        [SerializeField] private Sprite fxHitPhysicalBurstSprite;
        [SerializeField] private Sprite fxHitArrowStarSprite;
        [SerializeField] private Sprite fxHitShockRingSprite;
        [SerializeField] private Sprite fxHitBlastSparkSprite;
        [SerializeField] private Sprite fxHitBlastSmokeSprite;

        private static Sprite _sharedWhiteSprite;
        private static Sprite _sharedSparkSprite;
        private static Sprite _sharedOrbSprite;
        private static Sprite _sharedFallbackShadowSprite;
        private static Material _sharedTrailMaterial;

        private BattleSimulation _sim;
        private MatchEventBus _bus;
        private float _laneOriginX;
        private float _laneBaseY;

        private readonly Dictionary<int, UnitViewEntry> _unitViews = new Dictionary<int, UnitViewEntry>();
        private readonly List<Rect> _barBounds = new List<Rect>();
        public IReadOnlyList<Rect> CombatTextObstacles => _barBounds;
        private readonly List<UnitViewEntry> _dyingGhosts = new List<UnitViewEntry>();
        private readonly Dictionary<int, ProjectileViewEntry> _projectileViews = new Dictionary<int, ProjectileViewEntry>();
        private readonly HashSet<int> _seenScratch = new HashSet<int>();
        private readonly List<int> _removeScratch = new List<int>();
        private readonly Stack<GameObject> _sparkPool = new Stack<GameObject>();
        private readonly List<HitSpark> _activeSparks = new List<HitSpark>();
        private readonly Stack<GameObject> _shardPool = new Stack<GameObject>();
        private readonly List<DeathShardParticle> _activeShards = new List<DeathShardParticle>();
        private readonly List<PurgeWaveVisual> _activePurgeWaves = new List<PurgeWaveVisual>();
        private readonly List<Material> _ownedMaterials = new List<Material>();
        private Material _blueTrailMat;
        private Material _redTrailMat;
        private Material _arrowTrailMat;
        private Material _mortarSmokeTrailMat;
        private Material _mortarFlameTrailMat;
        private Material _artsUnitTrailMat;
        private Material _additiveSpriteMat;
        private GramophoneTowerRig _leftTower;
        private GramophoneTowerRig _rightTower;

        public int ActiveUnitViewCount => _unitViews.Count;
        public int ActiveProjectileViewCount => _projectileViews.Count;
        public int ActiveDyingGhostCount => _dyingGhosts.Count;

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

        public void ConfigureBattlePolishAssets(
            Sprite groundShadow,
            Sprite deathShard,
            Texture2D dissolveNoise,
            Shader deathShader,
            Sprite rangedBolt)
        {
            unitGroundShadowSprite = groundShadow;
            deathShardSprite = deathShard;
            deathDissolveNoiseTex = dissolveNoise;
            spineDeathDissolveShader = deathShader;
            crossbowBoltSprite = rangedBolt;
        }

        public void ConfigureBallisticsAndHitAssets(
            Sprite classicArrow,
            Sprite tacticalArrow,
            Sprite mortarShell,
            Texture2D trailSmooth,
            Texture2D trailMortar,
            Texture2D trailArts,
            Sprite meleeSlash,
            Sprite physicalBurst,
            Sprite arrowStar,
            Sprite shockRing,
            Sprite blastSpark,
            Sprite blastSmoke)
        {
            classicArrowSprite = classicArrow;
            tacticalArrowSprite = tacticalArrow;
            mortarShellSprite = mortarShell;
            fxTrailSmoothTex = trailSmooth;
            fxTrailMortarTex = trailMortar;
            fxTrailArtsTex = trailArts;
            fxHitMeleeSlashSprite = meleeSlash;
            fxHitPhysicalBurstSprite = physicalBurst;
            fxHitArrowStarSprite = arrowStar;
            fxHitShockRingSprite = shockRing;
            fxHitBlastSparkSprite = blastSpark;
            fxHitBlastSmokeSprite = blastSmoke;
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
            _leftHpColor = leftColor;
            _rightHpColor = rightColor;

            UnitVisualFactory.ConfigureDeathDissolveResources(
                spineDeathDissolveShader ?? Shader.Find("Arknights/SpineDeathDissolve"),
                deathDissolveNoiseTex);

            if (_bus != null)
            {
                if (_sim != null && _sim.IsTerraMatch) _bus.Subscribe<TerraEvent>(OnTerraEvent);
                if (_sim != null && _sim.HasEpisodeThreeFactions) _bus.Subscribe<EpisodeThreeEvent>(OnEpisodeThreeEvent);
                _bus.Subscribe<UnitDamagedEvent>(OnUnitDamaged);
                _bus.Subscribe<UnitHealedEvent>(OnUnitHealed);
                _bus.Subscribe<TowerAttackedEvent>(OnTowerAttacked);
                _bus.Subscribe<BaseDamagedEvent>(OnBaseDamaged);
                _bus.Subscribe<BaseEmergencyPurgeEvent>(OnBaseEmergencyPurge);
                _bus.Subscribe<ProjectileDetonatedEvent>(OnProjectileDetonated);
            }

            if (_sim != null)
            {
                _blueTrailMat = CreateAdditiveFxMaterial(fxAttackTrail77Tex, new Color(0.50f, 0.88f, 1.00f, 0.90f));
                _redTrailMat = CreateAdditiveFxMaterial(fxAttackTrail77Tex, new Color(1.00f, 0.34f, 0.28f, 0.90f));
                _arrowTrailMat = CreateAlphaTrailMaterial(fxTrailSmoothTex);
                _mortarSmokeTrailMat = CreateAlphaTrailMaterial(fxTrailMortarTex != null ? fxTrailMortarTex : fxTrailSmoothTex);
                _mortarFlameTrailMat = CreateAdditiveFxMaterial(fxTrailMortarTex != null ? fxTrailMortarTex : fxAttackTrail77Tex, new Color(1.00f, 0.62f, 0.22f, 0.92f));
                _artsUnitTrailMat = CreateAdditiveFxMaterial(fxTrailArtsTex != null ? fxTrailArtsTex : fxAttackTrail77Tex, new Color(0.95f, 0.80f, 1.00f, 0.92f));
                _additiveSpriteMat = CreateAdditiveSpriteMaterial();
                LoadFactionEffects();
                if (_sim.IsTerraMatch) LoadTerraEffects();
                if (_sim.HasEpisodeThreeFactions) LoadEpisodeThreeEffects();

                // 左蓝 / 右红 原生明日方舟 L-44「留声机」防御塔（适配扩大战斗视口与 1.2x 角色比例，无膨胀收缩变形）
                _leftTower = BuildGramophoneTower(
                    "LeftGramophone_Blue", _laneOriginX - 0.15f, _laneBaseY - 0.55f,
                    leftGramophoneSprite, blueHaloRingSprite, BlueTowerColor, false);
                _rightTower = BuildGramophoneTower(
                    "RightGramophone_Red", _laneOriginX + _sim.LaneLength + 0.15f, _laneBaseY - 0.55f,
                    rightGramophoneSprite, redHaloRingSprite, RedTowerColor, true);
            }
        }

        public void SyncFromSimulation() => SyncFromSimulation(Time.deltaTime);

        public void SyncFromSimulation(float dt)
        {
            if (_sim == null) return;

            if (_sim.IsTerraMatch) SyncFires(dt);
            SyncUnits(dt);
            if (_sim.HasEpisodeThreeFactions) SyncMaritusLinks();
            UpdateDyingGhosts(dt);
            SyncProjectiles(dt);
            UpdateTowerAnimations(dt);
            UpdatePurgeWaves(dt);
            UpdateDeathShards(dt);
            UpdateHitSparks(dt);
            UpdateBursts(dt);
        }

        public void ClearAll()
        {
            if (_bus != null)
            {
                _bus.Unsubscribe<TerraEvent>(OnTerraEvent);
                _bus.Unsubscribe<EpisodeThreeEvent>(OnEpisodeThreeEvent);
                _bus.Unsubscribe<UnitDamagedEvent>(OnUnitDamaged);
                _bus.Unsubscribe<UnitHealedEvent>(OnUnitHealed);
                _bus.Unsubscribe<TowerAttackedEvent>(OnTowerAttacked);
                _bus.Unsubscribe<BaseDamagedEvent>(OnBaseDamaged);
                _bus.Unsubscribe<BaseEmergencyPurgeEvent>(OnBaseEmergencyPurge);
                _bus.Unsubscribe<ProjectileDetonatedEvent>(OnProjectileDetonated);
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
            _barBounds.Clear();

            for (int i = 0; i < _dyingGhosts.Count; i++)
            {
                UnitViewEntry g = _dyingGhosts[i];
                if (g != null && g.Visual != null && g.Visual.RootObject != null)
                {
                    SafeDestroy(g.Visual.RootObject);
                }
            }
            _dyingGhosts.Clear();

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

            for (int i = 0; i < _activeShards.Count; i++)
            {
                if (_activeShards[i].Obj != null)
                {
                    _activeShards[i].Obj.SetActive(false);
                    _shardPool.Push(_activeShards[i].Obj);
                }
            }
            _activeShards.Clear();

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
            _unitMeterMaterial = null;
            ClearTerraEffects();
            ClearMaritusLinks();
            if (_neuralQuad != null) SafeDestroy(_neuralQuad);
            _neuralQuad = null;
            _impactCells.Clear();
            ClearFactionEffects();
            _blueTrailMat = null;
            _redTrailMat = null;
            _arrowTrailMat = null;
            _mortarSmokeTrailMat = null;
            _mortarFlameTrailMat = null;
            _artsUnitTrailMat = null;
            _additiveSpriteMat = null;

            _sim = null;
        }

        private void OnDestroy()
        {
            ClearAll();
        }

        private void OnUnitDamaged(UnitDamagedEvent evt)
        {
            // The ongoing fire already follows the victim. Only the initial burst flinches.
            if (evt.HitKind == HitEffectKind.ScorchTick) return;
            if (evt.HitKind == HitEffectKind.LinkLoss)
            {
                // Each casualty still publishes its own health loss. Only the pulse
                // on a given caster is shared when a whole wave dies on one frame.
                if (_unitViews.TryGetValue(evt.UnitId, out var owner))
                {
                    if (owner.LastLinkLossFrame == Time.frameCount) return;
                    owner.LastLinkLossFrame = Time.frameCount;
                }
                float model = owner?.AttachmentScale ?? 1f;
                MaritusCast("blood_01", new Vector3(_laneOriginX + evt.X,
                    _laneBaseY + evt.VisualYOffset + MaritusAltitude + .95f * model), .7f, 1.3f * model, 1, null);
                return;
            }
            bool heavy = evt.HitKind == HitEffectKind.HeavySlam || evt.HitKind == HitEffectKind.SkullSlam
                || evt.HitKind == HitEffectKind.ArtilleryBlast
                || evt.DamageDealt >= 90f;

            if (_unitViews.TryGetValue(evt.UnitId, out UnitViewEntry entry) && entry.Visual != null)
            {
                entry.Visual.TriggerHitReact(evt.HitDirection, heavy);
            }

            bool directBolt = evt.HitKind == HitEffectKind.ArtsBurst &&
                (evt.SourceDefinitionId == "enemy_1290_duflm" || evt.SourceDefinitionId == "enemy_1280_sgmag");
            float hitHeight = directBolt ? ProjectileState.DirectAimHeight : .86f;
            if (entry != null) hitHeight = (hitHeight - (entry.Relic ? .47f : 0f)) * entry.AttachmentScale;
            Vector3 hitPos = new Vector3(_laneOriginX + evt.X + (entry?.DisplayShift ?? 0f),
                _laneBaseY + evt.VisualYOffset + hitHeight, 0f);
            bool shielded = evt.ShieldAbsorbed > 0f;
            int dir = evt.HitDirection >= 0 ? 1 : -1;
            if (EpisodeThreeHit(evt.SourceDefinitionId, evt.HitKind, hitPos, dir)) return;

            if (evt.KnightGuard && entry != null)
                Flash(KnightFx + (entry.SecondForm ? "c2_buff_01" : "c1_buff_01"),
                    entry.LastWorldPos, 0.48f, 1.6f, -dir, entry);
            if (entry != null && entry.BladeSeen) Flash(BladeFx + "hit_01", hitPos, 0.65f, 0.9f, dir);
            if (evt.HitKind == HitEffectKind.Scorch && ScorchImpact(entry,
                new Vector3(hitPos.x, _laneBaseY + evt.VisualYOffset, 0f), dir)) return;
            if (entry != null && entry.ShieldFill != null && shielded && entry.AuraFx != null &&
                entry.AuraFx.name == Leader + "skill_02_shield_01")
                Flash(Leader + "skill_02_shield_hit_01", entry.LastWorldPos, .5f, 2.14f, -dir, entry);
            if (TerraImpact(evt.HitKind, evt.SourceDefinitionId, hitPos, dir) || TroopImpact(evt.SourceDefinitionId, hitPos, dir) || NativeImpact(evt.HitKind, hitPos, dir)) return;
            switch (evt.HitKind)
            {
                case HitEffectKind.SponsorDrone:
                    if (!Flash(SponsorBurst, hitPos + Vector3.up * 0.3f, 1.38f, 0.62f))
                        SpawnBurstVfx(hitPos, fxAttackSparkSprite ?? GetSparkSprite(),
                            new Color(1f, 0.78f, 0.18f), 0.3f, 2.4f, 0.36f, 90f, true);
                    break;
                case HitEffectKind.BloodStrike:
                case HitEffectKind.BloodShot:
                case HitEffectKind.BloodBind:
                    BloodImpact(hitPos, dir, evt.HitKind);
                    break;
                case HitEffectKind.SkullSlam:
                case HitEffectKind.HeavySlam:
                    SpawnMeleeSlashAndSparks(hitPos, dir, true, shielded);
                    break;

                case HitEffectKind.ArrowPierce:
                    SpawnArrowPierceImpact(hitPos, dir, shielded);
                    break;

                case HitEffectKind.ArtilleryBlast:
                    // Main explosion smoke + golden sparks play once per shell in OnProjectileDetonated; give each victim a punchy scorch flash
                    SpawnBurstVfx(
                        hitPos,
                        fxHitPhysicalBurstSprite ?? fxAttackHitSprite,
                        new Color(1.00f, 0.72f, 0.28f, 0.92f),
                        0.32f, 1.15f, 0.17f, 140f, true);
                    break;

                case HitEffectKind.TowerArts:
                case HitEffectKind.ArtsBurst:
                    Color artsCol = evt.HitKind == HitEffectKind.TowerArts
                        ? (evt.VictimSide == FactionSide.Right ? BlueTowerColor : RedTowerColor)
                        : (evt.VictimSide == FactionSide.Right ? new Color(1.00f, 0.56f, 0.30f, 0.96f) : new Color(0.76f, 0.52f, 1.00f, 0.96f));
                    SpawnBurstVfx(hitPos, fxAttackHitSprite ?? fxHitArrowStarSprite, artsCol, 0.30f, 1.18f, 0.20f, 180f, true);
                    if (fxHitShockRingSprite != null)
                    {
                        SpawnBurstVfx(hitPos, fxHitShockRingSprite, Color.Lerp(artsCol, Color.white, 0.35f), 0.24f, 1.12f, 0.22f, 0f, false);
                    }
                    break;

                default:
                    SpawnMeleeSlashAndSparks(hitPos, dir, false, shielded);
                    break;
            }

            if (shielded && fxHitShockRingSprite != null)
            {
                SpawnBurstVfx(
                    hitPos,
                    fxHitShockRingSprite,
                    new Color(0.26f, 0.88f, 1.00f, 0.95f),
                    0.30f, 1.32f, 0.24f, 0f, false, null, Vector2.zero, 0f, 1f, 0.25f, 558);
            }
        }

        private void SpawnMeleeSlashAndSparks(Vector3 hitPos, int dir, bool isHeavy, bool shielded)
        {
            // 1. Authentic Arknights diagonal crescent slash (alpha-blended so it pops sharply against the light Rhodes floor!)
            float baseAngle = (dir >= 0 ? 0f : 180f) + Random.Range(-32f, 32f);
            float slashYSign = dir >= 0 ? 1f : -1f;
            Color slashCol = shielded
                ? new Color(0.45f, 0.92f, 1.00f, 0.96f)
                : isHeavy
                    ? new Color(1.00f, 0.52f, 0.18f, 0.98f)
                    : new Color(1.00f, 0.95f, 0.80f, 0.96f);

            if (fxHitMeleeSlashSprite != null)
            {
                SpawnBurstVfx(
                    hitPos + new Vector3(dir * 0.08f, 0.04f, 0f),
                    fxHitMeleeSlashSprite,
                    slashCol,
                    isHeavy ? 0.88f : 0.58f,
                    isHeavy ? 1.72f : 1.18f,
                    isHeavy ? 0.20f : 0.15f,
                    dir * (isHeavy ? -95f : -70f),
                    false,
                    baseAngle,
                    new Vector2(dir * (isHeavy ? 1.10f : 0.75f), 0.12f),
                    5.5f,
                    slashYSign,
                    0.20f,
                    555);
            }

            // 2. Razor-sharp physical impact flare right at contact core
            Sprite burstSp = fxHitPhysicalBurstSprite ?? fxAttackHitSprite;
            Color burstCol = shielded
                ? new Color(0.45f, 0.94f, 1.00f, 0.96f)
                : isHeavy
                    ? new Color(1.00f, 0.64f, 0.24f, 0.98f)
                    : new Color(1.00f, 0.86f, 0.52f, 0.96f);
            SpawnBurstVfx(
                hitPos,
                burstSp,
                burstCol,
                isHeavy ? 0.52f : 0.34f,
                isHeavy ? 1.56f : 1.02f,
                isHeavy ? 0.21f : 0.16f,
                Random.Range(-90f, 90f),
                false,
                null,
                Vector2.zero,
                0f,
                1f,
                0.18f,
                556);

            // 3. Expanding shockwave ring on heavy/Boss impacts
            if (isHeavy && fxHitShockRingSprite != null)
            {
                SpawnBurstVfx(
                    hitPos,
                    fxHitShockRingSprite,
                    new Color(1.00f, 0.76f, 0.36f, 0.90f),
                    0.34f, 1.88f, 0.25f, 0f, false, null, Vector2.zero, 0f, 1f, 0.15f, 553);
            }

            // 4. Directional flying impact sparks for crisp tactile punch
            int sparkCount = isHeavy ? 5 : 3;
            Sprite dartSp = fxHitArrowStarSprite ?? fxHitPhysicalBurstSprite ?? GetSparkSprite();
            for (int i = 0; i < sparkCount; i++)
            {
                float vx = dir * Random.Range(2.2f, isHeavy ? 5.6f : 4.2f);
                float vy = Random.Range(-1.4f, 2.8f);
                float ang = Mathf.Atan2(vy, vx) * Mathf.Rad2Deg;
                SpawnBurstVfx(
                    hitPos + new Vector3(Random.Range(-0.12f, 0.12f), Random.Range(-0.14f, 0.14f), 0f),
                    dartSp,
                    i == 0 ? new Color(1.00f, 0.96f, 0.84f, 0.95f) : new Color(1.00f, 0.68f, 0.24f, 0.92f),
                    isHeavy ? 0.34f : 0.24f,
                    0.06f,
                    Random.Range(0.16f, 0.26f),
                    0f,
                    false,
                    ang,
                    new Vector2(vx, vy),
                    6.5f,
                    1f,
                    0.25f,
                    557);
            }
        }

        private void SpawnArrowPierceImpact(Vector3 hitPos, int dir, bool shielded)
        {
            Color starCol = shielded
                ? new Color(0.40f, 0.92f, 1.00f, 0.98f)
                : new Color(1.00f, 0.90f, 0.56f, 0.98f);

            // 1. Official Arknights common_ranger_hit_01 radial starburst
            SpawnBurstVfx(
                hitPos,
                fxHitArrowStarSprite ?? fxHitPhysicalBurstSprite,
                starCol,
                0.32f, 1.12f, 0.18f, 65f, false, null, Vector2.zero, 0f, 1f, 0.22f, 556);

            // 2. Crisp impact ring
            if (fxHitShockRingSprite != null)
            {
                SpawnBurstVfx(
                    hitPos,
                    fxHitShockRingSprite,
                    new Color(1.00f, 0.95f, 0.82f, 0.84f),
                    0.18f, 0.94f, 0.18f, 0f, false, null, Vector2.zero, 0f, 1f, 0.15f, 553);
            }

            // 3. Directional ricochet sparks
            Sprite sparkSp = fxHitPhysicalBurstSprite ?? GetSparkSprite();
            for (int i = 0; i < 3; i++)
            {
                float vx = dir * Random.Range(1.8f, 4.4f);
                float vy = Random.Range(-0.9f, 2.3f);
                SpawnBurstVfx(
                    hitPos,
                    sparkSp,
                    new Color(1.00f, 0.78f, 0.34f, 0.92f),
                    0.24f, 0.05f, Random.Range(0.15f, 0.23f), 120f, false, null,
                    new Vector2(vx, vy), 6.0f, 1f, 0.20f, 557);
            }
        }

        private void OnProjectileDetonated(ProjectileDetonatedEvent evt)
        {
            Vector3 impactPos = new Vector3(_laneOriginX + evt.X, _laneBaseY + evt.VisualYOffset, 0f);
            if (EpisodeThreeDetonation(evt, impactPos)) return;

            if (evt.VisualKind == ProjectileVisualKind.ArtilleryShell)
            {
                // Official Arknights mortar_attack_01_hit: cel-shaded smoke clouds + fiery golden blast sparks + shock ring!
                float blastScale = Mathf.Clamp(evt.SplashRadius > 0f ? evt.SplashRadius / 1.45f : 1f, 0.8f, 1.6f);

                if (evt.IsSkullGrenade && Flash("skulsr_attack_02_hit", impactPos + Vector3.up * 0.48f, 1.55f, 1.55f * blastScale)) return;
                if (evt.IsSkullGrenade && _explosionFrames != null)
                {
                    SkullExplosion(impactPos + Vector3.up * 0.48f, 2.95f * blastScale);
                    return;
                }
                if (fxHitBlastSmokeSprite != null)
                {
                    SpawnBurstVfx(
                        impactPos + new Vector3(-0.18f, 0.22f, 0f),
                        fxHitBlastSmokeSprite,
                        new Color(0.98f, 0.94f, 0.82f, 0.94f),
                        0.85f * blastScale, 2.15f * blastScale, 0.44f, Random.Range(-35f, 35f),
                        false, null, new Vector2(-0.35f, 1.15f), 2.4f, 1f, 0.35f, 552);

                    SpawnBurstVfx(
                        impactPos + new Vector3(0.24f, 0.16f, 0f),
                        fxHitBlastSmokeSprite,
                        new Color(0.86f, 0.78f, 0.64f, 0.86f),
                        0.72f * blastScale, 1.85f * blastScale, 0.52f, Random.Range(-45f, 45f),
                        false, null, new Vector2(0.45f, 0.92f), 2.2f, 1f, 0.30f, 551);
                }

                if (fxHitBlastSparkSprite != null)
                {
                    SpawnBurstVfx(
                        impactPos + new Vector3(0f, 0.18f, 0f),
                        fxHitBlastSparkSprite,
                        Color.white,
                        0.68f * blastScale, 2.35f * blastScale, 0.26f, Random.Range(-40f, 40f),
                        false, null, Vector2.zero, 0f, 1f, 0.22f, 556);
                }

                if (fxHitShockRingSprite != null)
                {
                    SpawnBurstVfx(
                        impactPos + new Vector3(0f, 0.12f, 0f),
                        fxHitShockRingSprite,
                        new Color(1.00f, 0.70f, 0.26f, 0.92f),
                        0.42f * blastScale, 2.55f * blastScale, 0.28f, 0f,
                        false, null, Vector2.zero, 0f, 1f, 0.15f, 554);
                }

                Sprite emberSp = fxHitPhysicalBurstSprite ?? GetSparkSprite();
                for (int i = 0; i < 6; i++)
                {
                    float a = Random.Range(15f, 165f) * Mathf.Deg2Rad;
                    float spd = Random.Range(2.4f, 6.2f) * blastScale;
                    SpawnBurstVfx(
                        impactPos + new Vector3(0f, 0.18f, 0f),
                        emberSp,
                        i % 2 == 0 ? new Color(1.00f, 0.84f, 0.34f, 0.96f) : new Color(1.00f, 0.42f, 0.16f, 0.92f),
                        0.32f, 0.06f, Random.Range(0.24f, 0.38f), Random.Range(-220f, 220f),
                        false, null, new Vector2(Mathf.Cos(a) * spd, Mathf.Sin(a) * spd), 4.2f, 1f, 0.28f, 557);
                }
                return;
            }

            if (!evt.HitTarget && !evt.IsTowerArtsShot
                && (evt.VisualKind == ProjectileVisualKind.Arrow || evt.VisualKind == ProjectileVisualKind.CrossbowBolt))
            {
                // Missed parabolic arrow/bolt embeds briefly into the floor + tiny dust puff so dodging is visually clear!
                Sprite stuckSp = evt.VisualKind == ProjectileVisualKind.CrossbowBolt
                    ? (crossbowBoltSprite ?? classicArrowSprite)
                    : (classicArrowSprite ?? tacticalArrowSprite ?? crossbowBoltSprite);
                if (stuckSp != null)
                {
                    float ySign = evt.Side == FactionSide.Right ? -1f : 1f;
                    float len = evt.VisualKind == ProjectileVisualKind.CrossbowBolt ? 0.72f : 0.88f;
                    SpawnBurstVfx(
                        impactPos,
                        stuckSp,
                        new Color(0.90f, 0.90f, 0.90f, 0.92f),
                        len, len, 0.42f, 0f, false, evt.ImpactAngleDeg,
                        Vector2.zero, 0f, ySign, 0.55f, 476);
                }

                SpawnBurstVfx(
                    impactPos,
                    fxHitShockRingSprite ?? GetSparkSprite(),
                    new Color(0.75f, 0.78f, 0.82f, 0.62f),
                    0.14f, 0.52f, 0.18f, 0f, false, null, new Vector2(0f, 0.35f), 4f, 1f, 0.10f, 477);
            }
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

            Vector3 emitterPos = new Vector3(_laneOriginX + evt.TowerX, _laneBaseY + 2.15f, 0f);
            if (fxAttackSparkSprite != null)
            {
                SpawnBurstVfx(emitterPos, fxAttackSparkSprite, Color.Lerp(c, Color.white, 0.42f), 0.38f, 1.85f, 0.24f, 220f, true);
            }
            SpawnBurstVfx(emitterPos, GetSparkSprite(), c, 0.34f, 1.80f, 0.28f, 0f, false);
        }

        private void OnBaseEmergencyPurge(BaseEmergencyPurgeEvent evt)
        {
            bool isLeft = evt.DefendingSide == FactionSide.Left;
            GramophoneTowerRig rig = isLeft ? _leftTower : _rightTower;
            if (rig != null)
            {
                rig.PulseTimer = 0.75f;
                if (rig.PurgeNotchObj != null) rig.PurgeNotchObj.SetActive(false);
            }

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

            if (rig.Root != null)
            {
                Vector3 hitPos = rig.Root.transform.position + new Vector3(Random.Range(-0.32f, 0.32f), Random.Range(1.20f, 2.20f), 0f);
                int hitDir = evt.Side == FactionSide.Right ? 1 : -1;
                bool troopHit = EpisodeThreeHit(evt.SourceDefinitionId, evt.HitKind, hitPos, hitDir) ||
                    TerraImpact(evt.HitKind, evt.SourceDefinitionId, hitPos, hitDir) || TroopImpact(evt.SourceDefinitionId, hitPos, hitDir);
                if (!troopHit && evt.HitKind == HitEffectKind.ArrowPierce)
                {
                    SpawnArrowPierceImpact(hitPos, hitDir, false);
                }
                else if (!troopHit && evt.HitKind != HitEffectKind.ArtilleryBlast && !NativeImpact(evt.HitKind, hitPos, hitDir))
                {
                    SpawnMeleeSlashAndSparks(hitPos, hitDir, evt.HitKind == HitEffectKind.HeavySlam || evt.DamageDealt >= 90f, false);
                }
            }

            float ratio = evt.MaxHp > 0f ? Mathf.Clamp01(evt.CurrentHp / evt.MaxHp) : 0f;
            if (ratio < rig.CurrentHpRatio - 0.001f)
            {
                rig.TrailHoldTimer = 0.14f;
            }
            rig.CurrentHpRatio = ratio;
            ApplyLeftAnchoredBar(rig.HpFillRenderer, rig.HpBarWidth, TowerBarHeight, ratio);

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

        private void SpawnDeathDissolveShards(Vector3 worldPos, bool isBoss, float scale)
        {
            int count = isBoss ? 26 : 16;
            Sprite shardSp = deathShardSprite != null ? deathShardSprite : GetWhiteSprite();
            Bounds sb = shardSp.bounds;
            float norm = 1f / Mathf.Max(0.01f, Mathf.Max(sb.size.x, sb.size.y));

            float spreadX = (isBoss ? 0.85f : 0.48f) * Mathf.Max(0.6f, scale);
            float bodyH = (isBoss ? 2.10f : 1.35f) * Mathf.Max(0.6f, scale);

            for (int i = 0; i < count; i++)
            {
                GameObject go = _shardPool.Count > 0 ? _shardPool.Pop() : CreateDeathShardObject();
                go.SetActive(true);
                SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
                sr.sprite = shardSp;

                // Authentic Arknights enemy vanish palette: charred obsidian + dark ash + occasional crimson/amber Originium ember
                float r = Random.value;
                Color shardCol;
                if (r < 0.56f) shardCol = new Color(0.07f, 0.08f, 0.10f, 0.96f);
                else if (r < 0.82f) shardCol = new Color(0.22f, 0.24f, 0.28f, 0.92f);
                else if (r < 0.94f) shardCol = new Color(0.84f, 0.20f, 0.16f, 0.95f);
                else shardCol = new Color(0.95f, 0.68f, 0.28f, 0.92f);

                sr.color = shardCol;

                Vector3 startPos = worldPos + new Vector3(
                    Random.Range(-spreadX, spreadX),
                    Random.Range(0.15f, bodyH),
                    0f);
                go.transform.position = startPos;
                go.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));

                float startWorldSize = Random.Range(isBoss ? 0.14f : 0.10f, isBoss ? 0.34f : 0.24f);
                float startScale = startWorldSize * norm;
                go.transform.localScale = Vector3.one * startScale;

                _activeShards.Add(new DeathShardParticle
                {
                    Obj = go,
                    Renderer = sr,
                    Pos = startPos,
                    Vel = new Vector2(Random.Range(-0.95f, 0.95f), Random.Range(0.85f, 2.35f)),
                    Elapsed = 0f,
                    Duration = Random.Range(0.62f, 1.05f),
                    StartScale = startScale,
                    SpinDeg = Random.Range(-320f, 320f),
                    SwayPhase = Random.Range(0f, Mathf.PI * 2f),
                    SwayAmp = Random.Range(0.22f, 0.52f),
                    BaseColor = shardCol
                });
            }
        }

        private void UpdateDeathShards(float dt)
        {
            if (_activeShards.Count == 0) return;
            for (int i = _activeShards.Count - 1; i >= 0; i--)
            {
                DeathShardParticle p = _activeShards[i];
                if (p.Obj == null)
                {
                    _activeShards.RemoveAt(i);
                    continue;
                }

                p.Elapsed += dt;
                float t = p.Elapsed / p.Duration;
                if (t >= 1f)
                {
                    p.Obj.SetActive(false);
                    _shardPool.Push(p.Obj);
                    _activeShards.RemoveAt(i);
                    continue;
                }

                // Gentle horizontal air-drag + Arknights NoiseModule-style upward drifting ash sway
                p.Vel.x *= Mathf.Max(0f, 1f - dt * 2.2f);
                p.Vel.y = Mathf.Lerp(p.Vel.y, 0.65f, dt * 1.4f);
                float swayX = Mathf.Sin(p.SwayPhase + p.Elapsed * 6.5f) * p.SwayAmp;
                p.Pos.x += (p.Vel.x + swayX) * dt;
                p.Pos.y += p.Vel.y * dt;

                p.Obj.transform.position = p.Pos;
                p.Obj.transform.Rotate(0f, 0f, p.SpinDeg * dt);
                float scale = p.StartScale * Mathf.Lerp(1.05f, 0.12f, t * t);
                p.Obj.transform.localScale = Vector3.one * scale;
                float alpha = t < 0.25f ? p.BaseColor.a : p.BaseColor.a * (1f - (t - 0.25f) / 0.75f);
                p.Renderer.color = new Color(p.BaseColor.r, p.BaseColor.g, p.BaseColor.b, Mathf.Clamp01(alpha));
                _activeShards[i] = p;
            }
        }

        private GameObject CreateDeathShardObject()
        {
            GameObject go = new GameObject("DeathShard");
            go.transform.SetParent(transform, false);
            go.layer = BattleVfxLayer;
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = deathShardSprite != null ? deathShardSprite : GetWhiteSprite();
            sr.sortingOrder = 540;
            return go;
        }

        private void SpawnBurstVfx(
            Vector3 worldPos,
            Sprite sprite,
            Color color,
            float startScale,
            float endScale,
            float duration,
            float spinDeg,
            bool useAdditive,
            float? fixedAngleDeg = null,
            Vector2 velocity = default(Vector2),
            float drag = 0f,
            float scaleYSign = 1f,
            float fadeDelayRatio = 0f,
            int sortingOrder = 550,
            Sprite[] frames = null)
        {
            GameObject go = _sparkPool.Count > 0 ? _sparkPool.Pop() : CreateSparkObject();
            go.SetActive(true);
            go.transform.position = worldPos;
            float angle = fixedAngleDeg.HasValue ? fixedAngleDeg.Value : Random.Range(0f, 360f);
            go.transform.localRotation = Quaternion.Euler(0f, 0f, angle);

            SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
            Sprite resolved = sprite != null ? sprite : GetSparkSprite();
            sr.sprite = resolved;
            sr.color = color;
            sr.sortingOrder = sortingOrder;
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
            float ySign = scaleYSign < 0f ? -1f : 1f;
            go.transform.localScale = new Vector3(s0, s0 * ySign, 1f);

            _activeSparks.Add(new HitSpark
            {
                Obj = go,
                Renderer = sr,
                Pos = worldPos,
                Vel = velocity,
                Drag = Mathf.Max(0f, drag),
                Elapsed = 0f,
                Duration = Mathf.Max(0.05f, duration),
                StartScale = s0,
                EndScale = s1,
                ScaleYSign = ySign,
                Frames = frames,
                FadeDelayRatio = Mathf.Clamp01(fadeDelayRatio),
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

            // Keep Gramophone tower rock-solid (no scale expand/contract animation!)
            float pulseFrac = 0f;
            if (rig.PulseTimer > 0f)
            {
                rig.PulseTimer = Mathf.Max(0f, rig.PulseTimer - dt);
                pulseFrac = Mathf.Sin(Mathf.Clamp01(rig.PulseTimer / 0.32f) * Mathf.PI);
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

            // Smooth delayed tower HP damage trail
            if (rig.TrailHoldTimer > 0f)
            {
                rig.TrailHoldTimer = Mathf.Max(0f, rig.TrailHoldTimer - dt);
            }
            else if (rig.TrailHpRatio > rig.CurrentHpRatio)
            {
                rig.TrailHpRatio = Mathf.MoveTowards(rig.TrailHpRatio, rig.CurrentHpRatio, dt * 0.65f);
                ApplyLeftAnchoredBar(rig.HpTrailRenderer, rig.HpBarWidth, TowerBarHeight, rig.TrailHpRatio);
            }

            // Preserve dual 3D spinning holographic halos + rising energy motes (no body squash/stretch!)
            float spinBoost = 1f + pulseFrac * 1.35f;
            if (rig.PrimaryHaloSpin != null)
            {
                if (!rig.IsDestroyed)
                {
                    rig.PrimaryHaloSpin.Rotate(0f, 0f, 118f * rig.SpinDirection * spinBoost * dt);
                }
                rig.PrimaryHaloSpin.localScale = Vector3.one * rig.PrimaryHaloBaseScale;
                if (rig.PrimaryHaloRenderer != null)
                {
                    rig.PrimaryHaloRenderer.color = new Color(1f, 1f, 1f, rig.IsDestroyed ? 0.12f : (0.88f + pulseFrac * 0.12f));
                }
            }

            if (rig.SecondaryHaloSpin != null)
            {
                if (!rig.IsDestroyed)
                {
                    rig.SecondaryHaloSpin.Rotate(0f, 0f, -82f * rig.SpinDirection * spinBoost * dt);
                }
                rig.SecondaryHaloSpin.localScale = Vector3.one * rig.SecondaryHaloBaseScale;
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
                    float rx = 0.88f - p * 0.20f;
                    float mx = Mathf.Cos(angle) * rx;
                    float my = 0.62f + p * 2.82f;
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

                if (s.Frames != null) s.Renderer.sprite = s.Frames[(int)(t * s.Frames.Length)];
                if (s.Vel.sqrMagnitude > 0.0001f)
                {
                    if (s.Drag > 0.01f)
                    {
                        float damp = Mathf.Max(0f, 1f - s.Drag * dt);
                        s.Vel *= damp;
                    }
                    s.Pos += new Vector3(s.Vel.x * dt, s.Vel.y * dt, 0f);
                    s.Obj.transform.position = s.Pos;
                }

                float scale = Mathf.Lerp(s.StartScale, s.EndScale, t);
                s.Obj.transform.localScale = new Vector3(scale, scale * s.ScaleYSign, 1f);
                if (Mathf.Abs(s.SpinSpeedDeg) > 0.1f)
                {
                    s.Obj.transform.Rotate(0f, 0f, s.SpinSpeedDeg * dt);
                }
                float fadeT = t <= s.FadeDelayRatio ? 0f : (t - s.FadeDelayRatio) / Mathf.Max(0.05f, 1f - s.FadeDelayRatio);
                s.Renderer.color = new Color(s.BaseColor.r, s.BaseColor.g, s.BaseColor.b, (1f - fadeT) * s.BaseColor.a);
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

        private void ReserveTowerMeter(GramophoneTowerRig tower)
        {
            // Use the fixed frame. The fill narrows towards the left as the tower loses HP.
            if (tower == null || tower.HpFrameRenderer == null) return;
            Bounds b = tower.HpFrameRenderer.bounds;
            const float gap = .04f;
            _barBounds.Add(Rect.MinMaxRect(b.min.x - gap, b.min.y - gap, b.max.x + gap, b.max.y + gap));
        }

        private void SyncUnits(float dt)
        {
            _seenScratch.Clear();
            _barBounds.Clear();
            IReadOnlyList<BattleUnitState> units = _sim.Units;
            if (_sim.SingleLine)
            {
                ReserveTowerMeter(_leftTower);
                ReserveTowerMeter(_rightTower);
                ReserveHeadSpace(units);
            }

            for (int i = 0; i < units.Count; i++)
            {
                BattleUnitState u = units[i];
                _seenScratch.Add(u.UnitId);

                if (!_unitViews.TryGetValue(u.UnitId, out UnitViewEntry entry))
                {
                    entry = CreateUnitEntry(u);
                    _unitViews[u.UnitId] = entry;
                }

                // Simulation stops at victory, so finished bodies no longer age out via Tick().
                if (entry.DeathComplete) continue;

                bool resized = SyncUnitScale(entry, u);
                entry.LastSimX = u.X;
                Vector3 worldPos = new Vector3(_laneOriginX + u.X + entry.DisplayShift, _laneBaseY + u.VisualYOffset, 0f);
                entry.LastWorldPos = worldPos;
                entry.SecondForm = u.SecondForm;
                entry.Visual.SetWorldPosition(worldPos.x, worldPos.y);
                if (_sim.SingleLine && entry.Visual is IFormationVisual formationVisual)
                    formationVisual.SetFormationOrder(RenderOrder(u));
                if (entry.HpFill != null && u.IsAlive && !u.IsEmber)
                    PlaceBar(entry, u.Mark > 0f || u.ParalysisStacks > 0, dt,
                        u.Burn > 0 || u.Recovery > 0 || u.NeuralDamage > 0 || u.NeuralRecovery > 0,
                        u.CurrentShield > 0, resized);
                var skill = u.Side == FactionSide.Left ? _sim.LeftSkill : _sim.RightSkill;
                bool sponsored = u.CanFight && !u.IsSummon && skill.IsActive && skill.Kind == FactionSkillKind.Sponsorship;
                LoopFx(ref entry.SponsorFx, entry, sponsored, SponsorBuff, 0.08f, entry.IsBoss ? 1.55f : 1.2f);
                entry.Visual.SetBuffHighlight(u.CanFight && !u.IsSummon &&
                    (u.Enraged || skill.IsActive && (skill.Kind == FactionSkillKind.StatBuff || sponsored) && entry.SponsorFx == null));
                if (entry.Visual is ICombatVisual combat) combat.SyncCombat(u);
                SyncEffects(entry, u);
                if (_sim.IsTerraMatch) SyncTerraEffects(entry, u, dt);
                if (_sim.HasEpisodeThreeFactions) SyncEpisodeThree(entry, u, dt);

                if (u.Phase == UnitActionPhase.Dead)
                {
                    if (!entry.IsDying)
                    {
                        BeginUnitDeathSequence(entry);
                    }
                    AdvanceUnitDeathSequence(entry, dt);
                    entry.LastAttackCycle = u.AttackCycleId;
                }
                else
                {
                    // Hold the interrupted pose through the shake, then wait in idle.
                    if (u.Reviving || u.IsEmber || u.PalsyRemaining > 0f)
                    {
                        entry.LastAttackCycle = u.AttackCycleId;
                    }
                    else if (u.Phase == UnitActionPhase.InterruptedCooldown)
                    {
                        if (entry.LastPhase != u.Phase || entry.LastAttackCycle != u.AttackCycleId)
                            entry.Visual.PlayIdle();
                        entry.LastAttackCycle = u.AttackCycleId;
                    }
                    else if (u.IsDrone && entry.Hovering != u.Hovering)
                    {
                        entry.Hovering = u.Hovering;
                        if (entry.Hovering) entry.Visual.PlayIdle();
                        else entry.Visual.PlayMove();
                    }
                    else if (u.AttackCycleId != entry.LastAttackCycle)
                    {
                        entry.LastAttackCycle = u.AttackCycleId;
                        if (u.Phase == UnitActionPhase.Move)
                        {
                            entry.Visual.PlayMove();
                        }
                        else
                        {
                            entry.Visual.PlayAttack((u.WindupSeconds + u.CooldownSeconds) / u.AnimationSpeed);
                        }
                    }
                    else if (u.Phase != entry.LastPhase && u.Phase == UnitActionPhase.Move)
                    {
                        entry.Visual.PlayMove();
                    }
                    UpdateUnitBars(entry, u, dt);
                }

                entry.LastPhase = u.PalsyRemaining > 0f ? UnitActionPhase.Windup : u.Phase;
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
                _unitViews.Remove(id);

                // Detach unfinished dying unit into _dyingGhosts so the full Arknights 3-stage death plays out smoothly!
                if (entry.IsDying && !entry.DeathComplete && entry.Visual != null && entry.Visual.RootObject != null)
                {
                    _dyingGhosts.Add(entry);
                }
                else if (entry.Visual != null && entry.Visual.RootObject != null)
                {
                    SafeDestroy(entry.Visual.RootObject);
                }
            }
        }

        private void SyncEffects(UnitViewEntry entry, BattleUnitState u)
        {
            SyncFactionEffects(entry, u);
            if (u.CanFight && u.Mark > 0f && entry.Fracture == null)
            {
                Sprite icon = fractureIcon != null ? fractureIcon : CombatSprites.Fracture;
                Vector2 size = icon.bounds.size;
                float scale = 0.5f / Mathf.Max(size.x, size.y);
                entry.Fracture = StatusSprite(entry, "Fracture", icon,
                    entry.HpFill != null ? entry.BarY : 2.52f, size.x * scale, size.y * scale);
                entry.Fracture.color = new Color(1f, 0.69f, 0.23f);
                var outline = StatusSprite(entry, "FractureShadow", icon, 0f, size.x * scale * 1.12f, size.y * scale * 1.12f);
                outline.transform.SetParent(entry.Fracture.transform, true);
                outline.transform.localPosition = new Vector3(0, -0.045f, 0);
                outline.sortingOrder = 504;
                outline.color = new Color(0.16f, 0.055f, 0.03f, 0.94f);
                if (entry.HpFill != null) entry.Fracture.transform.localPosition += Vector3.right * (entry.BarWidth / 2f + 0.32f);
            }
            if (entry.Fracture != null) entry.Fracture.gameObject.SetActive(u.CanFight && u.Mark > 0f);
            if (u.CanFight && u.Bleed > 0f && entry.Bind == null && entry.BindFx == null)
            {
                entry.Bind = StatusSprite(entry, "BloodBind", _bloodBind ?? fxHitShockRingSprite ?? GetSparkSprite(),
                    0.75f, entry.IsBoss ? 2.6f : 1.9f, 1.1f);
            }
            if (entry.Bind != null)
            {
                entry.Bind.enabled = u.CanFight && u.Bleed > 0f;
                entry.Bind.color = new Color(1f, 0.7f, 0.72f, u.Stun > 0f ? 1f : 0.55f);
                entry.Bind.transform.localPosition = Vector3.up * (0.75f + 0.23f * Mathf.Sin(Time.time * 9f));
            }
        }

        private static SpriteRenderer StatusSprite(UnitViewEntry entry, string label, Sprite sprite, float y, float w, float h)
        {
            var go = new GameObject(label) { layer = BattleVfxLayer };
            go.transform.SetParent(entry.Visual.RootObject.transform, false);
            go.transform.localPosition = Vector3.up * y;
            go.transform.localScale = new Vector3(w / sprite.bounds.size.x, h / sprite.bounds.size.y, 1);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = 505;
            return renderer;
        }

        private void BeginUnitDeathSequence(UnitViewEntry entry)
        {
            entry.IsDying = true;
            entry.DeathElapsed = 0f;
            entry.ShardsSpawned = false;
            entry.DeathComplete = false;
            SetUnitBarsVisible(entry, false);
            entry.Visual.PlayDie();
            entry.DieClipDuration = Mathf.Max(0.06f, entry.Visual.DieClipDuration);
        }

        private void AdvanceUnitDeathSequence(UnitViewEntry entry, float dt)
        {
            if (entry.DeathComplete || entry.Visual == null) return;
            entry.DeathElapsed += dt;

            float dieEnd = entry.DieClipDuration;
            // These enemies already have a full Spine exit and their own death FX.
            // The shared red dissolve and second shard burst obscure both in a crowd.
            if (entry.NativeExit)
            {
                if (entry.LeaderExitDirection != 0) SyncLeaderExit(entry);
                float fade = Mathf.SmoothStep(1f, 0f, (entry.DeathElapsed - dieEnd + .07f) / .24f);
                entry.Visual.SetDeathVisualProgress(0, 0, fade);
                if (entry.GroundShadow != null)
                {
                    var color = entry.GroundShadow.color;
                    color.a = Mathf.Min(color.a, .56f * fade);
                    entry.GroundShadow.color = color;
                }
                if (fade <= 0)
                {
                    entry.DeathComplete = true;
                    if (_sim.IsEnded) entry.Visual.RootObject.SetActive(false);
                }
                return;
            }
            float darkenEnd = dieEnd + DeathDarkenDuration;
            float dissolveEnd = darkenEnd + DeathDissolveDuration;

            float darken;
            float dissolve = 0f;
            float fadeAlpha = 1f;

            if (entry.DeathElapsed < dieEnd)
            {
                // Stage 1: Genuine Spine Die animation plays cleanly; gentle charcoal pre-tint in final 0.14s
                float preT = Mathf.Clamp01((entry.DeathElapsed - Mathf.Max(0f, dieEnd - 0.14f)) / 0.14f);
                darken = preT * 0.35f;
            }
            else if (entry.DeathElapsed < darkenEnd)
            {
                // Stage 2: Corpse rapidly darkens into deep obsidian-black Arknights silhouette
                float t = Mathf.Clamp01((entry.DeathElapsed - dieEnd) / DeathDarkenDuration);
                darken = Mathf.Lerp(0.35f, 1.0f, t);
            }
            else
            {
                // Stage 3: Burst into official Arknights triangular shards + seamless noise dissolve fade!
                darken = 1.0f;
                if (!entry.ShardsSpawned)
                {
                    entry.ShardsSpawned = true;
                    SpawnDeathDissolveShards(entry.LastWorldPos, entry.IsBoss, entry.VisualScale);
                }

                float t = Mathf.Clamp01((entry.DeathElapsed - darkenEnd) / DeathDissolveDuration);
                dissolve = t;
                fadeAlpha = t < 0.70f ? 1f : Mathf.Lerp(1f, 0f, (t - 0.70f) / 0.30f);

                if (entry.GroundShadow != null)
                {
                    float shFade = Mathf.Clamp01(1f - t * 1.15f);
                    entry.GroundShadow.color = new Color(1f, 1f, 1f, 0.56f * shFade);
                    entry.GroundShadow.transform.localScale = entry.GroundShadowBaseScale * Mathf.Lerp(1f, 0.45f, t);
                }
            }

            entry.Visual.SetDeathVisualProgress(darken, dissolve, fadeAlpha);

            if (entry.DeathElapsed >= dissolveEnd)
            {
                entry.DeathComplete = true;
                if (_sim.IsEnded) entry.Visual.RootObject.SetActive(false);
            }
        }

        private void UpdateDyingGhosts(float dt)
        {
            if (_dyingGhosts.Count == 0) return;
            for (int i = _dyingGhosts.Count - 1; i >= 0; i--)
            {
                UnitViewEntry g = _dyingGhosts[i];
                if (g == null || g.Visual == null || g.Visual.RootObject == null)
                {
                    _dyingGhosts.RemoveAt(i);
                    continue;
                }

                AdvanceUnitDeathSequence(g, dt);
                if (g.DeathComplete)
                {
                    SafeDestroy(g.Visual.RootObject);
                    _dyingGhosts.RemoveAt(i);
                }
            }
        }

        private void SyncProjectiles(float dt)
        {
            _seenScratch.Clear();
            IReadOnlyList<ProjectileState> projectiles = _sim.Projectiles;
            Sprite whiteSprite = GetWhiteSprite();
            Sprite orbSprite = fxAttackOrbSprite != null ? fxAttackOrbSprite : GetOrbSprite();

            for (int i = 0; i < projectiles.Count; i++)
            {
                ProjectileState p = projectiles[i];
                _seenScratch.Add(p.ProjectileId);
                if (!_projectileViews.TryGetValue(p.ProjectileId, out ProjectileViewEntry entry))
                {
                    entry = CreateProjectileView(p, whiteSprite, orbSprite);
                    _projectileViews[p.ProjectileId] = entry;
                }

                float yH = _laneBaseY + p.VisualYOffset;
                entry.Root.transform.position = new Vector3(_laneOriginX + p.X, yH, 0f) + LaunchOffset(p, out float angle)
                    + entry.BowOffset * (1f - p.FlightProgress);
                if (entry.BowOffset != Vector3.zero)
                {
                    float dy = p.EndYOffset - p.StartYOffset - entry.BowOffset.y + 4 * p.ArcHeight * (1 - 2 * p.FlightProgress);
                    angle = Mathf.Atan2(dy, p.TargetX - p.StartX - entry.BowOffset.x) * Mathf.Rad2Deg;
                }
                if (entry.FollowsFlightAngle && entry.VisualTransform != null)
                {
                    entry.VisualTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
                }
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
            GameObject obj = new GameObject((p.IsTowerArtsShot ? "GramophoneOrb_" : ("Proj_" + p.VisualKind + "_")) + p.ProjectileId);
            obj.transform.SetParent(transform, false);
            obj.layer = BattleVfxLayer;

            if (_sim.IsTerraMatch && TerraTrail(p, obj, out var native)) return native;
            if (_sim.HasEpisodeThreeFactions && EpisodeThreeTrail(p, obj, out var highArc)) return highArc;
            if (p.AppliesFracture || p.IsBloodShot)
            {
                obj.transform.position = new Vector3(_laneOriginX + p.X, _laneBaseY + p.VisualYOffset) + LaunchOffset(p, out _);
                var trail = CreateFx(p.AppliesFracture ? "skulsr_attack_02_trail" : KnightFx + "skill_01_trail_01",
                    obj.transform, obj.transform.position, p.AppliesFracture ? 1.1f : 1.35f, 1);
                if (trail != null)
                    return new ProjectileViewEntry { Root = obj, VisualTransform = trail.transform, FollowsFlightAngle = true };
            }
            Transform visualTr = obj.transform;
            Transform starSpin = null;
            bool followsFlightAngle = false;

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
                innerTrail.time = 0.14f;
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
                outerTrail.time = 0.22f;
                outerTrail.startWidth = 0.48f;
                outerTrail.endWidth = 0.04f;
                outerTrail.startColor = new Color(deepColor.r, deepColor.g, deepColor.b, 0.58f);
                outerTrail.endColor = new Color(deepColor.r, deepColor.g, deepColor.b, 0.00f);
                outerTrail.sortingOrder = 488;
            }
            else if (p.VisualKind == ProjectileVisualKind.ArtsOrb)
            {
                // Caster / Arts unit parabolic orb with authentic Arknights Arts energy trail
                bool isLeft = p.Side == FactionSide.Left;
                Color orbCol = p.IsBloodShot ? new Color(1f, 0.08f, 0.2f) :
                    isLeft ? new Color(1.00f, 0.54f, 0.24f, 0.96f) : new Color(0.84f, 0.52f, 1.00f, 0.96f);

                GameObject orbGo = new GameObject("ArtsBody");
                orbGo.transform.SetParent(obj.transform, false);
                orbGo.layer = BattleVfxLayer;
                SpriteRenderer sr = orbGo.AddComponent<SpriteRenderer>();
                sr.sprite = p.IsBloodShot && _bloodStar != null ? _bloodStar : orbSprite;
                sr.color = orbCol;
                if (_additiveSpriteMat != null) sr.sharedMaterial = _additiveSpriteMat;
                sr.sortingOrder = 484;
                Bounds ob = orbSprite.bounds;
                orbGo.transform.localScale = Vector3.one * (0.64f / Mathf.Max(0.01f, Mathf.Max(ob.size.x, ob.size.y)));

                GameObject coreGo = new GameObject("ArtsCore");
                coreGo.transform.SetParent(obj.transform, false);
                coreGo.layer = BattleVfxLayer;
                SpriteRenderer coreSr = coreGo.AddComponent<SpriteRenderer>();
                Sprite coreSp = p.IsBloodShot && _bloodGlint != null ? _bloodGlint : fxAttackSparkSprite != null ? fxAttackSparkSprite : orbSprite;
                coreSr.sprite = coreSp;
                coreSr.color = Color.Lerp(orbCol, Color.white, 0.65f);
                if (_additiveSpriteMat != null) coreSr.sharedMaterial = _additiveSpriteMat;
                coreSr.sortingOrder = 485;
                Bounds cb = coreSp.bounds;
                coreGo.transform.localScale = Vector3.one * (0.50f / Mathf.Max(0.01f, Mathf.Max(cb.size.x, cb.size.y)));
                starSpin = coreGo.transform;

                TrailRenderer trail = obj.AddComponent<TrailRenderer>();
                Material tMat = p.IsBloodShot && _bloodTrail != null ? _bloodTrail : _artsUnitTrailMat ?? GetSharedTrailMaterial();
                if (tMat != null) trail.sharedMaterial = tMat;
                trail.time = 0.19f;
                trail.startWidth = p.IsBloodShot ? 0.54f : 0.24f;
                trail.endWidth = 0.02f;
                trail.startColor = new Color(orbCol.r, orbCol.g, orbCol.b, 0.88f);
                trail.endColor = new Color(orbCol.r, orbCol.g, orbCol.b, 0f);
                trail.sortingOrder = 482;
            }
            else if (p.VisualKind == ProjectileVisualKind.ArtilleryShell)
            {
                // Authentic Arknights mortar artillery shell (copper-nosed dark iron shell) + smoky & fiery parabolic wake!
                followsFlightAngle = true;
                GameObject shellGo = new GameObject("MortarShellBody");
                shellGo.transform.SetParent(obj.transform, false);
                shellGo.layer = BattleVfxLayer;
                visualTr = shellGo.transform;

                SpriteRenderer sr = shellGo.AddComponent<SpriteRenderer>();
                Sprite shellSp = mortarShellSprite != null ? mortarShellSprite : whiteSprite;
                sr.sprite = shellSp;
                sr.color = Color.white;
                sr.sortingOrder = 486;
                Bounds sb = shellSp.bounds;
                float s = 0.82f / Mathf.Max(0.01f, sb.size.x);
                float ySign = p.Direction < 0 ? -1f : 1f;
                shellGo.transform.localScale = new Vector3(s, s * ySign, 1f);
                shellGo.transform.localRotation = Quaternion.Euler(0f, 0f, p.FlightAngleDeg);

                // Dark smoky parabolic trail (crisp contrast on light Rhodes floor!)
                TrailRenderer smokeTrail = obj.AddComponent<TrailRenderer>();
                Material smokeMat = _mortarSmokeTrailMat ?? GetSharedTrailMaterial();
                if (smokeMat != null) smokeTrail.sharedMaterial = smokeMat;
                smokeTrail.time = 0.34f;
                smokeTrail.startWidth = 0.28f;
                smokeTrail.endWidth = 0.08f;
                smokeTrail.startColor = new Color(0.32f, 0.30f, 0.28f, 0.56f);
                smokeTrail.endColor = new Color(0.45f, 0.44f, 0.42f, 0.00f);
                smokeTrail.sortingOrder = 482;

                // Inner warm ember tail
                GameObject flameGo = new GameObject("MortarFlameTrail");
                flameGo.transform.SetParent(obj.transform, false);
                flameGo.layer = BattleVfxLayer;
                TrailRenderer flameTrail = flameGo.AddComponent<TrailRenderer>();
                Material flameMat = _mortarFlameTrailMat ?? GetSharedTrailMaterial();
                if (flameMat != null) flameTrail.sharedMaterial = flameMat;
                flameTrail.time = 0.16f;
                flameTrail.startWidth = 0.20f;
                flameTrail.endWidth = 0.02f;
                flameTrail.startColor = new Color(1.00f, 0.68f, 0.22f, 0.92f);
                flameTrail.endColor = new Color(1.00f, 0.30f, 0.08f, 0.00f);
                flameTrail.sortingOrder = 484;
            }
            else
            {
                // Authentic Arknights physical Arrow / Crossbow Bolt aligned along parabolic tangent + smooth air-streak trail!
                followsFlightAngle = true;
                bool isBolt = p.VisualKind == ProjectileVisualKind.CrossbowBolt;
                Sprite projSp = isBolt
                    ? (crossbowBoltSprite ?? classicArrowSprite ?? tacticalArrowSprite)
                    : (classicArrowSprite ?? tacticalArrowSprite ?? crossbowBoltSprite);

                GameObject arrowGo = new GameObject(isBolt ? "CrossbowBoltBody" : "ArrowBody");
                arrowGo.transform.SetParent(obj.transform, false);
                arrowGo.layer = BattleVfxLayer;
                visualTr = arrowGo.transform;

                SpriteRenderer sr = arrowGo.AddComponent<SpriteRenderer>();
                float ySign = p.Direction < 0 ? -1f : 1f;
                if (projSp != null)
                {
                    sr.sprite = projSp;
                    sr.color = Color.white;
                    Bounds bb = projSp.bounds;
                    float targetLen = isBolt ? 0.78f : 0.98f;
                    float s = targetLen / Mathf.Max(0.01f, bb.size.x);
                    arrowGo.transform.localScale = new Vector3(s, s * ySign, 1f);
                }
                else
                {
                    sr.sprite = whiteSprite;
                    sr.color = new Color(0.24f, 0.22f, 0.20f, 1f);
                    arrowGo.transform.localScale = new Vector3(0.66f, 0.09f, 1f);
                }
                arrowGo.transform.localRotation = Quaternion.Euler(0f, 0f, p.FlightAngleDeg);
                sr.sortingOrder = 484;

                var arrow = new ProjectileViewEntry { Root = obj, VisualTransform = visualTr, FollowsFlightAngle = true };
                if (AttachArcherTrail(p, obj, arrow))
                {
                    // The daytime Kazimierz trail already draws its own arrowhead.
                    if (p.SourceDefinitionId == ArmorlessArcher) sr.enabled = false;
                    return arrow;
                }
                // Fall back to the shared streak for projectiles without their local effect.
                TrailRenderer trail = obj.AddComponent<TrailRenderer>();
                Material tMat = _arrowTrailMat ?? GetSharedTrailMaterial();
                if (tMat != null) trail.sharedMaterial = tMat;
                Color trailCol = p.Side == FactionSide.Left
                    ? new Color(0.92f, 0.44f, 0.26f, 0.62f)
                    : new Color(0.92f, 0.72f, 0.24f, 0.62f);
                trail.time = isBolt ? 0.13f : 0.17f;
                trail.startWidth = isBolt ? 0.10f : 0.11f;
                trail.endWidth = 0.012f;
                trail.startColor = trailCol;
                trail.endColor = new Color(trailCol.r, trailCol.g, trailCol.b, 0f);
                trail.sortingOrder = 481;
            }

            return new ProjectileViewEntry
            {
                Root = obj,
                VisualTransform = visualTr,
                StarSpinTransform = starSpin,
                FollowsFlightAngle = followsFlightAngle
            };
        }

        // Use a fixed phase per unit. Neighbours keep their relative position through
        // attacks, deaths and changes in crowd size, without touching simulation RNG.
        private static float InfantryShift(BattleUnitState unit)
        {
            switch (unit.Ability)
            {
                case UnitAbility.Mingjian:
                case UnitAbility.Xintao:
                case UnitAbility.Tanghuang:
                case UnitAbility.Predator:
                case UnitAbility.Gatherer:
                case UnitAbility.Breeder:
                    uint phase = unchecked((uint)unit.UnitId * 0x9E3779B9u);
                    return ((phase >> 16) / 65535f - .5f) * .36f;
                default: return 0f;
            }
        }

        public float UnitDisplayShift(int unitId) =>
            _unitViews.TryGetValue(unitId, out var view) ? view.DisplayShift : 0f;

        public Vector2 DamageTextOffset(int unitId)
        {
            if (_unitViews.TryGetValue(unitId, out var view))
                return new Vector2(view.DisplayShift, view.DamageAnchorY);
            // A newly split troop can take damage before its first LateUpdate.
            if (_sim != null)
            {
                foreach (var unit in _sim.Units)
                    if (unit.UnitId == unitId)
                        return new Vector2(InfantryShift(unit), DamageAnchorHeight(unit, AttachmentScale(unit)));
            }
            return Vector2.up * .86f;
        }

        // Fixed torso points relative to the feet. Neither stacked HP bars nor
        // an animated weapon's bounds should change where a hit appears.
        private static float DamageAnchorHeight(BattleUnitState unit, float fit)
        {
            switch (unit.Ability)
            {
                case UnitAbility.Maritus: return MaritusAltitude + 1.72f * fit;
                case UnitAbility.Xinxing: return 1.68f * fit;
                case UnitAbility.Tanghuang: return 1.48f * fit;
                case UnitAbility.Breeder: return 1.24f * fit;
                case UnitAbility.Xintao: return 1.13f * fit;
                case UnitAbility.Relic: return .39f * fit;
                default: return .86f * fit;
            }
        }

        // These are the model sizes used when fitting the authored emitters. New
        // spawns must agree with units already on screen after a live adjustment.
        private static float AttachmentScale(BattleUnitState unit)
        {
            float model = unit.Definition.visualScale;
            switch (unit.Ability)
            {
                case UnitAbility.Mingjian: return model / .432f;
                case UnitAbility.Xintao: return model / .387f;
                case UnitAbility.Xinxing: return model / .549f;
                case UnitAbility.Tanghuang:
                case UnitAbility.Predator:
                case UnitAbility.Gatherer: return model / .45f;
                case UnitAbility.Breeder: return model / .495f;
                case UnitAbility.Maritus: return model / .51f;
                case UnitAbility.Relic:
                    switch (unit.Definition.unitId)
                    {
                        case "enemy_1196_msfyin_2": return model / .657f;
                        case "enemy_1202_msfzhi_2": return model / .585f;
                        case "enemy_1210_msfden_2": return model / .828f;
                        case "enemy_1208_msfji_2": return model / .783f;
                    }
                    break;
            }
            return 1f;
        }

        private static float RestMeterHeight(BattleUnitState u, float scale, float fit)
        {
            // Keep a constant clearance over each standing silhouette. Weapon
            // arcs and neighbours never displace the bar, even when paused.
            const float gap = .23f;
            if (u.IsMaritus) return MaritusAltitude + 3.84f * fit + gap;
            if (u.Ability == UnitAbility.Xinxing) return 3.08f * fit + gap;
            if (u.Ability == UnitAbility.Tanghuang || u.Ability == UnitAbility.Breeder)
                return 2.67f * fit + gap;
            bool spine = u.Definition.spineAnimationMap != null && u.Definition.spineAnimationMap.skeletonDataAsset != null;
            float height = spine && (u.IsSkull || u.IsKnight || u.Ability == UnitAbility.Eblana || u.Ability == UnitAbility.Zaaro)
                ? 4.72f * scale : spine ? Mathf.Max(2.90f, 3.85f * scale) : 1.50f * scale;
            if (u.Ability == UnitAbility.FlameGuard || u.Ability == UnitAbility.Eblana) height += .29f;
            if (u.Ability == UnitAbility.FamilyCar) height -= .31f;
            return u.IsCleaner ? 4.66f * scale : height;
        }

        private bool SyncUnitScale(UnitViewEntry entry, BattleUnitState unit)
        {
            if (entry.IsDying || unit.Definition == null) return false;
            float scale = Mathf.Max(_sim.HasEpisodeThreeFactions ? .1f : .3f, unit.Definition.visualScale) * UnitVisualFactory.BattleUnitScaleMultiplier;
            if (Mathf.Approximately(entry.VisualScale, scale)) return false;
            float ratio = scale / entry.VisualScale;
            entry.VisualScale = scale;
            entry.AttachmentScale = AttachmentScale(unit);
            entry.DamageAnchorY = DamageAnchorHeight(unit, entry.AttachmentScale);
            if (entry.Visual is IScalableUnitVisual model) model.SetVisualScale(scale);
            entry.GroundShadowBaseScale.x *= ratio;
            entry.GroundShadowBaseScale.y *= ratio;
            entry.GroundShadow.transform.localScale = entry.GroundShadowBaseScale;
            entry.RestBarY = RestMeterHeight(unit, scale, entry.AttachmentScale);
            if (!_sim.HasEpisodeThreeFactions) return true;

            // Resize live particles without re-emitting them. Keep the floating
            // pivot fixed and leave world-space areas and meter icons alone.
            float pivot = unit.IsMaritus ? MaritusAltitude : 0;
            void Resize(GameObject fx)
            {
                if (fx == null) return;
                var node = fx.transform;
                node.localScale *= ratio;
                node.localPosition = Vector3.up * pivot + (node.localPosition - Vector3.up * pivot) * ratio;
            }
            Resize(entry.RelicGlow);
            Resize(entry.LampConcealFx);
            Resize(entry.PrimaryFx);
            Resize(entry.SecondaryFx);
            Resize(entry.AuraFx);
            Resize(entry.Passenger);
            Resize(entry.Evolution);
            Resize(entry.EvolutionMark);
            Resize(entry.WeaponFx);
            if (entry.BrokenBlades != null)
                foreach (var blade in entry.BrokenBlades) Resize(blade);
            foreach (var burst in _bursts)
            {
                if (burst.Owner != entry || burst.Root == null) continue;
                burst.Root.transform.localScale *= ratio;
                burst.Offset = Vector3.up * pivot + (burst.Offset - Vector3.up * pivot) * ratio;
            }
            return true;
        }

        private UnitViewEntry CreateUnitEntry(BattleUnitState u)
        {
            IUnitVisual visual = UnitVisualFactory.CreateVisual(transform, u.Definition, u.Side);
            if (u.IsBlade) visual.SetFacing(-u.ForwardDirection);
            visual.PlayMove();

            Transform root = visual.RootObject.transform;

            bool isBoss = !u.IsRelic && u.Definition != null && (u.Definition.tier >= 4 || u.Definition.archetype == UnitArchetype.Boss);
            bool isShield = u.Definition != null && u.Definition.archetype == UnitArchetype.ShieldTank;
            float unitScale = Mathf.Max(_sim.HasEpisodeThreeFactions ? .1f : .3f, u.Definition.visualScale) * UnitVisualFactory.BattleUnitScaleMultiplier;
            float fit = AttachmentScale(u);

            // Official Arknights soft elliptical ground contact shadow beneath every unit's feet (scaled proportionally to 1.2x battle units)
            Sprite shadowSp = unitGroundShadowSprite != null ? unitGroundShadowSprite : GetFallbackShadowSprite();
            GameObject shadowGo = new GameObject("UnitGroundShadow");
            shadowGo.transform.SetParent(root, false);
            shadowGo.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            shadowGo.layer = BattleBackgroundLayer;
            SpriteRenderer shadowSr = shadowGo.AddComponent<SpriteRenderer>();
            shadowSr.sprite = shadowSp;
            shadowSr.enabled = u.IsCleaner || u.IsRelic || !u.IsSummon;
            if (u.IsBlade && _bladeTrail != null && !_bossFx.ContainsKey(BladeFx + "move_01")) AttachBladeTrail(root);
            shadowSr.color = new Color(1f, 1f, 1f, u.IsRelic ? .27f : u.IsMaritus ? .34f : isBoss ? 0.64f : 0.56f);
            shadowSr.sortingOrder = 14;
            Bounds shB = shadowSp.bounds;
            float targetShadowW = (u.IsRelic ? .74f : isBoss ? 2.25f : isShield ? 1.55f : 1.18f) * UnitVisualFactory.BattleUnitScaleMultiplier * fit;
            float targetShadowH = targetShadowW * 0.30f;
            Vector3 shadowScale = new Vector3(
                targetShadowW / Mathf.Max(0.01f, shB.size.x),
                targetShadowH / Mathf.Max(0.01f, shB.size.y),
                1f);
            shadowGo.transform.localScale = shadowScale;

            bool showHealth = isBoss || u.IsCleaner || (u.Definition != null && u.Definition.tier == 3 && !u.IsSummon);
            float hpBarY = RestMeterHeight(u, unitScale, fit);
            float barWidth = isBoss ? 2.54f : u.IsCleaner ? 1.78f : 1.38f;
            float barHeight = isBoss ? .14f : u.IsCleaner ? .102f : .086f;
            SpriteRenderer hpFrame = null, hpWell = null, hpTrail = null, hpFill = null;
            SpriteRenderer shieldFill = null;
            if (showHealth)
            {
                Color accent = u.Side == FactionSide.Left ? _leftHpColor : _rightHpColor;
                if (_unitMeterMaterial != null)
                {
                    // A complete meter is one sprite so a second unit's fill or
                    // damage trail cannot paint through the front unit's well.
                    barHeight = isBoss ? .166f : .117f;
                    hpFill = MeterLayer(root, "HpBar", hpBarY, barWidth + MeterPadding, barHeight + MeterPadding,
                        accent, isBoss ? 501 : 500);
                    hpFill.sharedMaterial = _unitMeterMaterial;
                }
                else
                {
                    hpFrame = MeterLayer(root, "HpFrame", hpBarY, barWidth + FramePadding, barHeight + FramePadding, BarFrameColor, 497);
                    hpWell = MeterLayer(root, "HpWell", hpBarY, barWidth, barHeight, BarWellColor, 498);
                    hpTrail = MeterLayer(root, "HpTrail", hpBarY, barWidth, barHeight, HpTrailColor, 499);
                    hpFill = MeterLayer(root, "HpBar", hpBarY, barWidth, barHeight, accent, 500);
                }
                if (isBoss)
                {
                    shieldFill = MeterLayer(root, "ShieldBar", hpBarY + ShieldOffset, barWidth, .035f, ShieldBarColor, 502);
                }
            }

            return new UnitViewEntry
            {
                Visual = visual,
                AttachmentScale = fit,
                DamageAnchorY = DamageAnchorHeight(u, fit),
                DisplayShift = _sim.HasEpisodeThreeFactions ? InfantryShift(u) : 0f,
                GroundShadow = shadowSr,
                GroundShadowBaseScale = shadowScale,
                HpFrame = hpFrame,
                HpWell = hpWell,
                HpTrail = hpTrail,
                HpFill = hpFill,
                ShieldFill = shieldFill,
                BarWidth = barWidth,
                BarHeight = barHeight,
                BarY = hpBarY,
                RestBarY = hpBarY,
                DisplayTrailRatio = 1f,
                LastHpRatio = 1f,
                LastPhase = UnitActionPhase.Move,
                LastAttackCycle = 0,
                IsBoss = isBoss,
                Relic = u.IsRelic,
                VisualScale = unitScale
            };
        }

        private const float TowerBarHeight = .126f;
        private const float FramePadding = .024f;
        private const float ShieldOffset = .13f;
        private const float MeterPadding = .16f;
        private static readonly int MeterState = Shader.PropertyToID("_Meter");
        private Material _unitMeterMaterial;
        private MaterialPropertyBlock _meterState;

        private static SpriteRenderer MeterLayer(Transform root, string name, float y, float width,
            float height, Color color, int order)
        {
            var go = new GameObject(name) { layer = BattleVfxLayer };
            go.transform.SetParent(root, false);
            go.transform.localPosition = Vector3.up * y;
            go.transform.localScale = new Vector3(width, height, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = GetWhiteSprite();
            sr.sortingOrder = order;
            sr.color = color;
            return sr;
        }

        private void PlaceBar(UnitViewEntry entry, bool fractured, float dt, bool burning, bool shielded, bool resized)
        {
            Vector3 pos = entry.LastWorldPos;
            float width = entry.BarWidth + .10f;
            float halfHeight = entry.IsBoss ? ShieldOffset + .035f : entry.BarHeight * .5f + .04f;
            if (_sim.HasEpisodeThreeFactions && entry.IsBoss && !shielded)
                halfHeight = .09f;
            if (burning) halfHeight = Mathf.Max(halfHeight, .21f);
            var area = new Rect(pos.x - width * .5f, pos.y + entry.RestBarY - halfHeight, width, 2f * halfHeight);
            if (burning) area.xMin -= .47f;
            if (fractured) area.xMax += .55f;
            if (_sim.HasEpisodeThreeFactions)
            {
                // Reserve text space only. The meter stays on the unit's root.
                _barBounds.Add(area);
                SetBarHeight(entry, entry.RestBarY);
                return;
            }
            // Preserve the stacked layout in the original episodes.
            for (int row = 0; row < 5; ++row)
            {
                float y = area.y;
                foreach (var other in _barBounds)
                    if (area.Overlaps(other)) y = Mathf.Max(y, other.yMax + .015f);
                if (y == area.y) break;
                area.y = y;
            }
            float cap = _sim.SingleLine ? 4.66f : entry.RestBarY + .75f;
            float target = Mathf.Min(area.y + halfHeight - pos.y, cap);
            // A live edit can be applied while paused. Only crowd movement needs easing.
            float height = resized ? target : Mathf.Max(target, Mathf.MoveTowards(entry.BarY, target, dt * 1.8f));
            area.y = pos.y + height - halfHeight;
            if (_sim.SingleLine && height > target)
            {
                foreach (var other in _barBounds)
                {
                    if (!area.Overlaps(other)) continue;
                    height = target;
                    area.y = pos.y + target - halfHeight;
                    break;
                }
            }
            _barBounds.Add(area);
            SetBarHeight(entry, height);
        }

        private static void SetBarHeight(UnitViewEntry entry, float height)
        {
            if (Mathf.Approximately(entry.BarY, height)) return;
            float delta = height - entry.BarY;
            entry.BarY = height;
            if (entry.HpFrame != null) entry.HpFrame.transform.localPosition = Vector3.up * height;
            if (entry.HpWell != null) entry.HpWell.transform.localPosition = Vector3.up * height;
            if (entry.HpFill != null) entry.HpFill.transform.localPosition += Vector3.up * delta;
            if (entry.Fracture != null) entry.Fracture.transform.localPosition += Vector3.up * delta;
            if (entry.StunFx != null) entry.StunFx.transform.localPosition += Vector3.up * delta;
        }

        public float CombatTextHeight(int unitId)
        {
            if (!_unitViews.TryGetValue(unitId, out var entry)) return 2.16f;
            float height = entry.HpFill != null ? entry.BarY + .37f : 2.16f * entry.AttachmentScale;
            var origin = entry.LastWorldPos;
            foreach (var bar in _barBounds)
            {
                // Include the first sideways popup lane when checking a taller neighbour.
                if (origin.x < bar.xMin - .85f || origin.x > bar.xMax + .85f) continue;
                float distance = bar.yMax - origin.y - height;
                if (distance > -.3f && distance < 1.65f) height = bar.yMax - origin.y + .30f;
            }
            return _sim != null && _sim.SingleLine ? Mathf.Min(height, 4.84f) : height;
        }

        private static void SetUnitBarsVisible(UnitViewEntry entry, bool visible)
        {
            if (entry.HpFrame != null) entry.HpFrame.enabled = visible;
            if (entry.HpWell != null) entry.HpWell.enabled = visible;
            if (entry.HpTrail != null) entry.HpTrail.enabled = visible;
            if (entry.HpFill != null) entry.HpFill.enabled = visible;
            if (entry.ShieldFill != null) entry.ShieldFill.enabled = visible;
        }

        private void UpdateUnitBars(UnitViewEntry entry, BattleUnitState u, float dt)
        {
            if (entry.HpFill == null && entry.ShieldFill == null) return;

            float hpRatio = u.Reviving ? u.RevivalFraction : u.MaxHp > 0f ? Mathf.Clamp01(u.CurrentHp / u.MaxHp) : 0f;
            if (hpRatio < entry.LastHpRatio - 0.001f)
            {
                entry.TrailHoldTimer = 0.11f;
            }
            else if (hpRatio > entry.DisplayTrailRatio)
            {
                entry.DisplayTrailRatio = hpRatio;
            }
            entry.LastHpRatio = hpRatio;

            if (entry.TrailHoldTimer > 0f)
            {
                entry.TrailHoldTimer = Mathf.Max(0f, entry.TrailHoldTimer - dt);
            }
            else if (entry.DisplayTrailRatio > hpRatio)
            {
                entry.DisplayTrailRatio = Mathf.MoveTowards(entry.DisplayTrailRatio, hpRatio, dt * 0.90f);
            }

            bool alive = u.IsAlive && !u.IsEmber;
            if (entry.HpFrame != null) entry.HpFrame.enabled = alive;
            if (entry.HpWell != null) entry.HpWell.enabled = alive;
            if (entry.HpTrail != null)
            {
                entry.HpTrail.enabled = alive && entry.DisplayTrailRatio > hpRatio + 0.005f;
                ApplyLeftAnchoredBar(entry.HpTrail, entry.BarWidth, entry.BarHeight, entry.DisplayTrailRatio, entry.BarY);
            }
            if (entry.HpFill != null)
            {
                entry.HpFill.enabled = alive;
                entry.HpFill.color = u.Reviving ? new Color(1f, 0.25f, 0.45f) :
                    u.Side == FactionSide.Left ? _leftHpColor : _rightHpColor;
                if (_unitMeterMaterial != null)
                {
                    _meterState.SetVector(MeterState, new Vector4(hpRatio, entry.DisplayTrailRatio, entry.BarWidth, entry.BarHeight));
                    entry.HpFill.SetPropertyBlock(_meterState);
                }
                else ApplyLeftAnchoredBar(entry.HpFill, entry.BarWidth, entry.BarHeight, hpRatio, entry.BarY);
            }

            float shieldRatio = u.MaxShield > 0f ? Mathf.Clamp01(u.CurrentShield / u.MaxShield) : 0f;
            if (entry.ShieldFill != null)
            {
                entry.ShieldFill.enabled = alive && u.CurrentShield > 0f;
                ApplyLeftAnchoredBar(entry.ShieldFill, entry.BarWidth, .035f, shieldRatio, entry.BarY + ShieldOffset);
            }
        }

        private static void ApplyLeftAnchoredBar(SpriteRenderer sr, float fullWidth, float height, float ratio,
            float? fixedLocalY = null)
        {
            if (sr == null) return;
            float clamped = Mathf.Clamp01(ratio);
            float w = fullWidth * clamped;
            Vector3 p = sr.transform.localPosition;
            float y = fixedLocalY.HasValue ? fixedLocalY.Value : p.y;
            sr.transform.localPosition = new Vector3(-fullWidth * 0.5f + w * 0.5f, y, p.z);
            sr.transform.localScale = new Vector3(w, height, 1f);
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

            // Main HD native 3D-rendered L-44 Gramophone sprite (scaled proportionally for 62% battle view, zero scale pulsing)
            GameObject bodyGo = new GameObject("L44_Body");
            bodyGo.transform.SetParent(pivotGo.transform, false);
            bodyGo.layer = BattleUnitLayer;
            SpriteRenderer bodySr = bodyGo.AddComponent<SpriteRenderer>();
            if (bodySprite != null)
            {
                bodySr.sprite = bodySprite;
                bodySr.color = Color.white;
                Bounds b = bodySprite.bounds;
                float s = 4.05f / Mathf.Max(0.01f, b.size.y);
                bodyGo.transform.localScale = new Vector3(s, s, 1f);
                bodyGo.transform.localPosition = new Vector3(0f, 1.74f, 0f);
            }
            else
            {
                bodySr.sprite = white;
                bodySr.color = coreColor;
                bodyGo.transform.localScale = new Vector3(1.65f, 3.25f, 1f);
                bodyGo.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            }
            bodySr.sortingOrder = 185;

            // Dual tilted 3D-perspective holographic spinning halo rings around the Gramophone acoustic head
            Sprite resolvedHalo = haloRingSprite != null ? haloRingSprite : GetSparkSprite();
            Bounds hb = resolvedHalo.bounds;
            float haloWorldUnit = Mathf.Max(0.01f, Mathf.Max(hb.size.x, hb.size.y));

            GameObject primaryTilt = new GameObject("HaloPrimaryTilt");
            primaryTilt.transform.SetParent(pivotGo.transform, false);
            primaryTilt.transform.localPosition = new Vector3(0f, 2.72f, 0f);
            primaryTilt.transform.localRotation = Quaternion.Euler(64f, 0f, faceLeft ? 8f : -8f);
            primaryTilt.layer = BattleVfxLayer;

            GameObject primarySpin = new GameObject("HaloPrimarySpin");
            primarySpin.transform.SetParent(primaryTilt.transform, false);
            primarySpin.layer = BattleVfxLayer;
            float primaryScale = 2.56f / haloWorldUnit;
            primarySpin.transform.localScale = Vector3.one * primaryScale;
            SpriteRenderer primarySr = primarySpin.AddComponent<SpriteRenderer>();
            primarySr.sprite = resolvedHalo;
            primarySr.color = haloRingSprite != null ? new Color(1f, 1f, 1f, 0.90f) : coreColor;
            primarySr.sortingOrder = 188;

            GameObject secondaryTilt = new GameObject("HaloSecondaryTilt");
            secondaryTilt.transform.SetParent(pivotGo.transform, false);
            secondaryTilt.transform.localPosition = new Vector3(0f, 2.44f, 0f);
            secondaryTilt.transform.localRotation = Quaternion.Euler(66f, 0f, faceLeft ? -5f : 5f);
            secondaryTilt.layer = BattleVfxLayer;

            GameObject secondarySpin = new GameObject("HaloSecondarySpin");
            secondarySpin.transform.SetParent(secondaryTilt.transform, false);
            secondarySpin.layer = BattleVfxLayer;
            float secondaryScale = 1.92f / haloWorldUnit;
            secondarySpin.transform.localScale = Vector3.one * secondaryScale;
            SpriteRenderer secondarySr = secondarySpin.AddComponent<SpriteRenderer>();
            secondarySr.sprite = resolvedHalo;
            secondarySr.color = haloRingSprite != null ? new Color(1f, 1f, 1f, 0.72f) : coreColor;
            secondarySr.sortingOrder = 186;

            // 6 rising square energy motes
            const int moteCount = 6;
            Transform[] motes = new Transform[moteCount];
            SpriteRenderer[] moteRenderers = new SpriteRenderer[moteCount];
            float[] motePhases = new float[moteCount];
            for (int i = 0; i < moteCount; i++)
            {
                GameObject mGo = new GameObject("EnergyMote_" + i);
                mGo.transform.SetParent(pivotGo.transform, false);
                mGo.transform.localScale = Vector3.one * (0.11f + (i % 2) * 0.03f);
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

            const float towerBarW = 2.15f;
            const float towerBarY = 3.98f;
            var meters = root.transform;
            var hpFrameSr = MeterLayer(meters, "TowerHpFrame", towerBarY, towerBarW + FramePadding, TowerBarHeight + FramePadding, BarFrameColor, 509);
            MeterLayer(meters, "TowerHpWell", towerBarY, towerBarW, TowerBarHeight, BarWellColor, 510);
            var hpTrailSr = MeterLayer(meters, "TowerHpTrail", towerBarY, towerBarW, TowerBarHeight, HpTrailColor, 511);
            var hpFillSr = MeterLayer(meters, "TowerHpFill", towerBarY, towerBarW, TowerBarHeight, coreColor, 512);

            // Golden 500-HP emergency purge threshold notch (at 20% of 2500 HP)
            GameObject notch = new GameObject("PurgeThresholdNotch");
            notch.transform.SetParent(meters, false);
            notch.transform.localPosition = new Vector3(-towerBarW * 0.5f + towerBarW * 0.20f, towerBarY, 0f);
            notch.transform.localScale = new Vector3(.023f, .15f, 1f);
            notch.layer = BattleVfxLayer;
            SpriteRenderer notchSr = notch.AddComponent<SpriteRenderer>();
            notchSr.sprite = white;
            notchSr.color = new Color(1.00f, 0.84f, 0.30f, 0.95f);
            notchSr.sortingOrder = 513;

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
                HpFrameRenderer = hpFrameSr,
                HpTrailRenderer = hpTrailSr,
                HpFillRenderer = hpFillSr,
                PurgeNotchObj = notch,
                HpBarWidth = towerBarW,
                CurrentHpRatio = 1f,
                TrailHpRatio = 1f,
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

        private Material CreateAlphaTrailMaterial(Texture2D tex)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) return null;

            Material mat = new Material(shader);
            mat.name = "MT_ArknightsAlphaTrail_Runtime";
            if (tex != null) mat.mainTexture = tex;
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

        private static Sprite GetFallbackShadowSprite()
        {
            if (_sharedFallbackShadowSprite != null) return _sharedFallbackShadowSprite;
            const int w = 64;
            const int h = 32;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            float rx = (w - 1) * 0.5f;
            float ry = (h - 1) * 0.5f;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = (x - rx) / rx;
                    float dy = (y - ry) / ry;
                    float d2 = dx * dx + dy * dy;
                    float a = d2 < 1f ? Mathf.Pow(1f - d2, 1.6f) * 0.85f : 0f;
                    tex.SetPixel(x, y, new Color(0.05f, 0.06f, 0.08f, a));
                }
            }
            tex.Apply();
            _sharedFallbackShadowSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), w);
            return _sharedFallbackShadowSprite;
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
