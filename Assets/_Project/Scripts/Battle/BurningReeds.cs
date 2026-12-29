using System.Collections.Generic;
using UnityEngine;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Battle
{
    public sealed class FireField
    {
        public FactionSide Side { get; internal set; }
        public float X { get; internal set; }
        public float Elapsed { get; internal set; }
        internal float Lifetime, Width, Spread;
        public float Radius => Width * .5f * (Spread <= 0 ? 1 : Mathf.Clamp01((Elapsed + .02f) / Spread));
    }

    public sealed partial class BattleSimulation
    {
        private readonly List<FireField> _fields = new List<FireField>();
        public IReadOnlyList<FireField> Fields => _fields;

        private void TryLightReeds(FactionSide side)
        {
            float distance = float.MaxValue, center = 0;
            foreach (var u in _units)
            {
                if (u.Side != side || !u.CanFight || u.IsEmber || u.IsDrone || u.IsBlade) continue;
                foreach (var t in _units)
                {
                    if (t.Side == side || !t.CanFight || t.IsEmber || t.IsDrone || t.IsBlade) continue;
                    float gap = Mathf.Abs(u.X - t.X);
                    if (gap > Mathf.Max(u.Reach, t.Reach) || gap >= distance) continue;
                    distance = gap;
                    center = (u.X + t.X) / 2;
                }
            }
            if (distance == float.MaxValue) return;
            var f = Fire(side);
            _waitingFire[(int)side] = false;
            _fields.Add(new FireField { Side = side, X = center, Width = f.fieldWidth, Spread = f.spreadTime, Lifetime = f.baseDurationSeconds });
            Skill(side).SetWindow(f.baseDurationSeconds);
            _bus.Publish(new TerraEvent(TerraCue.Reeds, side, center));
        }

        // A single transition per leader. Rekindle the strips already on the map
        // and light the immediate front. Overlap still ticks only once per victim.
        private void KindleFront(BattleUnitState leader, DublinnSkillSO rules)
        {
            foreach (var field in _fields)
                if (field.Side == leader.Side)
                    field.Lifetime = Mathf.Max(field.Lifetime, field.Elapsed + rules.kindleDuration);
            float x = Mathf.Clamp(leader.X + leader.ForwardDirection * rules.fieldWidth * .4f, 0, LaneLength);
            _fields.Add(new FireField { Side = leader.Side, X = x, Width = rules.fieldWidth,
                Spread = rules.spreadTime * .5f, Lifetime = rules.kindleDuration });
            _bus.Publish(new TerraEvent(TerraCue.Kindle, leader.Side, leader.X, leader.VisualYOffset, leader.UnitId));
        }

        private void SmallFire(FactionSide side, float x)
        {
            var f = Fire(side);
            _fields.Add(new FireField { Side = side, X = x, Width = f.smallWidth, Lifetime = f.smallDuration });
        }

        private void IgniteImpact(BattleUnitState caster, BattleUnitState victim, float x)
        {
            var f = Fire(caster.Side);
            if (caster.IgnitionDelay <= 0)
            {
                SmallFire(caster.Side, x);
                caster.IgnitionDelay = f.igniteInterval;
            }
            AddBurn(victim, f, f.igniterBurn);
        }

        private void TickExposure(BattleUnitState u, float dt)
        {
            var own = Fire(u.Side);
            u.NearFlame = false;
            bool exposed = false;
            foreach (var field in _fields)
            {
                float gap = Mathf.Abs(u.X - field.X) - field.Radius;
                if (field.Side != u.Side) exposed |= gap <= 0;
                else if (own != null && gap <= own.proximity &&
                    (u.Ability == UnitAbility.FlameSoldier || u.Ability == UnitAbility.FlameGuard)) u.NearFlame = true;
            }
            // Being lit is independent of the post-burst elemental recovery timer.
            u.InHostileFire = exposed;
            if (u.Recovery > 0) return;
            if (!exposed || u.IsInvincible) { u.FlameTime = 0; return; }
            u.FlameTime += dt;
            if (u.FlameTime < 1f - .0001f) return;
            u.FlameTime = Mathf.Max(0, u.FlameTime - 1f);
            var fire = Fire(Other(u.Side));
            AddBurn(u, fire, fire.firePerSecond);
        }

        // Use the same countdown as the debuff and gauge. Crossing the last
        // whole second still deals damage, even when the timer just reached zero.
        private void TickScorchRecovery(BattleUnitState target, float dt)
        {
            float duration = target.RecoveryDuration;
            int before = Mathf.FloorToInt(duration - target.Recovery + .0001f);
            target.Recovery = Countdown(target.Recovery, dt);
            int after = Mathf.FloorToInt(duration - target.Recovery + .0001f);
            if (after == before) return;
            float damage = Fire(Other(target.Side)).scorchDamagePerSecond;
            if (damage <= 0f) return;
            for (int tick = before; tick < after && target.CanFight && !target.IsEmber; ++tick)
                ApplyHitToUnit(target, damage, 0f, HitEffectKind.ScorchTick, -target.ForwardDirection);
        }

        // Only direct hits from the Igniter and Eblana receive the bonus.
        private float ScorchAttackDamage(BattleUnitState target, float damage)
        {
            if (target.Recovery <= 0f) return damage;
            return damage + damage * Fire(Other(target.Side)).scorchAttackBonus;
        }

        private void AddBurn(BattleUnitState target, DublinnSkillSO f, float amount)
        {
            if (!target.CanFight || target.IsEmber || target.IsDrone || target.IsBlade || target.IsRelic || target.IsInvincible ||
                target.Recovery > 0 || amount <= 0) return;
            target.BurnLimit = target.Definition.tier == 4 ? f.bossLimit : f.normalLimit;
            target.Burn += amount;
            if (target.Burn < target.BurnLimit) return;
            target.Burn = target.FlameTime = 0;
            target.Recovery = target.RecoveryDuration = f.recovery;
            ApplyHitToUnit(target, f.burstDamage, 0f, HitEffectKind.Scorch, -target.ForwardDirection);
        }

        private void Blast(FactionSide side, float x, float radius, int limit, float damage, float burn, HitEffectKind kind, BattleUnitState host = null)
        {
            // An exact two-tile hit can round to 2.000002. Preserve the old
            // boundary for saved, target-capped versions of Dominion.
            if (kind == HitEffectKind.Dominion && limit == int.MaxValue) radius += .00001f;
            _area.Clear();
            foreach (var u in _units)
                if (u.Side != side && u.CanFight && !u.IsDrone && Mathf.Abs(x - u.X) <= radius)
                    _area.Add(u);
            _area.Sort((a,b) =>
            {
                if (a == b) return 0;
                if (a == host) return -1;
                if (b == host) return 1;
                int order = Mathf.Abs(a.X - x).CompareTo(Mathf.Abs(b.X - x));
                return order == 0 ? a.UnitId.CompareTo(b.UnitId) : order;
            });
            for (int i = 0; i < Mathf.Min(limit, _area.Count); ++i)
            {
                var target = _area[i];
                // Check each victim before this explosion adds elemental damage.
                float dealt = kind == HitEffectKind.Ignition || kind == HitEffectKind.Dominion
                    ? ScorchAttackDamage(target, damage) : damage;
                ApplyHitToUnit(target, dealt, 0, kind, -target.ForwardDirection);
                AddBurn(target, Fire(side), burn);
            }
            // Dominion can catch the tower at the host's feet. No tower debuff,
            // elemental build-up or extra target beyond the ordinary splash budget.
            if (kind == HitEffectKind.Dominion && _area.Count < limit)
            {
                var tower = side == FactionSide.Left ? RightBase : LeftBase;
                if (Mathf.Abs(tower.X - x) <= radius)
                    ApplyHitToBase(tower, damage, kind);
            }
        }
    }
}
