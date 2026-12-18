using System.Collections.Generic;
using UnityEngine;
using Spine;
using Spine.Unity;
using ArknightsPlinko.Data;
using ArknightsPlinko.Visual;

namespace ArknightsPlinko.Visual.Spine38
{
    public sealed class Spine38UnitVisual : MonoBehaviour, IUnitVisual
    {
        private const int BattleUnitLayer = 13;

        private static readonly HashSet<string> WarnedMissingAnims = new HashSet<string>();

        private Transform _skeletonTransform;
        private SkeletonAnimation _skeletonAnim;
        private MeshRenderer _meshRenderer;
        private SpineAnimationMapSO _map;
        private float _scale = 1f;
        private bool _hasImpactOffset;
        private float _impactOffsetSeconds;
        private bool _isDead;

        public GameObject RootObject => gameObject;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterWithFactory()
        {
            UnitVisualFactory.RegisterSpineProvider(CreateInstance, ResolveImpactSecondsFromAsset);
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

            SkeletonDataAsset dataAsset = _map != null ? _map.skeletonDataAsset as SkeletonDataAsset : null;
            if (dataAsset == null)
            {
                return;
            }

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
            if (_skeletonAnim == null || _skeletonAnim.Skeleton == null) return;
            bool showBuff = active && !_isDead;
            _skeletonAnim.Skeleton.SetColor(showBuff ? new Color(1f, 0.65f, 0.65f, 1f) : Color.white);
        }

        public void SetWorldPosition(float x, float yOffset)
        {
            transform.position = new Vector3(x, yOffset, 0f);
            if (_meshRenderer != null)
            {
                _meshRenderer.sortingOrder = Mathf.RoundToInt((10f - yOffset) * 20f);
            }
        }

        public bool TryGetImpactTimeOffset(out float seconds)
        {
            seconds = _impactOffsetSeconds;
            return _hasImpactOffset;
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
    }
}
