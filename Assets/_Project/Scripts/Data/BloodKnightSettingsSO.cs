using UnityEngine;

namespace ArknightsPlinko.Data
{
    [CreateAssetMenu(menuName = "Arknights Plinko/Boss/血骑士", fileName = "BloodKnightSettings")]
    public sealed class BloodKnightSettingsSO : ScriptableObject
    {
        public BloodKnightParameters values = new BloodKnightParameters();
    }

    [System.Serializable]
    public sealed class BloodKnightParameters
    {
        [Header("血归 · 只锁定 T3/T4，眩晕和每秒伤害共用持续时间")]
        [Min(.1f)] public float bindRange = 7f;
        [Min(1)] public int bindSeconds = 5;
        [Min(0)] public float bindDamagePerSecond = 150f;
        [Min(0)] public float bindInitialCooldown;
        [Min(0)] public float bindCooldown = 12f;
        [Min(0)] public float bindRetargetSeconds = 10f;
        [Min(.15f)] public float bindInterval = 2.8f;
        [Min(.05f)] public float bindWindup = 1.8f;

        [Header("倒地、凝血之刃与复活")]
        [Min(.1f)] public float reviveDelay = 5f;
        [Min(0)] public float protectionSeconds = 4f;
        [Range(.01f, 1f)] public float reviveHpFraction = .35f;
        [Range(0f, 1f)] public float returnedBladeFraction = .10f;
        [Min(0)] public float[] revivalBladeDistances = { 3.6f, 5f, 6.4f };
        [Min(.1f)] public float bladeInterval = 10f;
        [Min(0)] public float bladeDistance = 5f;
        [Min(0)] public float bladeHeal = 100f;
        [Min(0)] public int maxHeals = 3;

        [Header("二阶段 · 溅射半径和弹速沿用兵种配置")]
        [Min(0)] public float secondDamage = 280f;
        [Min(.1f)] public float secondRange = 3f;
        [Min(.15f)] public float secondInterval = 2.15f;
        [Min(0)] public float secondMoveSpeed = 1.6f;

        [Header("远距离来袭伤害倍率 · 防御塔除外")]
        [Min(0)] public float guardDistance = 3f;
        [Range(0, 1)] public float firstGuardMultiplier = .8f;
        [Range(0, 1)] public float secondGuardMultiplier = .75f;
    }
}
