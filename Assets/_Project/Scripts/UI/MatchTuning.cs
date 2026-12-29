using System;
using System.Collections.Generic;
using System.Globalization;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;
using UnityEngine;

namespace ArknightsPlinko.UI
{
    // The match owns every writable definition. Art, Spine mappings and immutable board settings stay shared.
    internal sealed class RuntimeRoster : IDisposable
    {
        private readonly List<ScriptableObject> copies = new List<ScriptableObject>();
        internal readonly MatchSetupSO Setup;

        public RuntimeRoster(MatchSetupSO template)
        {
            Setup = Copy(template);
            Setup.leftFaction = CopyTeam(template.leftFaction);
            Setup.rightFaction = CopyTeam(template.rightFaction);
        }

        private T Copy<T>(T value) where T : ScriptableObject
        {
            if (value == null) return null;
            var copy = UnityEngine.Object.Instantiate(value);
            copy.name = value.name;
            copies.Add(copy);
            return copy;
        }

        private FactionDefinitionSO CopyTeam(FactionDefinitionSO original)
        {
            var team = Copy(original);
            team.factionSkill = Copy(original.factionSkill);
            var units = new Dictionary<UnitDefinitionSO, UnitDefinitionSO>();
            UnitDefinitionSO CopyUnit(UnitDefinitionSO src)
            {
                if (src == null) return null;
                if (units.TryGetValue(src, out var existing)) return existing;
                var unit = units[src] = Copy(src);
                unit.summon = CopyUnit(src.summon);
                return unit;
            }
            for (int i = 0; i < team.roster.Length; i++) team.roster[i] = CopyUnit(original.roster[i]);
            return team;
        }

        public void Dispose()
        {
            foreach (var copy in copies)
                if (Application.isPlaying) UnityEngine.Object.Destroy(copy);
                else UnityEngine.Object.DestroyImmediate(copy);
            copies.Clear();
        }
    }

    public sealed class MatchTuning
    {
        public sealed class Field
        {
            public string Label;
            public float Min, Max, Step;
            public bool Integer;
            internal Func<float> Read;
            internal Action<float> Set;
            internal int Index;
            public string Draft;
            public float Value => Read();
            public float Original { get; internal set; }
            public static string Format(float x) => x.ToString("0.######", CultureInfo.InvariantCulture);
            public bool Parse(out float value)
            {
                return float.TryParse(Draft?.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                    && value >= Min && value <= Max && (!Integer || value == Mathf.Round(value));
            }
        }

        public sealed class Page
        {
            public string Title, Hint;
            public int Side;
            public readonly List<Field> Fields = new List<Field>();
        }

        [Serializable] private sealed class Preset { public string schema; public float[] values; }
        private const string FirstPhaseLossLabel = "一阶段反噬 · %";
        private const string SecondPhaseLossLabel = "二阶段反噬 · %";
        private const string ExtraHitsLabel = "增幅额外命中";
        private const string DivisionBaseLabel = "初始分裂率 · %";
        private const string DivisionGrowthLabel = "每次增加 · 百分点";
        private readonly MatchController game;
        private readonly MatchSetupSO match;
        private readonly List<Field> fields = new List<Field>();
        private readonly List<Page> pages = new List<Page>();
        private float[] undo;
        private Page current;
        private readonly string presetKey;
        public IReadOnlyList<Page> Pages => pages;
        public bool CanUndo => undo != null;
        public bool Changed { get; private set; }
        public bool Dirty => fields.Exists(x => !x.Parse(out float v) || !Mathf.Approximately(x.Value, v));
        internal MatchTuning(MatchController owner, MatchSetupSO setup)
        {
            game = owner;
            match = setup;
            Team(match.leftFaction, 0);
            Team(match.rightFaction, 1);
            Section("防御塔", 2, "两侧共用射程、伤害和攻击间隔。修改生命上限保留当前血量比例。");
            Add("左塔生命", () => match.leftFaction.baseMaxHp, v => match.leftFaction.baseMaxHp = v, 100, 100000, 100);
            Add("右塔生命", () => match.rightFaction.baseMaxHp, v => match.rightFaction.baseMaxHp = v, 100, 100000, 100);
            Add("攻击距离 · 格", () => match.towerRangeOverride > 0 ? match.towerRangeOverride : 9f, v => match.towerRangeOverride = v, .1f, 50, .5f);
            Add("攻击伤害", () => match.towerDamageOverride > 0 ? match.towerDamageOverride : 70f, v => match.towerDamageOverride = v, .1f, 10000, 1);
            Add("攻击间隔 · 秒", () => match.towerIntervalOverride > 0 ? match.towerIntervalOverride : .25f, v => match.towerIntervalOverride = v, .25f, 60, .05f);
            presetKey = $"Arena.Tune.2.{match.episodeNumber}.{match.leftFaction.factionId}.{match.rightFaction.factionId}.";
            foreach (var f in fields) f.Original = f.Value;
            ReadCurrent();
        }

        private void Section(string title, int side, string hint = null)
        {
            current = new Page { Title = title, Side = side, Hint = hint };
            pages.Add(current);
        }

        private void Add(string name, Func<float> get, Action<float> set, float min = 0, float max = 120, float step = .1f, bool integer = false)
        {
            var item = new Field { Label = name, Min = min, Max = max, Step = step, Read = get, Set = set, Integer = integer, Index = fields.Count };
            current.Fields.Add(item);
            fields.Add(item);
        }
        private void Count(string name, Func<int> get, Action<int> set, int min = 1, int max = 999)
            => Add(name, () => get(), x => set((int)x), min, max, 1, true);

        private void Team(FactionDefinitionSO team, int side)
        {
            var skill = team.factionSkill;
            var wine = skill as InvitationSkillSO;
            foreach (var u in team.roster)
            {
                bool boss = u.ability == UnitAbility.Maritus;
                bool measured = u.meleeReachPerScale > 0f;
                Section("T" + u.tier + "  " + u.displayName, side, boss ? "玛利图斯不直接攻击。进化、连接、神经损伤可在下方技能页调整。" :
                    measured ? "近战距离跟随模型出手动作。调整攻击距离或模型缩放会同步改变另一项，两项同时修改时以缩放为准。" : null);
                void SetScale(float value)
                {
                    u.visualScale = value;
                    if (measured) u.attackRange = u.AttackReach;
                }
                Add("生命上限", () => u.maxHp, v => u.maxHp = v, 1, 100000, 10);
                if (!boss)
                {
                    Add("攻击力", () => u.attackDamage, v => u.attackDamage = v, 0, 10000, 1);
                    Add("攻击间隔 · 秒", () => u.attackInterval, v => u.attackInterval = v, .15f, 60);
                    if (measured)
                        Add("攻击距离 · 格", () => u.AttackReach, v => SetScale(Mathf.Clamp(v / u.meleeReachPerScale, .3f, 2f)),
                            Mathf.Floor(.3f * u.meleeReachPerScale * 10000f) / 10000f, Mathf.Ceil(2f * u.meleeReachPerScale * 10000f) / 10000f);
                    else if (u.ability != UnitAbility.Skullshatterer) Add("攻击距离 · 格", () => u.attackRange, v => u.attackRange = v, .2f, 40);
                }
                Add("移动速度", () => u.moveSpeed, v => u.moveSpeed = v, .01f, 30);
                Add("模型缩放", () => u.visualScale, SetScale, .3f, 2, .01f);
                Count("出兵消耗 · 球", () => u.plinkoBallCost, v => u.plinkoBallCost = v);
                if (u.tier > 1) Add("解锁时间 · 秒", () => u.unlockAtSeconds, v => u.unlockAtSeconds = v, 0, 1800, 5);
                if (u.projectileSpeed > 0)
                {
                    Add("弹速 · 格/秒", () => u.projectileSpeed, v => u.projectileSpeed = v, .5f, 100, .5f);
                    Add("溅射半径", () => u.projectileSplashRadius, v => u.projectileSplashRadius = v, 0, 10, .05f);
                    if (u.ability == UnitAbility.Xintao || u.ability == UnitAbility.Gatherer)
                    {
                        Add("弧高系数", () => u.projectileArcFactor, v => u.projectileArcFactor = v, 0, 3, .01f);
                        Add("最低弧高", () => u.projectileArcMin, v => u.projectileArcMin = v, 0, 10);
                        Add("最高弧高", () => u.projectileArcMax, v => u.projectileArcMax = v, 0, 10);
                    }
                }
                if (wine != null && u.ability == UnitAbility.Tanghuang)
                {
                    Add("隐匿周期 · 秒", () => wine.concealInterval, v => wine.concealInterval = v, .2f);
                    Add("隐匿范围 · 格", () => wine.concealRadius, v => wine.concealRadius = v, .1f, 40);
                    Add("隐匿持续 · 秒", () => wine.concealDuration, v => wine.concealDuration = v, .1f);
                }
                if (u.ability == UnitAbility.BloodKnight) current.Hint = "攻击、间隔和距离用于血骑士一阶段。二阶段使用独立参数。";
                if (wine != null && u.ability == UnitAbility.Xinxing)
                {
                    current.Hint = "断刃按实际剩余数量结算。环绕断刃最多显示四把。";
                    Count("断刃数量", () => wine.blades, v => wine.blades = v, 0, 20);
                    Add("持刃加攻 · %", () => wine.bladeAttackBonus*100, v => wine.bladeAttackBonus = v/100, 0, 500, 5);
                }
            }
            Section(team.factionName + "  ·  " + skill.skillName, side);
            Count("技能消耗 · 球", () => skill.ballsRequired, v => skill.ballsRequired = v);
            if (wine != null)
            {
                current.Hint = "前四级依次增加四种遗物的生成数，后四级依次增加耐久。八级封顶。";
                Add("撞塔伤害", () => wine.relicDamage, v => wine.relicDamage = v, 1, 10000, 5);
                Add("生成间隔 · 秒", () => wine.releaseInterval, v => wine.releaseInterval = v, .02f, 10, .01f);
                Add("近敌显形距离", () => wine.stealthRevealRange, v => wine.stealthRevealRange = v, 0, 40);
                Add("显形持续 · 秒", () => wine.stealthRevealSeconds, v => wine.stealthRevealSeconds = v);
                foreach (var u in team.roster)
                {
                    var relic = u.summon;
                    int i = u.tier - 1;
                    if (relic == null || relic.ability != UnitAbility.Relic) continue;
                    Section("遗物  ·  " + relic.displayName, side, $"第 {i + 1} 级增加生成数，第 {i + 5} 级增加消灭遗物所需的命中次数。耐久升级对场上遗物同时生效。");
                    Count("基础生成数", () => wine.baseRelics[i], v => wine.baseRelics[i] = v, 1, 50);
                    Count("增幅额外数量", () => wine.extraRelics[i], v => wine.extraRelics[i] = v, 0, 50);
                    Count("消灭所需命中", () => Mathf.RoundToInt(relic.maxHp), v => relic.maxHp = v, 1, 999);
                    Count(ExtraHitsLabel, () => wine.extraHits[i], v => wine.extraHits[i] = v, 0, 999);
                    Add("移动速度", () => relic.moveSpeed, v => relic.moveSpeed = v, .01f, 30);
                    Add("模型缩放", () => relic.visualScale, v => relic.visualScale = v, .3f, 2, .01f);
                }
            }
            if (!(skill is SalviaSkillSO s)) return;
            current.Hint = "每次发动后分裂率叠加，无上限。每满 100% 必定分裂一只，余数为再分裂一只的概率。";
            Add(DivisionBaseLabel, () => 100*s.divisionChance, v => s.divisionChance = v/100, 0, 10000, 5);
            Add(DivisionGrowthLabel, () => 100*s.divisionGrowth, v => s.divisionGrowth = v/100, 0, 10000, 1);
            Add("集养者应激 · %", () => s.stressThreshold*100, v => s.stressThreshold = v/100, 1, 99, 5);
            Add("释放移速倍率", () => s.releaseSpeedMultiplier, v => s.releaseSpeedMultiplier = v, .1f, 20);
            Section("玛利图斯  ·  进化", side, "己方小兵阵亡时，各首领按自身阶段扣血。所属进化者阵亡额外扣血。反噬调整仅对新登场的玛利图斯生效。");
            Add("跟随距离", () => s.followDistance, v => s.followDistance = v, 0, 40);
            Add("一阶段召唤 · 秒", () => s.summonInterval, v => s.summonInterval = v, .2f);
            Add("二阶段召唤 · 秒", () => s.linkedSummonInterval, v => s.linkedSummonInterval = v, .2f);
            Count("每次召唤数", () => s.predatorsPerSummon, v => s.predatorsPerSummon = v, 1, 30);
            Add("进化周期 · 秒", () => s.evolutionInterval, v => s.evolutionInterval = v, .2f);
            Count("进化名额", () => s.evolutionLimit, v => s.evolutionLimit = v, 1, 30);
            Add("进化生命倍率", () => s.evolutionHp, v => s.evolutionHp = v, .1f, 20);
            Add("进化攻击倍率", () => s.evolutionAttack, v => s.evolutionAttack = v, .1f, 20);
            Count("转阶段死亡数", () => s.lossesToLink, v => s.lossesToLink = v, 1, 100);
            Add("连接增幅周期", () => s.empowerInterval, v => s.empowerInterval = v, .2f);
            Add("每层加攻 · %", () => 100*s.attackPerStack, v => s.attackPerStack = v/100, 0, 500, 5);
            Count("强化层数上限", () => s.stackLimit, v => s.stackLimit = v, 1, 100);
            Add(FirstPhaseLossLabel, () => 100*s.firstPhaseLoss, v => s.firstPhaseLoss = v/100, .01f, 100, .1f);
            Add(SecondPhaseLossLabel, () => 100*s.linkedLoss, v => s.linkedLoss = v/100, .01f, 100, .1f);
            Section("玛利图斯  ·  神经", side, "同侧玛利图斯共享发动周期。进化倍率仅在群体神经损伤生效期间计算。");
            Add("发动周期 · 秒", () => s.neuralWaveInterval, v => s.neuralWaveInterval = v, .2f);
            Add("持续时间 · 秒", () => s.neuralWaveDuration, v => s.neuralWaveDuration = v);
            Add("每击神经损伤", () => s.neuralPerHit, v => s.neuralPerHit = v, 0, 10000, 1);
            Add("进化损伤倍率", () => s.evolvedNeuralMultiplier, v => s.evolvedNeuralMultiplier = v, 0, 20);
            Add("普通单位容量", () => s.neuralLimit, v => s.neuralLimit = v, 1, 10000, 10);
            Add("首领容量", () => s.neuralBossLimit, v => s.neuralBossLimit = v, 1, 10000, 10);
            Add("爆发伤害", () => s.burstDamage, v => s.burstDamage = v, 0, 10000, 10);
            Add("恢复时间 · 秒", () => s.neuralRecovery, v => s.neuralRecovery = v, .1f);
            Count("麻痹次数", () => s.paralysisStacks, v => s.paralysisStacks = v, 0, 20);
            Add("单次震颤 · 秒", () => s.paralysisDuration, v => s.paralysisDuration = v, .02f, 10, .05f);
        }

        public void ReadCurrent()
        {
            foreach (var f in fields) f.Draft = Field.Format(f.Value);
        }

        public void ResetDraft()
        {
            foreach (var f in fields) f.Draft = Field.Format(f.Original);
        }

        public bool Undo(out string error)
        {
            if (Dirty) { ReadCurrent(); error = null; return true; }
            if (undo == null) { error = "没有上一步可撤销"; return false; }
            foreach (var f in fields) f.Draft = Field.Format(undo[f.Index]);
            bool ok = Apply(out error);
            if (ok) undo = null;
            return ok;
        }

        public bool Apply(out string error)
        {
            error = null;
            if (game.Tuning != this) { error = "对局已经切换"; return false; }
            var values = new float[fields.Count];
            var before = new float[fields.Count];
            foreach (var page in pages)
                foreach (var f in page.Fields)
                {
                    if (!f.Parse(out values[f.Index]))
                    {
                        error = $"{page.Title} · {f.Label}  请输入 {f.Min} 至 {f.Max}" + (f.Integer ? " 的整数" : " 的数值");
                        return false;
                    }
                    before[f.Index] = f.Value;
                }
            if (!Dirty) return true;
            using (var previous = new RuntimeRoster(match))
            {
                foreach (var f in fields)
                    if (!Mathf.Approximately(values[f.Index], before[f.Index])) f.Set(values[f.Index]);
                foreach (var team in new[] { match.leftFaction, match.rightFaction })
                {
                    if (team.factionSkill is SalviaSkillSO s && s.neuralWaveDuration > s.neuralWaveInterval)
                        error = "神经损伤的持续时间不能大于发动周期";
                    for (int i = 0; i < team.roster.Length; i++)
                    {
                        var u = team.roster[i];
                        if (i > 0 && u.unlockAtSeconds < team.roster[i - 1].unlockAtSeconds)
                            error = team.factionName + " · 解锁时间需按档位递增";
                        if (u.projectileArcMin > u.projectileArcMax)
                            error = u.displayName + " · 最低弧高不能高于最高弧高";
                    }
                }
                if (error == null && !MatchValidator.Validate(match, out var errors)) error = errors[0];
                if (error != null)
                {
                    foreach (var f in fields)
                        if (!Mathf.Approximately(f.Value, before[f.Index])) f.Set(before[f.Index]);
                    return false;
                }
                game.ApplyTuning(previous.Setup);
            }
            undo = before;
            Changed = fields.Exists(f => !Mathf.Approximately(f.Value, f.Original));
            ReadCurrent();
            return true;
        }

        // Slots are local to this episode and matchup. Never write runtime state or editor assets.
        private string Schema() => string.Join("|", pages.ConvertAll(p => p.Side + p.Title + string.Join(",", p.Fields.ConvertAll(f => f.Label))));
        public bool Save(int slot, out string error)
        {
            if (!Apply(out error)) return false;
            var p = new Preset { schema = Schema(), values = fields.ConvertAll(f => f.Value).ToArray() };
            PlayerPrefs.SetString(presetKey + slot, JsonUtility.ToJson(p));
            PlayerPrefs.Save();
            return true;
        }
        public bool Load(int slot, out string error)
        {
            error = "这个预设位还没有保存数值";
            if (!PlayerPrefs.HasKey(presetKey + slot)) return false;
            error = "预设与当前阵容不兼容";
            Preset p;
            try { p = JsonUtility.FromJson<Preset>(PlayerPrefs.GetString(presetKey + slot)); }
            catch (ArgumentException) { return false; }
            if (p == null || p.schema == null || p.values == null) return false;
            string schema = Schema();
            bool sharedLoss = p.schema.Contains("连接反噬 · %");
            if (sharedLoss)
                schema = schema.Replace(FirstPhaseLossLabel + "," + SecondPhaseLossLabel, "连接反噬 · %");
            // The old skills stored one base chance and no durability or growth fields.
            bool oldSkills = p.schema != schema;
            if (oldSkills && p.schema != schema.Replace("化物器伥", "万物有灵")
                .Replace("," + ExtraHitsLabel, "")
                .Replace(DivisionBaseLabel + "," + DivisionGrowthLabel, "分裂概率 · %")) return false;
            bool Missing(Field f) => oldSkills && (f.Label == ExtraHitsLabel || f.Label == DivisionGrowthLabel);
            int expected = 0;
            foreach (var f in fields)
                if (!Missing(f) && (!sharedLoss || f.Label != FirstPhaseLossLabel)) expected++;
            if (p.values.Length != expected) return false;
            int index = 0;
            foreach (var f in fields)
            {
                if (Missing(f)) { f.Draft = Field.Format(f.Original); continue; }
                f.Draft = Field.Format(p.values[index]);
                // Older presets stored one value for both phases. Read it again for phase two.
                if (!sharedLoss || f.Label != FirstPhaseLossLabel) index++;
            }
            error = null;
            return true;
        }

    }
}
