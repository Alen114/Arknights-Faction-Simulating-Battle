using System.Collections.Generic;
using UnityEngine;
using Spine;
using Spine.Unity;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;
using ArknightsPlinko.Visual;

namespace ArknightsPlinko.Visual.Spine38
{
    public sealed class Spine38UnitVisual : MonoBehaviour, IUnitVisual
    {
        private const int BattleUnitLayer = 13;

        private static readonly HashSet<string> WarnedMissingAnims = new HashSet<string>();
        private static Sprite _sharedAuraRingSprite;

        private Transform _skeletonTransform;
        private SkeletonAnimation _skeletonAnim;
        private MeshRenderer _meshRenderer;
        private SpriteRenderer _buffAuraRenderer;
        private SpineAnimationMapSO _map;
        private float _scale = 1f;
        private bool _hasImpactOffset;
        private float _impactOffsetSeconds;
        private bool _isDead;
        private bool _buffActive;
        private Color _buffColor = new Color(1f, 0.35f, 0.25f, 0.85f);

        public GameObject RootObject => gameObject;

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
            _map = def != null ? def.spineAnimationMap : null;
            _scale = def != null ? Mathf.Max(0.1f, def.visualScale) : 1f;
            _hasImpactOffset = false;
            _impactOffsetSeconds = 0f;
            _isDead = false;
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

        public void SetFacing(int direction)
        {
            float flip = direction >= 0 ? 1f : -1f;
            if (_map != null && _map.defaultFacesLeft) flip = -flip;
            if (_skeletonTransform != null)
            {
                _skeletonTransform.localScale = new Vector3(flip * _scale, _scale, 1f);
            }
        }

        public void PlayMove()
        {
            if (_map == null) return;
            TrySetAnimation(_map.moveAnimation, true);
        }

        public void PlayIdle()
        {
            if (_map == null) return;
            TrySetAnimation(_map.idleAnimation, true);
        }

        public void PlayAttack(float attackDuration)
        {
            if (_map == null) return;
            if (TrySetAnimation(_map.attackAnimation, false))
            {
                if (!string.IsNullOrEmpty(_map.idleAnimation)
                    && _skeletonAnim != null
                    && _skeletonAnim.Skeleton != null
                    && _skeletonAnim.AnimationState != null)
                {
                    Spine.Animation idleAnim = _skeletonAnim.Skeleton.Data.FindAnimation(_map.idleAnimation);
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
            _isDead = true;
            _buffActive = false;
            if (_buffAuraRenderer != null) _buffAuraRenderer.enabled = false;
            if (_skeletonAnim != null && _skeletonAnim.Skeleton != null)
            {
                _skeletonAnim.Skeleton.SetColor(Color.white);
            }
            if (_map == null || !TrySetAnimation(_map.dieAnimation, false))
            {
                if (_meshRenderer != null) _meshRenderer.enabled = false;
            }
        }

        public void SetBuffHighlight(bool active)
        {
            _buffActive = active && !_isDead;
            if (_buffAuraRenderer != null)
            {
                _buffAuraRenderer.enabled = _buffActive;
            }
            // Keep skeleton color pure white so red/dark bosses like Blood Knight stay sharp & vivid
            if (_skeletonAnim != null && _skeletonAnim.Skeleton != null)
            {
                _skeletonAnim.Skeleton.SetColor(Color.white);
            }
        }

        public void SetWorldPosition(float x, float yOffset)
        {
            transform.position = new Vector3(x, yOffset, 0f);
            int order = Mathf.RoundToInt((10f - yOffset) * 20f);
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
