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
        // Presentation only. No collisions, retargeting or mutations of BattleUnitState here.
        private readonly List<BattleUnitState> _formation = new List<BattleUnitState>(64);
        private readonly Dictionary<int, float> _formationX = new Dictionary<int, float>(64);
        private System.Comparison<BattleUnitState> _compareLine;

        public float DisplayOffset(int id) =>
            id > 0 && _unitViews.TryGetValue(id, out var view) ? view.DisplayShift : 0f;

        private static int Priority(BattleUnitState u) =>
            u.IsEmber ? 0 : u.IsCleaner ? 4 : u.Definition.tier >= 4 ? 5 : u.Definition.tier;

        private static int RenderOrder(BattleUnitState u) =>
            !u.IsAlive ? 310 : u.IsCleaner ? (u.Executing ? 415 : 414) :
                u.Definition.tier == 4 ? 405 : 340 + Priority(u) * 11;

        private float OrderKey(BattleUnitState u)
        {
            // A rank allowed to step forward must never promote itself on the
            // next frame merely because the layout just placed it in front.
            float position = u.X * u.ForwardDirection;
            if (Priority(u) != 5) return position;
            return position + Mathf.Clamp(DisplayOffset(u.UnitId) * u.ForwardDirection, -.94f, 0f);
        }

        private int CompareFront(BattleUnitState a, BattleUnitState b)
        {
            int side = (int)a.Side - (int)b.Side;
            if (side != 0) return side;
            int rank = Priority(b) - Priority(a);
            if (rank != 0) return rank;
            // Retain the previous order when tiny differences in attack timing move
            // one boss past the other by only a fraction of a tile.
            int front = OrderKey(b).CompareTo(OrderKey(a));
            return front != 0 ? front : a.UnitId.CompareTo(b.UnitId);
        }

        private static float Separation(int rank, int other)
        {
            if (rank == 5) return 2.45f;
            if (rank == 4) return other == 5 ? 2.04f : 1.48f;
            if (rank == 3) return other >= 4 ? 1.44f : .97f;
            if (rank == 2) return other >= 4 ? 1.16f : .64f;
            if (rank == 1) return other >= 3 ? .79f : .46f;
            return .32f;
        }

        private void PlanFormation(IReadOnlyList<BattleUnitState> units)
        {
            _formation.Clear();
            _formationX.Clear();
            for (int i = 0; i < units.Count; i++)
                if (units[i].IsAlive) _formation.Add(units[i]);
            if (_compareLine == null) _compareLine = CompareFront;
            _formation.Sort(_compareLine);

            // Place important silhouettes first. Prefer a shallow second rank over pushing
            // a melee unit out of reach. A crowded line can still overlap at the edges.
            for (int i = 0; i < _formation.Count; ++i)
            {
                var u = _formation[i];
                bool placed = _unitViews.TryGetValue(u.UnitId, out var entry) && entry.Placed;
                float stride = placed ? (u.X - entry.LastSimX) * u.ForwardDirection : 0f;
                // Feet stay planted through windup, recoil, and changes in neighbouring ranks.
                // Only genuine forward travel can pay for a spacing adjustment.
                if (placed && stride <= 0f)
                {
                    _formationX[u.UnitId] = Mathf.Clamp(u.X + entry.DisplayShift, 0f, _sim.LaneLength);
                    continue;
                }
                int rank = Priority(u);
                int limit = rank == 5 ? 15 : rank == 4 ? 21 : rank == 2 ? 24 : rank == 3 ? 9 : 6;
                int front = rank == 4 ? 6 : rank == 2 ? 3 : rank == 5 ? 0 : 1;
                float best = float.PositiveInfinity, x = u.X;
                for (int step = 0; step <= limit + front; ++step)
                {
                    float back = (step <= limit ? step : limit - step) * .17f;
                    float candidate = Mathf.Clamp(u.X - u.ForwardDirection * back, 0, _sim.LaneLength);
                    float cost = Mathf.Abs(back) * (back < 0 ? .31f : .09f);
                    if (cost >= best) continue;
                    for (int j = i - 1; j >= 0; --j)
                    {
                        var other = _formation[j];
                        if (other.Side != u.Side || cost >= best) break;
                        float anchor = _formationX[other.UnitId];
                        // Zaaro's head is well ahead of his pivot. A mask placed
                        // between two pivots can completely hide the second red eye.
                        bool avoidHead = rank == 4 && other.Ability == UnitAbility.Zaaro;
                        if (avoidHead) anchor += other.ForwardDirection * 1.38f;
                        float distance = Mathf.Abs(candidate - anchor);
                        if (distance > 2.45f) continue;
                        float spacing = avoidHead ? 1.58f : Separation(rank, Priority(other));
                        if (distance >= spacing) continue;
                        float overlap = 1f - distance / spacing;
                        // Spread several similar silhouettes across the available
                        // width instead of hiding one directly behind another.
                        cost += rank == 1 || rank == 2 ? 2f * overlap * overlap : overlap;
                    }
                    if (cost >= best) continue;
                    best = cost;
                    x = candidate;
                    if (best <= 0) break;
                }
                if (placed)
                {
                    float desired = (x - u.X - entry.DisplayShift) * u.ForwardDirection;
                    float adjust = Mathf.Clamp(desired, -.72f * stride, .24f * stride);
                    x = Mathf.Clamp(u.X + entry.DisplayShift + adjust * u.ForwardDirection, 0f, _sim.LaneLength);
                }
                // Later ranks see the actual occupied space, never an unreachable ideal slot.
                _formationX[u.UnitId] = x;
            }

            // Reserve the space occupied by heads before placing any bars.
            foreach (var u in _formation)
            {
                if (Priority(u) < 4) continue;
                float x = _formationX[u.UnitId];
                bool wolf = u.Ability == UnitAbility.Zaaro;
                if (wolf) x += u.ForwardDirection * 1.16f;
                float width = u.IsCleaner ? 1.16f : wolf ? 3.14f : 1.82f;
                float height = u.IsCleaner ? 3.14f : wolf ? 3.67f : 3.78f;
                _barBounds.Add(new Rect(_laneOriginX + x - width * .5f, _laneBaseY + 2.08f, width, height - 2.08f));
            }
        }
    }
}
