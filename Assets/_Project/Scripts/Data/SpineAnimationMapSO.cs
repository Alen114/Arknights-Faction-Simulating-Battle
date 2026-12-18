using UnityEngine;

namespace ArknightsPlinko.Data
{
    [CreateAssetMenu(menuName = "Arknights Plinko/Spine Animation Map", fileName = "SpineAnimMap_")]
    public class SpineAnimationMapSO : ScriptableObject
    {
        [Tooltip("拖入 Spine 3.8 生成的 SkeletonDataAsset（使用 Object 避免 Data 层硬依赖 Spine 插件）")]
        public Object skeletonDataAsset;

        [Header("动作名映射（按实际方舟敌怪 Spine 动作填写）")]
        public string idleAnimation = "Idle";
        public string moveAnimation = "Move";
        public string attackAnimation = "Attack";
        public string dieAnimation = "Die";

        [Header("攻击命中事件帧（可选；未命中时自动回退到 attackWindupRatio）")]
        public string impactEventName = "OnAttack";

        [Header("默认朝向修正")]
        [Tooltip("若原 Spine 模型默认朝左，请勾选此项")]
        public bool defaultFacesLeft = false;
    }
}
