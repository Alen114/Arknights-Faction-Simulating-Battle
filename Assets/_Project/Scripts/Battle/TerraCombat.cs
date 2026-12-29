using System.Collections.Generic;
using UnityEngine;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Battle
{
    public enum TerraCue { Reeds, Ignite, Detonate, Reborn, Shield, Cleaner, Execution, Car, WolfStrike, FearCage,
        EmberBorn, NewLife, CarDestroyed, Kindle }
    public readonly struct TerraEvent
    {
        public readonly TerraCue Cue;
        public readonly FactionSide Side;
        public readonly float X, Y, Radius;
        public readonly int UnitId;
        public TerraEvent(TerraCue cue, FactionSide side, float x, float y = 0, int unitId = 0, float radius = 0)
        {
            Cue = cue; Side = side; X = x; Y = y; UnitId = unitId; Radius = radius;
        }
    }

    public sealed partial class BattleUnitState
    {
        public UnitAbility Ability => Definition.ability;
        public bool IsCleaner => Ability == UnitAbility.Cleaner;
        public bool Executing => ExecutionTime > 0;
        public bool IsEmber { get; private set; }
        public bool Returned { get; private set; }
        public float EmberRemaining => EmberTime;
        public bool EmberBlocked { get; internal set; }
        public bool EmberRising => IsEmber && IsAlive && EmberRemaining <=
            (Ability == UnitAbility.FlameGuard ? 1.2f : 1f);
        public bool NearFlame { get; internal set; }
        public bool InHostileFire { get; internal set; }
        public bool Sealed => SealTime > 0;
        public bool Frightened => FearCaster != null;
        public float MenaceRadius { get; internal set; }
        public bool Menacing => MenaceRadius > 0;
        public float MenaceSlow { get; internal set; }
        public bool CarEngaged { get; internal set; }
        public int SecondRitualTargetId { get; internal set; }
        public bool Kindled { get; internal set; }
        public bool MarkedForNewLife { get; internal set; }
        internal float EmpoweredAttack;
        public const int KindleStartFrame = 237;
        public float Burn { get; internal set; }
        public float BurnLimit { get; internal set; }
        public float Recovery { get; internal set; }
        public float RecoveryDuration { get; internal set; }
        internal float FlameTime, SealTime, SealProtection, CastDelay, ShieldTime, LostLife, EmberTime;
        internal float FearTime, FearStart, FearSlow, ExecutionTime, IgnitionDelay;
        internal int FearIndex;
        internal bool Sacrificed, SecondStrike, CleanerReady;
        internal BattleUnitState FearCaster;
        internal void CooldownSecondsForExecution(float interval) => CooldownSeconds = Mathf.Max(.05f, interval - WindupSeconds);

        internal void SetShield(float amount, float seconds)
        {
            MaxShield = CurrentShield = amount;
            ShieldTime = seconds;
        }

        internal void IntoEmber(DublinnSkillSO rules)
        {
            bool guard = Ability == UnitAbility.FlameGuard;
            IsEmber = true;
            CurrentHp = guard ? rules.guardHits : rules.soldierHits;
            EmberTime = guard ? rules.guardDelay : rules.soldierDelay;
            RevealDelay = 0f;
            Phase = UnitActionPhase.Move;
            ResetToMoveAfterWhiff();
            Stun = Bleed = Mark = Burn = Recovery = FlameTime = 0f;
            FearCaster = null;
            Hidden = true;
            NearFlame = InHostileFire = false;
        }

        internal void ReturnFromEmber(float fraction)
        {
            IsEmber = false;
            EmberBlocked = false;
            Hidden = false;
            RevealDelay = 0f;
            Returned = true;
            CurrentHp = MaxHp * fraction;
            ResetToMoveAfterWhiff();
        }
    }

    public sealed partial class BattleSimulation
    {
        public bool IsTerraMatch { get; }
        private readonly bool[] _waitingFire = new bool[2];
        private readonly float[] _newLifeDelay = new float[2];
        private readonly bool[] _leaderPresent = new bool[2];
        private readonly List<BattleUnitState> _area = new List<BattleUnitState>();

        private DublinnSkillSO Fire(FactionSide side) => Skill(side).Definition as DublinnSkillSO;
        private SiracusaSkillSO Family(FactionSide side) => Skill(side).Definition as SiracusaSkillSO;
        private static FactionSide Other(FactionSide side) => side == FactionSide.Left ? FactionSide.Right : FactionSide.Left;
        private UnitDefinitionSO Infantry(FactionSide side) => (side == FactionSide.Left ? _setup.leftFaction : _setup.rightFaction).roster[0];

        // Both Prop/Invisible components disable concealment on contact. Once a
        // frontliner reveals the ash, supporting fire can also hit it.
        private bool UpdateEmberStealth(BattleUnitState u, DublinnSkillSO rules, float dt)
        {
            bool blocked = NearOpponent(u, rules.detectionRange)
                || Mathf.Abs(EnemyBaseX(u.Side) - u.X) <= rules.detectionRange;
            u.EmberBlocked = blocked;
            u.RevealDelay = blocked ? rules.emberRestoreDelay : Countdown(u.RevealDelay, dt);
            u.Hidden = !blocked && u.RevealDelay <= 0f;
            return blocked;
        }

        private BattleUnitState AddAt(FactionSide side, UnitDefinitionSO def, float x, float y)
        {
            if (SingleLine) y = 0f;
            float windup = CustomWindupResolver?.Invoke(def) ?? def.attackInterval * def.attackWindupRatio;
            var unit = new BattleUnitState(_nextUnitId++, side, def, Mathf.Clamp(x, 0, LaneLength), y, windup);
            if (HasEpisodeThreeFactions) PrepareEpisodeThreeUnit(unit);
            if (unit.IsCleaner) unit.CleanerReady = unit.Hidden = true;
            _units.Add(unit);
            _bus.Publish(new UnitSpawnedEvent(unit.UnitId, side, def, unit.X, y));
            return unit;
        }

        private void RequestTerraSkill(FactionSide side)
        {
            if (IsEnded) return;
            if (Fire(side) != null) _waitingFire[(int)side] = true;
            if (Family(side) != null) CallCleaner(side);
        }

        private void TickTerra(float dt)
        {
            _leaderPresent[0] = _leaderPresent[1] = false;
            foreach (var unit in _units)
            {
                // Age existing burns before any explosions can start a new one.
                if (unit.CanFight && unit.Recovery > 0) TickScorchRecovery(unit, dt);
                if (unit.CanFight && unit.Ability == UnitAbility.Eblana) _leaderPresent[(int)unit.Side] = true;
            }
            for (int i = 0; i < 2; ++i)
            {
                _newLifeDelay[i] = Countdown(_newLifeDelay[i], dt);
                if (_waitingFire[i]) TryLightReeds((FactionSide)i);
            }
            TickAftermath(dt);
            int count = _units.Count;
            for (int i = 0; i < count; ++i)
            {
                var u = _units[i];
                if (u.Sealed)
                {
                    u.SealTime = Countdown(u.SealTime, dt);
                    if (!u.CanFight || u.IsEmber || !u.Sealed)
                    {
                        u.SealTime = 0;
                        var side = Other(u.Side);
                        var f = Fire(side);
                        _bus.Publish(new TerraEvent(TerraCue.Detonate, side, u.X, u.VisualYOffset, u.UnitId, f.explosionRadius));
                        int limit = f.dominionHitsAll ? int.MaxValue : f.targets;
                        Blast(side, u.X, f.explosionRadius, limit, f.damage, f.burn, HitEffectKind.Dominion, u);
                        if (IsEnded) return;
                    }
                }
                if (!u.CanFight || u.IsDrone || u.IsBlade) continue;
                if (u.Ability == UnitAbility.Igniter)
                    u.MarkedForNewLife = _leaderPresent[(int)u.Side] && _newLifeDelay[(int)u.Side] <= 0;
                if (u.IsEmber)
                {
                    var rule = Fire(u.Side);
                    if (!UpdateEmberStealth(u, rule, dt))
                        u.Slide(EnemyBaseX(u.Side), dt * rule.emberSpeed / Mathf.Max(.01f, u.Definition.moveSpeed));
                    u.EmberTime = Countdown(u.EmberTime, dt);
                    if (u.EmberTime <= 0f)
                    {
                        u.ReturnFromEmber(rule.reviveHp);
                        _bus.Publish(new TerraEvent(TerraCue.Reborn, u.Side, u.X, u.VisualYOffset));
                    }
                    continue;
                }
                if (u.Ability == UnitAbility.FamilyCar && !u.CarEngaged)
                    u.CarEngaged = NearOpponent(u, u.Reach);
                u.CastDelay = Countdown(u.CastDelay, dt);
                u.SealProtection = Countdown(u.SealProtection, dt);
                u.IgnitionDelay = Countdown(u.IgnitionDelay, dt);
                if (u.ShieldTime > 0 && (u.ShieldTime = Countdown(u.ShieldTime, dt)) <= 0) u.SetShield(0, 0);
                if (u.Frightened) TickFear(u, dt);
                if (u.CanFight && !u.IsEmber) TickExposure(u, dt);
            }
            UpdateMenace();
            for (int i = _fields.Count - 1; i >= 0; --i)
            {
                var field = _fields[i];
                field.Elapsed += dt;
                if (field.Elapsed + .0001f >= field.Lifetime) _fields.RemoveAt(i);
            }
        }

        private void ClearTerra()
        {
            _fields.Clear();
            _aftermath.Clear();
            _waitingFire[0] = _waitingFire[1] = false;
            // Stop the two effect timers at the same point as their visuals.
            // SetWindow leaves the next charge and the final score intact.
            if (LeftSkill.IsActive && (Fire(FactionSide.Left) != null || Family(FactionSide.Left) != null))
                LeftSkill.SetWindow(0);
            if (RightSkill.IsActive && (Fire(FactionSide.Right) != null || Family(FactionSide.Right) != null))
                RightSkill.SetWindow(0);
            foreach (var u in _units)
            {
                u.SealTime = u.ExecutionTime = 0;
                u.Recovery = 0f;
                u.FearCaster = null;
                u.MenaceRadius = 0f;
                u.MenaceSlow = 0f;
                u.NearFlame = u.InHostileFire = false;
            }
        }

        // Store the fall position. Enqueuing avoids invalidating active melee and area hit lists.
        private sealed class Aftermath
        {
            internal BattleUnitState Unit;
            internal float Delay;
            internal bool NewLife;
        }
        private readonly List<Aftermath> _aftermath = new List<Aftermath>();
        private bool HandleTerraDeath(BattleUnitState u)
        {
            u.Recovery = 0f;
            if (u.IsEmber) return false;
            if (u.Ability == UnitAbility.FlameSoldier || u.Ability == UnitAbility.FlameGuard)
            {
                if (u.Returned) return false;
                var fire = Fire(u.Side);
                u.IntoEmber(fire);
                UpdateEmberStealth(u, fire, 0f);
                _bus.Publish(new TerraEvent(TerraCue.EmberBorn, u.Side, u.X, u.VisualYOffset));
                return true;
            }
            if (u.Ability == UnitAbility.Igniter)
            {
                bool newLife = false;
                if (_newLifeDelay[(int)u.Side] <= 0)
                    foreach (var ally in _units)
                        if (ally.Side == u.Side && ally.CanFight && ally.Ability == UnitAbility.Eblana)
                        {
                            _newLifeDelay[(int)u.Side] = Fire(u.Side).newLifeInterval;
                            newLife = true;
                            break;
                        }
                _aftermath.Add(new Aftermath { Unit = u, Delay = 14f/30f, NewLife = newLife });
            }
            else if (u.Ability == UnitAbility.FamilyCar)
            {
                if (u.CarEngaged) _aftermath.Add(new Aftermath { Unit = u, Delay = 20f/30f });
                else _bus.Publish(new TerraEvent(TerraCue.CarDestroyed, u.Side, u.X, u.VisualYOffset));
            }
            else if (u.IsCleaner && u.Executing) Skill(u.Side).SetWindow(0);
            return false;
        }

        private void TickAftermath(float dt)
        {
            for (int i = _aftermath.Count - 1; i >= 0; --i)
            {
                var item = _aftermath[i];
                if ((item.Delay = Countdown(item.Delay, dt)) > 0) continue;
                _aftermath.RemoveAt(i);
                var u = item.Unit;
                if (u.Ability == UnitAbility.FamilyCar)
                {
                    int count = Family(u.Side).passengers;
                    for (int k = 0; k < count && CountAliveUnits(u.Side) < _setup.maxUnitsPerSide; ++k)
                        AddAt(u.Side, Infantry(u.Side), u.X - k * .24f * u.ForwardDirection, _rng.NextFloat(-.6f, .6f));
                    _bus.Publish(new TerraEvent(TerraCue.Car, u.Side, u.X, u.VisualYOffset, u.UnitId));
                }
                else
                {
                    var f = Fire(u.Side);
                    SmallFire(u.Side, u.X);
                    _bus.Publish(new TerraEvent(TerraCue.Ignite, u.Side, u.X, u.VisualYOffset, u.UnitId));
                    Blast(u.Side, u.X, f.deathRadius, int.MaxValue, f.deathDamage, f.deathBurn, HitEffectKind.Ignition);
                    if (item.NewLife && CountAliveUnits(u.Side) < _setup.maxUnitsPerSide)
                    {
                        AddAt(u.Side, Infantry(u.Side), u.X, u.VisualYOffset).IntoEmber(f);
                        _bus.Publish(new TerraEvent(TerraCue.NewLife, u.Side, u.X, u.VisualYOffset));
                    }
                }
            }
        }

        private bool StartTerraSkill(BattleUnitState caster)
        {
            if (caster.Ability == UnitAbility.Eblana)
            {
                var f = Fire(caster.Side);
                if (!caster.Sacrificed && caster.CurrentHp <= caster.MaxHp * f.sacrificeAt)
                {
                    var first = FindSoldier(caster);
                    if (first != null)
                    {
                        caster.SecondRitualTargetId = f.sacrifices > 1 ? FindSoldier(caster, first)?.UnitId ?? 0 : 0;
                        StartWindup(caster, AttackMode.Sacrifice, first.UnitId, false);
                        return true;
                    }
                }
                if (!caster.Kindled && caster.CurrentHp <= caster.MaxHp * f.kindleAt && NearOpponent(caster, f.castRange))
                {
                    caster.Kindled = true;
                    caster.EmpoweredAttack = f.empoweredAttack;
                    StartWindup(caster, AttackMode.Kindle, 0, false);
                    return true;
                }
                if (caster.CastDelay > 0) return false;
                var target = SkillTarget(caster, f.castRange, true);
                if (target != null)
                {
                    caster.SecondRitualTargetId = caster.Kindled ? SkillTarget(caster, f.castRange, true, target)?.UnitId ?? 0 : 0;
                    StartWindup(caster, AttackMode.Dominion, target.UnitId, false);
                    return true;
                }
            }
            if (caster.Ability == UnitAbility.Zaaro && caster.CastDelay <= 0)
            {
                var target = SkillTarget(caster, Family(caster.Side).terrorRange, false);
                if (target != null)
                {
                    StartWindup(caster, AttackMode.Terror, target.UnitId, false);
                    return true;
                }
            }
            return false;
        }

        private BattleUnitState SkillTarget(BattleUnitState caster, float range, bool dominion, BattleUnitState skip = null)
        {
            BattleUnitState best = null;
            foreach (var other in _units)
            {
                if (other == skip || other.Side == caster.Side || !other.Targetable || other.IsInvincible || other.IsEmber || other.IsBlade ||
                    (dominion ? other.SealProtection > 0 || other.Sealed : other.Frightened) ||
                    Mathf.Abs(other.X - caster.X) > range) continue;
                if (best == null || other.Power > best.Power) best = other;
            }
            return best;
        }

        private bool CastTerraSkill(BattleUnitState u)
        {
            var locked = FindAliveUnitById(u.LockedTargetUnitId);
            u.ClearTargetLock();
            if (u.Mode == AttackMode.Terror) return CastTerror(u);
            var f = Fire(u.Side);
            if (u.Mode == AttackMode.Kindle)
            {
                KindleFront(u, f);
                return true;
            }
            if (u.Mode == AttackMode.Sacrifice)
            {
                int count = 0;
                for (; count < f.sacrifices; ++count)
                {
                    var ally = FindSoldier(u);
                    if (ally == null) break;
                    ally.RemoveImmediately();
                    if (!HandleTerraDeath(ally)) _bus.Publish(new UnitDiedEvent(ally.UnitId, ally.Side, ally.Definition));
                }
                if (count == 0) return false;
                u.Sacrificed = true;
                u.SetShield(f.shieldPerSoldier * count, f.shieldTime);
                _bus.Publish(new TerraEvent(TerraCue.Shield, u.Side, u.X, u.VisualYOffset, u.UnitId));
                return true;
            }
            var target = locked != null && locked.Targetable && !locked.IsInvincible && !locked.IsEmber &&
                !locked.Sealed && locked.SealProtection <= 0 && Mathf.Abs(locked.X - u.X) <= f.castRange
                ? locked : SkillTarget(u, f.castRange, true);
            if (target == null) return false;
            target.SealTime = f.sealDuration;
            target.SealProtection = f.retargetDelay;
            if (u.Kindled)
            {
                var second = SkillTarget(u, f.castRange, true);
                if (second != null)
                {
                    second.SealTime = f.sealDuration;
                    second.SealProtection = f.retargetDelay;
                }
            }
            u.CastDelay = f.cooldown;
            return true;
        }

        // Combat_a strikes once at frame 29. Combat_b sweeps at 15 and thrusts at 40.
        // Re-evaluate the front line for the second blow even when the first victim fell.
        private bool StrikeSpear(BattleUnitState caster, bool second)
        {
            var rules = Fire(caster.Side);
            caster.SecondStrike = caster.Kindled && !second;
            caster.ClearTargetLock();
            if (_setup.meleeHitsAllInReach)
                CollectMeleeSweep(caster, rules.spearReach, _area);
            else
            {
                _area.Clear();
                foreach (var enemy in _units)
                {
                    if (enemy.Side == caster.Side || !enemy.Targetable) continue;
                    float distance = (enemy.X - caster.X) * caster.ForwardDirection;
                    if (distance >= -MeleeImpactBackGrace && distance <= rules.spearReach + .35f) _area.Add(enemy);
                }
                _area.Sort((a, b) =>
                {
                    int cmp = Mathf.Abs(a.X - caster.X).CompareTo(Mathf.Abs(b.X - caster.X));
                    return cmp == 0 ? a.UnitId.CompareTo(b.UnitId) : cmp;
                });
            }
            var kind = !caster.Kindled ? HitEffectKind.LeaderSpear :
                second ? HitEffectKind.LeaderThrust : HitEffectKind.LeaderSweep;
            int count = _setup.meleeHitsAllInReach ? _area.Count : Mathf.Min(rules.spearTargets, _area.Count);
            for (int i = 0; i < count; i++)
            {
                float push = caster.SecondStrike ? 0 : caster.ForwardDirection * caster.Definition.knockbackForce;
                var target = _area[i];
                ApplyHitToUnit(target, ScorchAttackDamage(target, caster.Power), push, kind,
                    caster.ForwardDirection, caster.X, caster.Definition.unitId);
            }
            return _area.Count > 0 || caster.SecondStrike;
        }

        private BattleUnitState FindSoldier(BattleUnitState u, BattleUnitState skip = null)
        {
            float range = Fire(u.Side).sacrificeRange;
            foreach (var ally in _units)
                if (ally != skip && ally.Side == u.Side && ally.CanFight && !ally.IsEmber &&
                    ally.Definition.tier == 1 && ally.Ability == UnitAbility.FlameSoldier &&
                    (range <= 0f || Mathf.Abs(u.X - ally.X) <= range)) return ally;
            return null;
        }
    }
}
