using System.Collections.Generic;
using UnityEngine;

namespace ArknightsPlinko.Data
{
    [CreateAssetMenu(menuName = "Arknights Plinko/Unit Definition", fileName = "Unit_")]
    public class UnitDefinitionSO : ScriptableObject
    {
        [Header("基础信息")]
        public string unitId = "unit_default";
        public string displayName = "新单位";
        [Range(1, 4)] public int tier = 1;
        public UnitArchetype archetype = UnitArchetype.Melee;
        public UnitAbility ability;
        public UnitDefinitionSO summon;
        [Header("专属参数 · 未绑定时沿用第一期默认值")]
        public SkullSettingsSO skullSettings;
        public BloodKnightSettingsSO bloodKnightSettings;

        [Header("下层弹珠出兵参数")]
        [Min(1)] public int plinkoBallCost = 1;
        [Min(0f)] public float unlockAtSeconds = 0f;

        [Header("战斗核心数值")]
        [Min(1f)] public float maxHp = 220f;
        [Min(0f)] public float initialShield = 0f;
        [Min(0f)] public float attackDamage = 35f;
        [Min(0.15f)] public float attackInterval = 2.0f;
        [Range(0.1f, 0.9f)] public float attackWindupRatio = 0.4f;
        [Min(0.2f)] public float attackRange = 1.4f;
        [Min(1)] public int maxTargets = 1;
        [Min(0f)] public float moveSpeed = 1.6f;
        [Min(0f)] public float knockbackForce = 0.25f;
        [Range(0f, 1f)] public float knockbackResist = 0f;
        [Min(0f)] public float projectileSpeed = 0f;

        [Header("弹道与打击特效")]
        public ProjectileVisualKind projectileKind = ProjectileVisualKind.Auto;
        [Min(0f)] public float projectileArcHeight = 0f;
        [Tooltip("心涛、集养者抛物线高度按水平射程乘系数，再限制在最小值和最大值之间。")]
        [Min(0f)] public float projectileArcFactor = .28f;
        [Min(0f)] public float projectileArcMin = .6f;
        [Min(0f)] public float projectileArcMax = 2.2f;
        [Min(0f)] public float projectileSplashRadius = 0f;

        [Header("视觉表现")]
        [Min(0.1f)] public float visualScale = 1.0f;
        public Color placeholderColor = Color.white;
        public Sprite iconSprite;
        public SpineAnimationMapSO spineAnimationMap;
        [Tooltip("从 Spine 动作导出的碰撞轮廓。未绑定的历史单位沿用原判定。")]
        public TextAsset contactMask;
        [HideInInspector] public float meleeReachPerScale;
        [System.NonSerialized] private ModelContact _contact;
        public ModelContact Contact => contactMask == null ? null : _contact ?? (_contact = new ModelContact(contactMask));
        public float AttackReach => meleeReachPerScale > 0f ? visualScale * meleeReachPerScale : attackRange;

        [Header("Phase 2 扩展特性插槽")]
        public List<UnitTraitSO> traits = new List<UnitTraitSO>();

        public static ProjectileVisualKind ResolveProjectileKind(UnitDefinitionSO def)
        {
            if (def == null) return ProjectileVisualKind.CrossbowBolt;
            if (def.projectileKind != ProjectileVisualKind.Auto) return def.projectileKind;

            string id = def.unitId != null ? def.unitId.ToLowerInvariant() : string.Empty;
            string nm = def.displayName ?? string.Empty;

            if (id.Contains("mortar") || id.Contains("cannon") || id.Contains("bomb") || id.Contains("rocket")
                || nm.Contains("炮") || nm.Contains("榴弹"))
            {
                return ProjectileVisualKind.ArtilleryShell;
            }

            if (id.Contains("wizard") || id.Contains("magic") || id.Contains("plkght") || id.Contains("cadkgt") || id.Contains("dekght_2")
                || nm.Contains("术师") || nm.Contains("学徒") || nm.Contains("烛骑士") || nm.Contains("凋零"))
            {
                return ProjectileVisualKind.ArtsOrb;
            }

            if (id.Contains("ncbow") || id.Contains("aruarw") || id.Contains("crossbow") || nm.Contains("弩"))
            {
                return ProjectileVisualKind.CrossbowBolt;
            }

            return ProjectileVisualKind.Arrow;
        }
    }
}
