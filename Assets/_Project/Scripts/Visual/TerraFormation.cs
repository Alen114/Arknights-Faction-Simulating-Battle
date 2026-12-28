using System.Collections.Generic;
using ArknightsPlinko.Battle;
using ArknightsPlinko.Data;
using UnityEngine;

namespace ArknightsPlinko.Visual
{
    public interface IFormationVisual
    {
        void SetFormationOrder(int order);
    }

    public sealed partial class BattleScenePresenter
    {
        // Read back the rendered pivot for capture diagnostics. Never feed this
        // value back into the position of a unit, projectile or hit effect.
        public float DisplayOffset(int id)
        {
            if (!_unitViews.TryGetValue(id, out var view) || view.Visual?.RootObject == null) return 0f;
            return view.Visual.RootObject.transform.position.x - (_laneOriginX + view.LastSimX);
        }

        private static int RenderOrder(BattleUnitState u) =>
            !u.IsAlive ? 310 : u.IsCleaner ? (u.Executing ? 415 : 414) :
                u.Definition.tier == 4 ? 405 : 340 + (u.IsEmber ? 0 : u.Definition.tier) * 11;

        // Only meters avoid other silhouettes. Units keep their actual lane X.
        private void ReserveHeadSpace(IReadOnlyList<BattleUnitState> units)
        {
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!u.IsAlive || u.IsEmber || (!u.IsCleaner && u.Definition.tier < 4)) continue;
                float x = u.X;
                bool wolf = u.Ability == UnitAbility.Zaaro;
                if (wolf) x += u.ForwardDirection * 1.16f;
                float width = u.IsCleaner ? 1.16f : wolf ? 3.14f : 1.82f;
                float height = u.IsCleaner ? 3.14f : wolf ? 3.67f : 3.78f;
                _barBounds.Add(new Rect(_laneOriginX + x - width * .5f, _laneBaseY + 2.08f, width, height - 2.08f));
            }
        }
    }
}
