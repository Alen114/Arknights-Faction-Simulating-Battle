using UnityEngine;

namespace ArknightsPlinko.Data
{
    [CreateAssetMenu(menuName = "Arknights Plinko/阵营/生路")]
    public sealed class SalviaSkillSO : FactionSkillSO
    {
        [Header("分裂 · 集养者应激与饲育者释放")]
        [Min(0f)] public float divisionChance = .5f;
        [Tooltip("每次分裂结算后增加的概率，达到 100% 的部分每份必定生成一只。")]
        [Min(0f)] public float divisionGrowth = .05f;
        [Range(0, 1)] public float stressThreshold = .5f;
        public float releaseSpeedMultiplier = 3f;
        [Header("玛利图斯 · 跟随与召唤")]
        public float followDistance = 3f, summonInterval = 10f, linkedSummonInterval = 5f;
        public int predatorsPerSummon = 2;
        [Header("进化 · 所属进化者阵亡额外反噬，半血时转阶段")]
        public float evolutionInterval = 10f, evolutionHp = 2f, evolutionAttack = 2f;
        public int evolutionLimit = 2, lossesToLink = 3;
        [Header("友方小兵阵亡反噬 · 按当前阶段扣除最大生命比例")]
        [Range(.0001f, 1f)] public float firstPhaseLoss = .005f;
        [Range(.0001f, 1f)] public float linkedLoss = .01f;
        [Header("二阶段 · 群体连接")]
        public float empowerInterval = 10f, attackPerStack = .2f;
        public int stackLimit = 5;
        [Header("神经损伤")]
        [Min(.02f)] public float neuralWaveInterval = 10f;
        [Min(0f)] public float neuralWaveDuration = 5f;
        [Min(0f)] public float evolvedNeuralMultiplier = 1.5f;
        public float neuralPerHit = 8f, neuralLimit = 200f, neuralBossLimit = 400f;
        public float burstDamage = 400f, neuralRecovery = 10f, paralysisDuration = .5f;
        public int paralysisStacks = 3;
        [Min(0f)] public float paralysisWindupLimit = 2f;

        public override FactionSkillActivationResult EvaluateActivation(float percent)
            => new FactionSkillActivationResult(0, 1, 1);
    }
}
