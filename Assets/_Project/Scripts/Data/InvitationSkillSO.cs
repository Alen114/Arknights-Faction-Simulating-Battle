using UnityEngine;

namespace ArknightsPlinko.Data
{
    [CreateAssetMenu(menuName = "Arknights Plinko/阵营/将进酒")]
    public sealed class InvitationSkillSO : FactionSkillSO
    {
        public const int MaxRelicLevel = 8;

        [Header("化物器伥 · 每档技能球数用 ballsRequired")]
        [Tooltip("各档敌人基础遗物数。断刃和已解锁的增幅单独计算。")]
        public int[] baseRelics = { 1, 5, 1, 1 };
        [Tooltip("从明鉴到新硎，按档解锁额外遗物。新硎剩余断刃单独计算。")]
        public int[] extraRelics = { 1, 3, 1, 1 };
        [Tooltip("第 5 至 8 档依次增加瑞印、镇纸、灯盘和矛头可承受的命中次数。")]
        public int[] extraHits = { 1, 1, 5, 5 };
        public float releaseInterval = .12f, relicDamage = 50f;
        [Header("堂皇 · 近敌显形距离和恢复时间用 stealthRevealRange / stealthRevealSeconds")]
        public float concealInterval = 10f, concealRadius = 4f, concealDuration = 3f;
        [Header("新硎")]
        public int blades = 4;
        public float bladeAttackBonus = .8f;

        public override FactionSkillActivationResult EvaluateActivation(float percent)
            => new FactionSkillActivationResult(0, 1, 1);
    }
}
