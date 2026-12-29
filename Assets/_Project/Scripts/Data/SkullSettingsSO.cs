using UnityEngine;

namespace ArknightsPlinko.Data
{
    [CreateAssetMenu(menuName = "Arknights Plinko/Boss/碎骨", fileName = "SkullSettings")]
    public sealed class SkullSettingsSO : ScriptableObject
    {
        public SkullParameters values = new SkullParameters();
    }

    [System.Serializable]
    public sealed class SkullParameters
    {
        [Header("榴弹与碎甲")]
        [Min(.1f)] public float grenadeRange = 8f;
        [Min(0)] public float grenadeDamage = 115f;
        [Min(.15f)] public float grenadeInterval = 3f;
        [Min(1)] public int grenadeTargets = 5;
        [Min(0)] public float fractureSeconds = 5f;
        [Min(1)] public float fractureMultiplier = 1.2f;

        [Header("近战切换与重击")]
        [Min(.1f)] public float meleeEnterRange = 2.6f;
        [Min(.1f)] public float meleeExitRange = 3f;
        [Min(.1f)] public float slamRadius = 3f;
        [Min(0)] public float secondaryDamageMultiplier = .75f;

        [Header("狂暴 · 比例与倍率")]
        [Range(0, 1)] public float rageHpFraction = .5f;
        [Min(.01f)] public float rageAttack = 1.3f;
        [Min(.01f)] public float rageSpeed = 1.25f;
        [Min(.01f)] public float rageMovement = 1.1f;
    }
}
