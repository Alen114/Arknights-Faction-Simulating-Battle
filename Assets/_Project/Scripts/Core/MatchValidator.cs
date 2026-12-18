using System.Collections.Generic;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Core
{
    public static class MatchValidator
    {
        public static bool Validate(MatchSetupSO setup, out List<string> errors)
        {
            errors = new List<string>();
            if (setup == null)
            {
                errors.Add("MatchSetupSO 不能为空。");
                return false;
            }

            if (setup.laneLength <= 0f)
            {
                errors.Add("战场长度 laneLength 必须大于 0。");
            }

            if (setup.maxUnitsPerSide <= 0)
            {
                errors.Add("单边最大同屏单位数 maxUnitsPerSide 必须大于 0。");
            }

            ValidatePlinkoConfig(setup.plinkoConfig, errors);
            ValidateFaction(setup.leftFaction, "左阵营", errors);
            ValidateFaction(setup.rightFaction, "右阵营", errors);

            return errors.Count == 0;
        }

        private static void ValidatePlinkoConfig(PlinkoBoardConfigSO config, List<string> errors)
        {
            if (config == null)
            {
                errors.Add("缺少 PlinkoBoardConfigSO 配置。");
                return;
            }

            if (config.upperSupplyInterval <= 0f) errors.Add("Plinko upperSupplyInterval 必须大于 0。");
            if (config.maxActiveBallsPerSide <= 0) errors.Add("Plinko maxActiveBallsPerSide 必须大于 0。");
            if (config.maxQueuedBallsPerSide <= 0) errors.Add("Plinko maxQueuedBallsPerSide 必须大于 0。");
            if (config.ballMaxLifetimeSeconds <= config.stuckDurationSeconds)
            {
                errors.Add("Plinko ballMaxLifetimeSeconds 必须大于 stuckDurationSeconds。");
            }
        }

        private static void ValidateFaction(FactionDefinitionSO faction, string label, List<string> errors)
        {
            if (faction == null)
            {
                errors.Add(label + " 未配置 FactionDefinitionSO。");
                return;
            }

            if (faction.baseMaxHp <= 0f)
            {
                errors.Add(label + "(" + faction.factionName + ") 基地血量必须大于 0。");
            }

            if (faction.factionSkill == null)
            {
                errors.Add(label + "(" + faction.factionName + ") 缺少阵营技能 FactionSkillSO。");
            }
            else if (faction.factionSkill.ballsRequired <= 0)
            {
                errors.Add(label + "(" + faction.factionName + ") 阵营技能所需球数必须大于 0。");
            }

            if (faction.roster == null || faction.roster.Length != 4)
            {
                errors.Add(label + "(" + faction.factionName + ") 兵种编队 roster 长度必须严格为 4。");
                return;
            }

            for (int i = 0; i < faction.roster.Length; i++)
            {
                UnitDefinitionSO unit = faction.roster[i];
                if (unit == null)
                {
                    errors.Add(label + " 第 " + (i + 1) + " 槽位兵种为空。");
                    continue;
                }

                if (unit.maxHp <= 0f) errors.Add(unit.displayName + " maxHp 必须大于 0。");
                if (unit.attackInterval <= 0.1f) errors.Add(unit.displayName + " attackInterval 必须大于 0.1 秒。");
                if (unit.attackRange <= 0f) errors.Add(unit.displayName + " attackRange 必须大于 0。");
                if (unit.plinkoBallCost < 1) errors.Add(unit.displayName + " plinkoBallCost 必须 >= 1。");
                if (unit.maxTargets < 1) errors.Add(unit.displayName + " maxTargets 必须 >= 1。");
                if (unit.visualScale <= 0f) errors.Add(unit.displayName + " visualScale 必须大于 0。");
            }
        }
    }
}
