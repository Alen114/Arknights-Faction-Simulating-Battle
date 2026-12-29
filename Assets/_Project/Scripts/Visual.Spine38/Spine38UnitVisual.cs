using System.Collections.Generic;
using UnityEngine;
using Spine;
using Spine.Unity;
using ArknightsPlinko.Core;
using ArknightsPlinko.Battle;
using ArknightsPlinko.Data;
using ArknightsPlinko.Visual;

namespace ArknightsPlinko.Visual.Spine38
{
    public sealed class Spine38UnitVisual : MonoBehaviour, IUnitVisual, ICombatVisual, ITerraMount, IFormationVisual, IEpisodeThreeVisual, IScalableUnitVisual
    {
        private const int BattleUnitLayer = 13;

        private static readonly HashSet<string> WarnedMissingAnims = new HashSet<string>();
        private static readonly Dictionary<Material, Material> SharedDeathMaterialCache = new Dictionary<Material, Material>();
        private static readonly int PropDarken = Shader.PropertyToID("_Darken");
        private static readonly int PropDissolve = Shader.PropertyToID("_Dissolve");
        private static readonly int PropFadeAlpha = Shader.PropertyToID("_FadeAlpha");
        private static readonly int PropDissolveTex = Shader.PropertyToID("_DissolveTex");
        private static Sprite _sharedAuraRingSprite;

        private Transform _skeletonTransform;
        private SkeletonAnimation _skeletonAnim;
        private MeshRenderer _meshRenderer;
        private SpriteRenderer _buffAuraRenderer;
        private MaterialPropertyBlock _deathMpb;
        private SpineAnimationMapSO _map;
        private float _scale = 1f;
        private float _dieClipDuration = 0.55f;
        private bool _hasImpactOffset;
        private float _impactOffsetSeconds;
        private bool _isDead;
        private bool _usingDissolveShader;
        private bool _buffActive;
        private bool _palsied;
        private float _hitReactTimer;
        private float _hitReactDuration = 0.09f;
        private int _hitReactDir = 1;
        private float _hitReactOffset = 0.08f;
        private Color _buffColor = new Color(1f, 0.35f, 0.25f, 0.85f);

        public GameObject RootObject => gameObject;
        public float DieClipDuration => _dieClipDuration;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterWithFactory()
        {
            UnitVisualFactory.RegisterSpineProvider(CreateInstance, ResolveImpactSecondsFromAsset);
            UnitStandeeRegistry.Register(CreateSpineIdleStandee);
        }

        private static GameObject CreateSpineIdleStandee(
            Transform parent, UnitDefinitionSO def, int layer, float targetHeight, int sortingOrder, bool faceLeft)
        {
            if (def == null || def.spineAnimationMap == null) return null;
            SkeletonDataAsset dataAsset = def.spineAnimationMap.skeletonDataAsset as SkeletonDataAsset;
            if (dataAsset == null) return null;

            GameObject go = new GameObject("SpineStandee_" + def.unitId);
            go.transform.SetParent(parent, false);
            go.layer = layer;

            SkeletonAnimation skelAnim = SkeletonAnimation.AddToGameObject(go, dataAsset);
            if (skelAnim == null)
            {
                Destroy(go);
                return null;
            }

            skelAnim.Initialize(true);
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sortingOrder = sortingOrder;
            }

            float standeeScale = Mathf.Clamp(targetHeight * 0.34f, 0.26f, 0.44f);
            float dir = faceLeft ? -1f : 1f;
            if (def.spineAnimationMap.defaultFacesLeft) dir = -dir;
            go.transform.localScale = new Vector3(dir * standeeScale, standeeScale, 1f);

            if (skelAnim.Skeleton != null && skelAnim.AnimationState != null)
            {
                string idle = def.spineAnimationMap.idleAnimation;
                Spine.Animation anim = !string.IsNullOrEmpty(idle) ? skelAnim.Skeleton.Data.FindAnimation(idle) : null;
                if (anim != null)
                {
                    skelAnim.AnimationState.SetAnimation(0, anim, true);
                }
            }

            return go;
        }

        private static IUnitVisual CreateInstance(Transform parent, UnitDefinitionSO def)
        {
            if (def == null || def.spineAnimationMap == null || !(def.spineAnimationMap.skeletonDataAsset is SkeletonDataAsset))
            {
                return null;
            }

            GameObject go = new GameObject("SpineUnit_" + def.unitId);
            go.transform.SetParent(parent, false);
            return go.AddComponent<Spine38UnitVisual>();
        }

        private static float? ResolveImpactSecondsFromAsset(UnitDefinitionSO def)
        {
            if (def == null || def.spineAnimationMap == null) return null;
            SkeletonDataAsset asset = def.spineAnimationMap.skeletonDataAsset as SkeletonDataAsset;
            if (asset == null) return null;
            SkeletonData data = asset.GetSkeletonData(true);
            if (data == null) return null;

            return ExtractImpactOffset(data, def.spineAnimationMap.attackAnimation, def.spineAnimationMap.impactEventName);
        }

        public void Initialize(UnitDefinitionSO def, FactionSide side)
        {
            gameObject.layer = BattleUnitLayer;
            _ability = def != null ? def.ability : UnitAbility.None;
            _drone = def != null && def.ability == UnitAbility.SponsorDrone;
            _summon = _drone || (def != null && def.ability == UnitAbility.BloodBlade);
            _map = def != null ? def.spineAnimationMap : null;
            _scale = (def != null ? Mathf.Max(0.1f, def.visualScale) : 1f) * UnitVisualFactory.BattleUnitScaleMultiplier;
            _hasImpactOffset = false;
            _impactOffsetSeconds = 0f;
            _isDead = false;
            _palsied = false;
            _buffActive = false;
            _buffColor = side == FactionSide.Left
                ? new Color(1.00f, 0.32f, 0.24f, 0.85f)
                : new Color(1.00f, 0.78f, 0.22f, 0.85f);

            SkeletonDataAsset dataAsset = _map != null ? _map.skeletonDataAsset as SkeletonDataAsset : null;
            if (dataAsset == null)
            {
                return;
            }

            // Ground aura ring beneath feet so Buffs look vivid without darkening original Spine colors
            GameObject auraGo = new GameObject("BuffAuraRing");
            auraGo.transform.SetParent(transform, false);
            auraGo.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            auraGo.transform.localScale = new Vector3(2.2f * _scale, 0.56f * _scale, 1f);
            auraGo.layer = BattleUnitLayer;
            _buffAuraRenderer = auraGo.AddComponent<SpriteRenderer>();
            _buffAuraRenderer.sprite = GetSharedAuraRingSprite();
            _buffAuraRenderer.color = _buffColor;
            _buffAuraRenderer.sortingOrder = 15;
            _buffAuraRenderer.enabled = false;

            GameObject skeletonGo = new GameObject("Skeleton");
            skeletonGo.transform.SetParent(transform, false);
            skeletonGo.layer = BattleUnitLayer;
            _skeletonTransform = skeletonGo.transform;
            _skeletonTransform.localPosition = ModelOrigin;

            _skeletonAnim = SkeletonAnimation.AddToGameObject(skeletonGo, dataAsset);
            _meshRenderer = skeletonGo.GetComponent<MeshRenderer>();

            if (_skeletonAnim != null)
            {
                _skeletonAnim.Initialize(true);
                if (_skeletonAnim.Skeleton != null)
                {
                    float? impact = ExtractImpactOffset(_skeletonAnim.Skeleton.Data, _map.attackAnimation, _map.impactEventName);
                    _hasImpactOffset = impact.HasValue;
                    _impactOffsetSeconds = impact ?? 0f;
                }
            }

            SetFacing(side == FactionSide.Left ? 1 : -1);
            PlayIdle();
        }

        public void SetVisualScale(float scale)
        {
            _scale = scale;
            if (_skeletonTransform == null) return;
            float facing = Mathf.Sign(_skeletonTransform.localScale.x);
            _skeletonTransform.localScale = new Vector3(facing * scale, scale, 1f);
        }

        public void SetFacing(int direction)
        {
            float flip = direction >= 0 ? 1f : -1f;
            if (_map != null && _map.defaultFacesLeft) flip = -flip;
            if (_skeletonTransform != null)
            {
                _skeletonTransform.localScale = new Vector3(flip * _scale, _scale, 1f);
            }
        }

        private bool _secondForm, _ember, _emberBlocked, _unload;
        private UnitAbility _ability;
        // Only the Spine mesh floats. The shadow, spawn origin and lane remain on the floor.
        private Vector3 ModelOrigin => _ability == UnitAbility.Maritus ?
            Vector3.up * BattleScenePresenter.MaritusAltitude : Vector3.zero;
        private float _lastFollowX = float.NaN;
        private float _followHold;
        private bool _following;
        private bool _returning;
        private bool _summon, _drone;
        private bool _enraged, _kindled;
        private int _reviveStep;
        private AttackMode _mode;
        private Color _tint = Color.white;
        private string IdleClip => _kindled ? "Idle_b" : _secondForm ? "B_Idle" : _map.idleAnimation;

        public Vector2 BodySize => _meshRenderer != null ? (Vector2)_meshRenderer.bounds.size : Vector2.zero;

        public bool TryGetAnchor(string name, out Vector3 world)
            => TryGetMount(name, out world, out _);

        public bool TryGetMount(string name, out Vector3 world, out float localAngle)
        {
            var bone = _skeletonAnim?.Skeleton?.FindBone(name);
            localAngle = bone?.WorldRotationX ?? 0;
            world = bone == null ? transform.position :
                _skeletonTransform.TransformPoint(new Vector3(bone.WorldX, bone.WorldY, 0));
            // Inactive form bones can be parked far outside the battlefield.
            return bone != null && (world - transform.position).sqrMagnitude < 36f * Mathf.Max(1f, _scale * _scale);
        }

        public void SyncCombat(BattleUnitState unit)
        {
            if (_isDead || _skeletonAnim == null || _skeletonAnim.Skeleton == null) return;
            _mode = unit.Mode;
            if (unit.IsMaritus)
            {
                // A render frame can land between two simulation ticks. Do not
                // restart Idle and Move in alternation at high frame rates.
                _followHold = !float.IsNaN(_lastFollowX) && !Mathf.Approximately(unit.X, _lastFollowX)
                    ? .12f : Mathf.Max(0, _followHold - Time.deltaTime);
                bool moving = _followHold > 0;
                if (_secondForm != unit.MaritusPhaseTwo || moving != _following || float.IsNaN(_lastFollowX))
                {
                    _following = moving;
                    _secondForm = unit.MaritusPhaseTwo;
                    if (moving) PlayMove();
                    else PlayIdle();
                }
                _lastFollowX = unit.X;
            }
            else _secondForm = unit.SecondForm;
            if (_kindled != unit.Kindled)
            {
                _kindled = unit.Kindled;
                _skeletonAnim.AnimationState.ClearTracks();
                _skeletonAnim.Skeleton.SetToSetupPose();
            }
            _unload = unit.Ability == UnitAbility.FamilyCar && unit.CarEngaged;
            if (unit.IsEmber != _ember)
            {
                _ember = unit.IsEmber;
                _skeletonAnim.AnimationState.ClearTracks();
                _skeletonAnim.Skeleton.SetToSetupPose();
                _returning = false;
                if (_ember)
                {
                    _emberBlocked = unit.EmberBlocked;
                    string loop = _emberBlocked ? "Idle_2" : "Move_2";
                    if (_skeletonAnim.Skeleton.Data.FindAnimation("Start") != null &&
                        _skeletonAnim.Skeleton.Data.FindAnimation(loop) != null && TrySetAnimation("Start", false))
                        _skeletonAnim.AnimationState.AddAnimation(0, loop, true, 0f);
                    else TrySetAnimation(loop, true);
                }
                else if (unit.IsAlive) TrySetAnimation(_map.moveAnimation, true);
            }
            if (_ember && !_returning && unit.IsAlive && !unit.EmberRising && _emberBlocked != unit.EmberBlocked &&
                _skeletonAnim.AnimationState.GetCurrent(0)?.Animation?.Name != "Start")
            {
                _emberBlocked = unit.EmberBlocked;
                TrySetAnimation(_emberBlocked ? "Idle_2" : "Move_2", true);
            }
            // Finish the rise at the simulation deadline, before an immediate attack can replace it.
            if (!_returning && unit.EmberRising)
                _returning = TrySetAnimation("Revive", false);
            _tint = unit.Hidden && unit.ConcealRemaining > 0f ? new Color(1f, 1f, 1f, .46f) :
                unit.Hidden && !unit.IsCleaner && !unit.IsEmber ? new Color(0.65f, 0.78f, 1f, 0.33f) :
                unit.Enraged ? new Color(1f, 0.72f, 0.65f) : Color.white;
            if (unit.PalsyRemaining > 0f && unit.CanFight)
            {
                HoldInterruptedAttack(unit);
                return;
            }
            if (_palsied)
            {
                _palsied = false;
                _skeletonTransform.localPosition = ModelOrigin;
            }
            if (_hitReactTimer <= 0f) _skeletonAnim.Skeleton.SetColor(_tint);
            bool attacking = unit.Phase == UnitActionPhase.Windup || unit.Phase == UnitActionPhase.Cooldown;
            float rate = _mode == AttackMode.Slam ? 1.2f : _mode == AttackMode.BloodShot ? 1.15f : 1f;
            _skeletonAnim.AnimationState.TimeScale = unit.Stun > 0 || unit.Sealed ? 0f : attacking ? unit.AnimationSpeed * rate : 1f;
            if (_enraged != unit.Enraged)
            {
                _enraged = unit.Enraged;
                if (unit.Phase == UnitActionPhase.Move) PlayMove();
            }
            if (!unit.Reviving) return;

            // The supplied End_2 clip changes attachments to form B and lasts 2.567 seconds.
            float revivalRate = 5f / unit.RevivalDuration;
            _skeletonAnim.AnimationState.TimeScale = revivalRate;
            float clipTime = unit.PhaseTimer * revivalRate;
            int step = clipTime < 0.5f ? 1 : clipTime < 2.4333f ? 2 : 3;
            if (step == _reviveStep) return;
            _reviveStep = step;
            if (step == 3)
            {
                // A clips park the inactive B bones far offscreen. Crossfading drags B across the lane.
                _skeletonAnim.AnimationState.ClearTracks();
                _skeletonAnim.Skeleton.SetToSetupPose();
            }
            TrySetAnimation(step == 1 ? "A_Die_Start" : step == 2 ? "A_Die_Loop" : "A_Die_End_2", step == 2);
        }

        private void HoldInterruptedAttack(BattleUnitState unit)
        {
            var state = _skeletonAnim.AnimationState;
            if (!_palsied)
            {
                _palsied = true;
                // The four animated objects have no paralysis clip. Use the
                // authored attack pose one source frame before OnAttack. The
                // cancelled event must never play when the track is released.
                if (_ability >= UnitAbility.Mingjian && _ability <= UnitAbility.Xinxing)
                {
                    state.ClearTrack(1);
                    var attack = state.SetAnimation(0, _map.attackAnimation, false);
                    attack.MixDuration = 0;
                    float impact = _hasImpactOffset ? _impactOffsetSeconds : unit.WindupSeconds;
                    attack.TrackTime = Mathf.Max(0, impact - 1f / 30f);
                    attack.AnimationLast = attack.TrackTime;
                }
                state.TimeScale = 0f;
                _skeletonAnim.Update(0f);
            }
            // Drive vibration from the simulation clock so pause, slow motion and
            // high-speed playback keep the same pose. Never move the lane root.
            _hitReactTimer = 0;
            float left = unit.PalsyRemaining;
            float x = Mathf.Cos(2f * Mathf.PI * 13f * left) * Mathf.Min(1, left / .09f);
            _skeletonTransform.localPosition = ModelOrigin + Vector3.right * (x * _scale * .15f);
            _skeletonAnim.Skeleton.SetColor(_tint);
        }

        // Presentation-only skills overlay the ordinary movement track. Simulation
        // owns cast times and targets, including skills without an OnAttack event.
        public void PlayAction(EpisodeThreeCue cue)
        {
            if (_isDead || _skeletonAnim?.Skeleton == null) return;
            var state = _skeletonAnim.AnimationState;
            if (_ability == UnitAbility.Maritus)
            {
                if (cue == EpisodeThreeCue.Link)
                {
                    state.ClearTracks();
                    _skeletonAnim.Skeleton.SetToSetupPose();
                    _secondForm = true;
                    state.SetAnimation(0, _following ? "B_Move" : "B_Idle", true);
                    // The source reborn talent uses A_Die -> Revive_Loop -> Revive_End.
                    // Shorten the visual transition only. The new links are live immediately.
                    var collapse = state.SetAnimation(1, "A_Die", false);
                    collapse.TimeScale = 2.2f;
                    var rest = state.AddAnimation(1, "Revive_Loop", false, collapse.Animation.Duration);
                    rest.TimeScale = 2.2f;
                    rest.MixDuration = .04f;
                    var rise = state.AddAnimation(1, "Revive_End", false, rest.Animation.Duration);
                    rise.TimeScale = 2.2f;
                    rise.MixDuration = .04f;
                    state.AddAnimation(1, "B_Skill_1_Begin", false, rise.Animation.Duration).MixDuration = .06f;
                    state.AddAnimation(1, "B_Skill_1_Loop", false, 0);
                    state.AddAnimation(1, "B_Skill_1_End", false, 0);
                }
                else if (cue == EpisodeThreeCue.Evolve || cue == EpisodeThreeCue.Empower)
                    state.SetAnimation(1, cue == EpisodeThreeCue.Evolve ? "A_Skill_1" : "B_Skill_2", false);
                else return;
            }
            else if (_ability == UnitAbility.Tanghuang && cue == EpisodeThreeCue.Conceal ||
                     _ability == UnitAbility.Gatherer && (cue == EpisodeThreeCue.Stress || cue == EpisodeThreeCue.Division))
            {
                var cast = state.SetAnimation(1, "Skill", false);
                if (_ability == UnitAbility.Gatherer) cast.TimeScale = 1.5f;
            }
            else return;
            state.AddEmptyAnimation(1, .08f, 0);
        }

        public void PlayMove()
        {
            if (_map == null) return;
            if (_ember) return;
            TrySetAnimation(_kindled ? "Move_b" : _secondForm ? "B_Move" : _enraged ? "Move_02" : _map.moveAnimation, true);
        }

        public void PlayIdle()
        {
            if (_map == null) return;
            TrySetAnimation(IdleClip, true);
        }

        public void PlayAttack(float attackDuration)
        {
            if (_map == null) return;
            if (_ability == UnitAbility.Tanghuang || _ability == UnitAbility.Gatherer)
                _skeletonAnim?.AnimationState?.ClearTrack(1);
            _returning = false;
            // A_Skill_End hides the B torso and moves the shared head onto form A.
            // Keep the B skeleton throughout Fear Cage, with a single howl.
            if (_mode == AttackMode.Terror && TrySetAnimation("B_Skill_Begin", false))
            {
                var state = _skeletonAnim.AnimationState;
                state.AddAnimation(0, "B_Skill_Loop", false, 5f / 30f);
                state.AddAnimation(0, "B_Skill_End", false, 20f / 30f);
                state.AddAnimation(0, IdleClip, true, 5f / 30f);
                return;
            }
            string clip = _mode == AttackMode.Kindle ? "Skill_b_3" :
                _mode == AttackMode.Dominion ? (_kindled ? "Skill_b_1" : "Skill_a_1") :
                _mode == AttackMode.Sacrifice ? (_kindled ? "Skill_b_2" : "Skill_a_2") :
                _mode == AttackMode.LeaderMelee ? (_kindled ? "Combat_b" : "Combat_a") :
                _kindled ? "Attack_b" :
                _mode == AttackMode.Slam ? "Combat" :
                _mode == AttackMode.BloodBind ? (_secondForm ? "B_Skill" : "A_Skill") :
                _secondForm ? "B_Attack" : _map.attackAnimation;
            if (TrySetAnimation(clip, false))
            {
                if (_mode == AttackMode.Kindle)
                    _skeletonAnim.AnimationState.GetCurrent(0).TrackTime = BattleUnitState.KindleStartFrame / 30f;
                if (!string.IsNullOrEmpty(IdleClip)
                    && _skeletonAnim != null
                    && _skeletonAnim.Skeleton != null
                    && _skeletonAnim.AnimationState != null)
                {
                    Spine.Animation idleAnim = _skeletonAnim.Skeleton.Data.FindAnimation(IdleClip);
                    if (idleAnim != null)
                    {
                        _skeletonAnim.AnimationState.AddAnimation(0, idleAnim, true, 0f);
                    }
                }
            }
            else
            {
                PlayIdle();
            }
        }

        public void PlayDie()
        {
            _palsied = false;
            if (_ability >= UnitAbility.Mingjian) _skeletonAnim?.AnimationState?.ClearTrack(1);
            _isDead = true;
            _buffActive = false;
            _hitReactTimer = 0f;
            _usingDissolveShader = false;
            if (_skeletonTransform != null) _skeletonTransform.localPosition = ModelOrigin;
            if (_buffAuraRenderer != null) _buffAuraRenderer.enabled = false;
            if (_skeletonAnim != null && _skeletonAnim.Skeleton != null)
            {
                _skeletonAnim.Skeleton.SetColor(Color.white);
            }

            Spine.Animation dieAnim = null;
            if (_skeletonAnim != null
                && _skeletonAnim.Skeleton != null
                && _map != null
                && !string.IsNullOrEmpty(_map.dieAnimation))
            {
                _skeletonAnim.AnimationState.TimeScale = 1f;
                // A_Die_End gets the knight back on his feet. Forced defeat must end on the fall.
                string clip = _unload || _ember || _kindled ? "Die_2" : _secondForm ? "B_Die" :
                    _ability == UnitAbility.Maritus ? "A_Die" : _map.dieAnimation;
                if (clip == "A_Die_End") clip = "A_Die_Start";
                dieAnim = _skeletonAnim.Skeleton.Data.FindAnimation(clip);
            }

            if (dieAnim != null && _skeletonAnim.AnimationState != null)
            {
                // The leader's final fall has a four-second bone track for the weapon and flames.
                _dieClipDuration = _kindled || _ability >= UnitAbility.Mingjian ? dieAnim.Duration :
                    _summon ? 0.42f : Mathf.Clamp(dieAnim.Duration, 0.42f, 0.92f);
                if (_summon) _skeletonAnim.AnimationState.TimeScale = dieAnim.Duration / _dieClipDuration;
                _skeletonAnim.AnimationState.SetAnimation(0, dieAnim, false);
            }
            else
            {
                // Keep corpse frozen on current frame so Darken -> Dissolve -> Shards still plays cleanly
                _dieClipDuration = 0.08f;
                if (_skeletonAnim != null && _skeletonAnim.AnimationState != null)
                {
                    _skeletonAnim.AnimationState.TimeScale = 0f;
                }
            }

            TryApplyDeathDissolveMaterialOverride();
        }

        public void SetDeathVisualProgress(float darken, float dissolve, float fadeAlpha)
        {
            float d = Mathf.Clamp01(darken);
            float dis = Mathf.Clamp01(dissolve);
            float a = Mathf.Clamp01(fadeAlpha);

            if (_usingDissolveShader && _meshRenderer != null)
            {
                if (_deathMpb == null) _deathMpb = new MaterialPropertyBlock();
                _meshRenderer.GetPropertyBlock(_deathMpb);
                _deathMpb.SetFloat(PropDarken, d);
                _deathMpb.SetFloat(PropDissolve, dis);
                _deathMpb.SetFloat(PropFadeAlpha, a);
                _meshRenderer.SetPropertyBlock(_deathMpb);
                return;
            }

            if (_skeletonAnim != null && _skeletonAnim.Skeleton != null)
            {
                float rgb = Mathf.Lerp(1f, 0.05f, d);
                _skeletonAnim.Skeleton.SetColor(new Color(rgb, rgb, rgb, (1f - dis) * a));
            }
        }

        private void TryApplyDeathDissolveMaterialOverride()
        {
            if (_skeletonAnim == null || _meshRenderer == null) return;
            Shader deathShader = UnitVisualFactory.DeathDissolveShader ?? Shader.Find("Arknights/SpineDeathDissolve");
            if (deathShader == null) return;

            Material[] currentMats = _meshRenderer.sharedMaterials;
            if (currentMats == null || currentMats.Length == 0) return;

            Texture2D noiseTex = UnitVisualFactory.DeathDissolveNoiseTex;
            bool appliedAny = false;
            for (int i = 0; i < currentMats.Length; i++)
            {
                Material orig = currentMats[i];
                if (orig == null) continue;
                Material overrideMat = GetOrCreateDeathMaterial(orig, deathShader, noiseTex);
                if (overrideMat != null)
                {
                    _skeletonAnim.CustomMaterialOverride[orig] = overrideMat;
                    appliedAny = true;
                }
            }

            if (appliedAny)
            {
                _usingDissolveShader = true;
                SetDeathVisualProgress(0f, 0f, 1f);
            }
        }

        private static Material GetOrCreateDeathMaterial(Material orig, Shader deathShader, Texture2D noiseTex)
        {
            if (SharedDeathMaterialCache.TryGetValue(orig, out Material cached) && cached != null)
            {
                if (noiseTex != null && cached.GetTexture(PropDissolveTex) != noiseTex)
                {
                    cached.SetTexture(PropDissolveTex, noiseTex);
                }
                return cached;
            }

            Material mat = new Material(deathShader);
            mat.name = "MT_ArknightsDeath_" + orig.name;
            if (orig.HasProperty("_MainTex"))
            {
                mat.mainTexture = orig.mainTexture;
            }
            if (orig.IsKeywordEnabled("_STRAIGHT_ALPHA_INPUT"))
            {
                mat.EnableKeyword("_STRAIGHT_ALPHA_INPUT");
            }
            if (noiseTex != null)
            {
                mat.SetTexture(PropDissolveTex, noiseTex);
            }
            SharedDeathMaterialCache[orig] = mat;
            return mat;
        }

        public void SetBuffHighlight(bool active)
        {
            _buffActive = active && !_isDead;
            if (_buffAuraRenderer != null)
            {
                _buffAuraRenderer.enabled = _buffActive;
            }
            // Keep skeleton color pure white while alive (unless flashing from a live hit); never overwrite dying unit darken!
            if (!_isDead && _hitReactTimer <= 0f && _skeletonAnim != null && _skeletonAnim.Skeleton != null)
            {
                _skeletonAnim.Skeleton.SetColor(Color.white);
            }
        }

        public void TriggerHitReact(int hitDirection, bool isHeavyHit)
        {
            if (_isDead) return;
            _hitReactDuration = isHeavyHit ? 0.13f : 0.09f;
            _hitReactTimer = _hitReactDuration;
            _hitReactDir = hitDirection >= 0 ? 1 : -1;
            _hitReactOffset = isHeavyHit ? 0.15f : 0.08f;
        }

        public void SetWorldPosition(float x, float yOffset)
        {
            transform.position = new Vector3(x, yOffset + (_drone ? 0.58f : 0f), 0f);
            int order = _summon ? 320 : Mathf.RoundToInt((10f - yOffset) * 20f);
            SetFormationOrder(order);
        }

        public void SetFormationOrder(int order)
        {
            if (_meshRenderer != null)
            {
                _meshRenderer.sortingOrder = order;
            }
            if (_buffAuraRenderer != null)
            {
                _buffAuraRenderer.sortingOrder = order - 2;
            }
        }

        public bool TryGetImpactTimeOffset(out float seconds)
        {
            seconds = _impactOffsetSeconds;
            return _hasImpactOffset;
        }

        private void Update()
        {
            if (_palsied) return;
            if (!_isDead && _hitReactTimer > 0f)
            {
                _hitReactTimer = Mathf.Max(0f, _hitReactTimer - Time.deltaTime);
                float t = _hitReactDuration > 0.001f ? Mathf.Clamp01(_hitReactTimer / _hitReactDuration) : 0f;
                if (_skeletonTransform != null)
                {
                    float jitterY = Mathf.Sin(t * Mathf.PI) * (_hitReactOffset * 0.28f);
                    _skeletonTransform.localPosition = ModelOrigin + new Vector3(_hitReactDir * _hitReactOffset * t, jitterY, 0f);
                }
                if (_skeletonAnim != null && _skeletonAnim.Skeleton != null)
                {
                    // Brief crisp crimson-warm impact flash, returning cleanly to pure white
                    Color flash = Color.Lerp(_tint, new Color(1.0f, 0.66f, 0.58f, _tint.a), t * 0.78f);
                    _skeletonAnim.Skeleton.SetColor(flash);
                }
            }
            else if (!_isDead && _skeletonTransform != null && (_skeletonTransform.localPosition - ModelOrigin).sqrMagnitude > 0.00001f)
            {
                _skeletonTransform.localPosition = ModelOrigin;
                if (_skeletonAnim != null && _skeletonAnim.Skeleton != null)
                {
                    _skeletonAnim.Skeleton.SetColor(Color.white);
                }
            }

            if (!_buffActive || _buffAuraRenderer == null) return;
            float pulse = 0.92f + Mathf.Sin(Time.time * 7f) * 0.12f;
            _buffAuraRenderer.transform.localScale = new Vector3(2.2f * _scale * pulse, 0.56f * _scale * pulse, 1f);
            float alpha = 0.62f + Mathf.Sin(Time.time * 7f) * 0.22f;
            _buffAuraRenderer.color = new Color(_buffColor.r, _buffColor.g, _buffColor.b, alpha);
        }

        private bool TrySetAnimation(string animName, bool loop)
        {
            if (_skeletonAnim == null
                || _skeletonAnim.Skeleton == null
                || _skeletonAnim.AnimationState == null
                || _map == null
                || string.IsNullOrEmpty(animName))
            {
                return false;
            }

            Spine.Animation found = _skeletonAnim.Skeleton.Data.FindAnimation(animName);
            if (found == null)
            {
                string key = _map.name + ":" + animName;
                if (WarnedMissingAnims.Add(key))
                {
                    Debug.LogWarning("[Spine38UnitVisual] 缺少动作 '" + animName + "'（映射表：" + _map.name + "），已安全降级。");
                }
                return false;
            }

            _skeletonAnim.AnimationState.SetAnimation(0, found, loop);
            return true;
        }

        private static float? ExtractImpactOffset(SkeletonData data, string attackAnimName, string eventName)
        {
            if (data == null || string.IsNullOrEmpty(attackAnimName) || string.IsNullOrEmpty(eventName)) return null;
            Spine.Animation anim = data.FindAnimation(attackAnimName);
            if (anim == null || anim.Timelines == null) return null;

            foreach (Timeline timeline in anim.Timelines)
            {
                EventTimeline evtTimeline = timeline as EventTimeline;
                if (evtTimeline == null || evtTimeline.Events == null || evtTimeline.Frames == null) continue;
                int count = Mathf.Min(evtTimeline.Events.Length, evtTimeline.Frames.Length);
                for (int i = 0; i < count; i++)
                {
                    if (evtTimeline.Events[i] != null
                        && evtTimeline.Events[i].Data != null
                        && evtTimeline.Events[i].Data.Name == eventName)
                    {
                        return evtTimeline.Frames[i];
                    }
                }
            }
            return null;
        }

        private static Sprite GetSharedAuraRingSprite()
        {
            if (_sharedAuraRingSprite != null) return _sharedAuraRingSprite;

            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - r) / r;
                    float dy = (y + 0.5f - r) / r;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    // Crisp outer ring + soft inner glow
                    float ring = Mathf.Clamp01(1f - Mathf.Abs(dist - 0.82f) * 7.5f);
                    float innerGlow = dist < 0.82f ? Mathf.Clamp01((0.82f - dist) * 0.35f) : 0f;
                    float alpha = Mathf.Clamp01(Mathf.Max(ring, innerGlow));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            _sharedAuraRingSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            return _sharedAuraRingSprite;
        }
    }
}
