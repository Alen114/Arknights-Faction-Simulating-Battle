using UnityEngine;

namespace ArknightsPlinko.Data
{
    [CreateAssetMenu(menuName = "Arknights Plinko/Plinko Board Config", fileName = "PlinkoConfig_")]
    public class PlinkoBoardConfigSO : ScriptableObject
    {
        [Header("上层 DeliveryBoard")]
        [Min(0.1f)] public float upperSupplyInterval = 1.6f;
        [Min(1)] public int upperInitialSupply = 6;
        [Min(1)] public int splitMultiplier = 2;
        [Range(2, 6)] public int upperPegRows = 3;
        [Range(4, 12)] public int upperPegCols = 8;
        [Min(1f)] public float upperLaunchSpeed = 7.5f;
        [Range(0f, 35f)] public float launcherSwingAngle = 16f;
        [Min(0.1f)] public float launcherSwingSpeed = 2.2f;

        [Header("下层 CargoUnitsBoard")]
        [Min(0.05f)] public float lowerLaunchInterval = 0.25f;
        [Range(2, 5)] public int lowerPegRows = 2;
        [Range(4, 10)] public int lowerPegCols = 7;
        [Min(1f)] public float lowerLaunchSpeed = 7.8f;

        [Header("物理稳定与上限保护")]
        [Min(5)] public int maxActiveBallsPerSide = 60;
        [Min(10)] public int maxQueuedBallsPerSide = 80;
        [Range(0.1f, 0.95f)] public float ballBounciness = 0.55f;
        [Min(0.01f)] public float stuckVelocityThreshold = 0.15f;
        [Min(0.1f)] public float stuckDurationSeconds = 0.8f;
        [Min(2f)] public float ballMaxLifetimeSeconds = 12f;
        [Min(0.1f)] public float stuckNudgeImpulse = 1.6f;
    }
}
