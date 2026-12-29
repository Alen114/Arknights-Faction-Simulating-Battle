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

            if (faction.factionSkill != null && faction.factionSkill.kind == FactionSkillKind.Sponsorship && faction.factionSkill.sponsorAttackSpeed < 1f)
                errors.Add(label + " 赞助攻速倍率应至少为 1。");

            if (faction.factionSkill != null && faction.factionSkill.kind == FactionSkillKind.Sponsorship)
            {
                UnitDefinitionSO drone = faction.factionSkill.sponsorDrone;
                if (drone == null || drone.ability != UnitAbility.SponsorDrone || drone.maxHp <= 0 || drone.moveSpeed <= 0)
                    errors.Add(label + " 竞技场赞助需要配置可移动的赞助无人机。");
            }

            if (faction.factionSkill != null && faction.factionSkill.kind == FactionSkillKind.BloodDebt)
            {
                var s = faction.factionSkill as SiracusaSkillSO;
                if (s == null || s.cleaner == null || s.cleaner.ability != UnitAbility.Cleaner || s.cleanerLimit < 1 ||
                    s.executionInterval <= 0 || s.fearLoss == null || s.fearLoss.Length == 0 || s.breakDamage <= 0 ||
                    s.attackSlow < 0 || s.attackSlow >= 1) errors.Add(label + " 请检查灭迹人、清算及恐惧参数。");
            }
            if (faction.factionSkill != null && faction.factionSkill.kind == FactionSkillKind.BurningReeds)
            {
                var f = faction.factionSkill as DublinnSkillSO;
                if (f == null || f.normalLimit <= 0 || f.bossLimit <= 0 || f.recovery <= 0 || f.targets < 1 ||
                    f.guardHits < 1 || f.soldierHits < 1 || f.guardReduction < 0 || f.guardReduction > 1 ||
                    f.reviveHp <= 0 || f.reviveHp > 1) errors.Add(label + " 请检查灼燃、余烬及主宰参数。");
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

                if (unit.ability >= UnitAbility.FlameSoldier && unit.ability <= UnitAbility.Eblana &&
                    !(faction.factionSkill is DublinnSkillSO)) errors.Add(label + " 逐火部队缺少深池配置。");
                if (unit.ability >= UnitAbility.FamilySoldier && unit.ability <= UnitAbility.Zaaro &&
                    !(faction.factionSkill is SiracusaSkillSO)) errors.Add(label + " 家族单位缺少叙拉古配置。");
                if (unit.ability == UnitAbility.Cleaner) errors.Add("家族灭迹人不能占用出兵槽。");
                if (unit.ability == UnitAbility.Skullshatterer && unit.skullSettings != null)
                {
                    var s = unit.skullSettings.values;
                    if (s == null || s.grenadeTargets < 1 || s.grenadeInterval <= .1f || s.grenadeRange <= 0f ||
                        s.meleeEnterRange <= 0f || s.meleeExitRange < s.meleeEnterRange || s.slamRadius <= 0f ||
                        s.rageSpeed <= 0f || s.fractureSeconds < 0f || s.fractureMultiplier < 1f)
                        errors.Add(unit.displayName + " 榴弹、近战或狂暴参数无效。");
                }
                if (unit.ability == UnitAbility.BloodKnight && unit.bloodKnightSettings != null)
                {
                    var k = unit.bloodKnightSettings.values;
                    if (k == null || k.revivalBladeDistances == null || k.reviveDelay <= 0f || k.reviveHpFraction <= 0f ||
                        k.protectionSeconds < 0f || k.bladeInterval <= 0f || k.bindSeconds < 1 || k.bindDamagePerSecond < 0f ||
                        k.bindInterval <= .1f || k.bindRange <= 0f || k.bindCooldown < 0f || k.bindInitialCooldown < 0f ||
                        k.bindRetargetSeconds < 0f || k.secondRange <= 0f || k.secondInterval <= .1f || unit.moveSpeed <= 0f)
                        errors.Add(unit.displayName + " 血归、二阶段或复活参数无效。");
                }

                if (unit.ability == UnitAbility.BloodKnight &&
                    (unit.summon == null || unit.summon.ability != UnitAbility.BloodBlade || unit.summon.moveSpeed <= 0))
                    errors.Add(unit.displayName + " 需要配置血之刃。");
                if (unit.ability == UnitAbility.BloodBlade || unit.ability == UnitAbility.SponsorDrone)
                    errors.Add(unit.displayName + " 属于召唤物，不能占用出兵槽位。");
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
