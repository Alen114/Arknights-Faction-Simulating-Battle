using System;
using UnityEngine;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Visual
{
    public static class UnitVisualFactory
    {
        // Enlarges battle-lane units by 20% for the expanded 62% lower viewport WITHOUT affecting upper Plinko standees!
        public const float BattleUnitScaleMultiplier = 1.20f;

        private static Func<Transform, UnitDefinitionSO, IUnitVisual> _spineCreator;
        private static Func<UnitDefinitionSO, float?> _spineWindupResolver;

        public static Shader DeathDissolveShader { get; private set; }
        public static Texture2D DeathDissolveNoiseTex { get; private set; }

        public static void ConfigureDeathDissolveResources(Shader deathShader, Texture2D dissolveNoise)
        {
            DeathDissolveShader = deathShader;
            DeathDissolveNoiseTex = dissolveNoise;
        }

        public static void RegisterSpineProvider(
            Func<Transform, UnitDefinitionSO, IUnitVisual> creator,
            Func<UnitDefinitionSO, float?> windupResolver)
        {
            _spineCreator = creator;
            _spineWindupResolver = windupResolver;
        }

        public static IUnitVisual CreateVisual(Transform parent, UnitDefinitionSO def, FactionSide side)
        {
            if (_spineCreator != null && def != null && def.spineAnimationMap != null && def.spineAnimationMap.skeletonDataAsset != null)
            {
                IUnitVisual spineVisual = _spineCreator(parent, def);
                if (spineVisual != null)
                {
                    spineVisual.Initialize(def, side);
                    return spineVisual;
                }
            }

            GameObject go = new GameObject("UnitVisual_" + (def != null ? def.unitId : "Unknown"));
            go.transform.SetParent(parent, false);
            PlaceholderUnitVisual placeholder = go.AddComponent<PlaceholderUnitVisual>();
            placeholder.Initialize(def, side);
            return placeholder;
        }

        public static float? ResolveWindupSeconds(UnitDefinitionSO def)
        {
            if (_spineWindupResolver != null && def != null && def.spineAnimationMap != null && def.spineAnimationMap.skeletonDataAsset != null)
            {
                return _spineWindupResolver(def);
            }
            return null;
        }
    }
}
