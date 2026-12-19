using UnityEngine;

namespace ArknightsPlinko.Data
{
    [CreateAssetMenu(menuName = "Arknights Plinko/Plinko Board Config", fileName = "PlinkoConfig_")]
    public class PlinkoBoardConfigSO : ScriptableObject
    {
        [Header("上层 DeliveryBoard（平稳起手 → 渐进加速 → 优雅上限）")]
        [Min(0.1f)] public float upperSupplyInterval = 22.0f;
        [Min(1)] public int upperInitialSupply = 2;
        [Min(1)] public int minBaselineBalls = 1;
        [Min(2)] public int maxTotalBallsPerSide = 14;
        [Min(1)] public int splitMultiplier = 2;
        [Range(1, 6)] public int upperPegRows = 1;
        [Range(4, 12)] public int upperPegCols = 9;
        [Min(1f)] public float upperLaunchSpeed = 9.0f;
        [Min(0f)] public float upperLaunchSpeedVariance = 1.9f;
        [Range(15f, 75f)] public float upperLaunchBaseAngle = 39f;
        [Range(0f, 35f)] public float launcherSwingAngle = 15f;
        [Min(0.1f)] public float launcherSwingSpeed = 1.35f;

        [Header("下层 CargoUnitsBoard（整齐 5 钉与兵种槽）")]
        [Min(0.05f)] public float lowerLaunchInterval = 0.34f;
        [Range(1, 5)] public int lowerPegRows = 1;
        [Range(4, 10)] public int lowerPegCols = 5;
        [Min(1f)] public float lowerLaunchSpeed = 9.0f;
        [Min(0f)] public float lowerLaunchSpeedVariance = 2.6f;
        [Range(15f, 75f)] public float lowerLaunchBaseAngle = 29f;

        [Header("物理稳定与上限保护")]
        [Min(5)] public int maxActiveBallsPerSide = 40;
        [Min(10)] public int maxQueuedBallsPerSide = 60;
        [Range(0.5f, 3.0f)] public float ballGravityScale = 1.05f;
        [Range(0.1f, 0.95f)] public float ballBounciness = 0.48f;
        [Min(0.01f)] public float stuckVelocityThreshold = 0.15f;
        [Min(0.1f)] public float stuckDurationSeconds = 0.65f;
        [Min(2f)] public float ballMaxLifetimeSeconds = 11f;
        [Min(0.1f)] public float stuckNudgeImpulse = 1.5f;
    }
}
