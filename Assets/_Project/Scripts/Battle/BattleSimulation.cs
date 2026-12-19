using System;
using System.Collections.Generic;
using UnityEngine;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Battle
{
    public sealed class BattleSimulation : IDisposable
    {
        private struct PendingSpawn
        {
            public FactionSide Side;
            public UnitDefinitionSO Definition;
            public float? CustomWindupSeconds;
        }

        private struct ActivePurgeWave
        {
            public FactionSide DefendingSide;
            public float OriginX;
            public float CurrentRadius;
            public float Speed;
            public float MaxRadius;
        }

        public const float PurgeWaveSpeed = 26f;
        private const float PurgeWaveMargin = 6f;
        private const float DeadUnitCleanupDelay = 0.75f;
        private const float ProjectileFallbackRadius = 0.5f;

        private readonly MatchSetupSO _setup;
        private readonly MatchEventBus _bus;
        private readonly DeterministicRng _rng;
        private readonly List<BattleUnitState> _units = new List<BattleUnitState>();
        private readonly List<ProjectileState> _projectiles = new List<ProjectileState>();
        private readonly List<ActivePurgeWave> _purgeWaves = new List<ActivePurgeWave>();
        private readonly Queue<PendingSpawn> _leftSpawnQueue = new Queue<PendingSpawn>();
        private readonly Queue<PendingSpawn> _rightSpawnQueue = new Queue<PendingSpawn>();
        private readonly List<BattleUnitState> _targetScratch = new List<BattleUnitState>();

        private int _nextUnitId = 1;
        private int _nextProjectileId = 1;

        public IReadOnlyList<BattleUnitState> Units => _units;
        public IReadOnlyList<ProjectileState> Projectiles => _projectiles;
        public BaseTowerState LeftBase { get; }
        public BaseTowerState RightBase { get; }
        public FactionSkillController LeftSkill { get; }
        public FactionSkillController RightSkill { get; }
        public float LaneLength => _setup.laneLength;
        public bool IsEnded { get; private set; }
        public FactionSide? Winner { get; private set; }
        public Func<UnitDefinitionSO, float?> CustomWindupResolver { get; set; }

        public BattleSimulation(MatchSetupSO setup, MatchEventBus bus, DeterministicRng rng)
        {
            _setup = setup;
            _bus = bus;
            _rng = rng;

            LeftBase = new BaseTowerState(FactionSide.Left, 0f, setup.leftFaction.baseMaxHp);
            RightBase = new BaseTowerState(FactionSide.Right, setup.laneLength, setup.rightFaction.baseMaxHp);
            LeftSkill = new FactionSkillController(FactionSide.Left, setup.leftFaction.factionSkill, bus);
            RightSkill = new FactionSkillController(FactionSide.Right, setup.rightFaction.factionSkill, bus);

            _bus.Subscribe<SkillBallScoredEvent>(HandleSkillBallScored);
            _bus.Subscribe<UnitSpawnRequestedEvent>(HandleUnitSpawnRequested);
        }

        public void Dispose()
        {
            _bus.Unsubscribe<SkillBallScoredEvent>(HandleSkillBallScored);
            _bus.Unsubscribe<UnitSpawnRequestedEvent>(HandleUnitSpawnRequested);
        }

        public void EnqueueSpawn(FactionSide side, UnitDefinitionSO def, float? customWindupSeconds = null)
        {
            if (IsEnded || def == null) return;
            PendingSpawn item = new PendingSpawn { Side = side, Definition = def, CustomWindupSeconds = customWindupSeconds };
            if (side == FactionSide.Left) _leftSpawnQueue.Enqueue(item);
            else _rightSpawnQueue.Enqueue(item);
        }

        public void Tick(float dt)
        {
            if (IsEnded || dt <= 0f) return;

            LeftSkill.Tick(dt);
            RightSkill.Tick(dt);

            DrainSpawnQueue(FactionSide.Left, _leftSpawnQueue);
            DrainSpawnQueue(FactionSide.Right, _rightSpawnQueue);

            TickPurgeWaves(dt);

            for (int i = 0; i < _units.Count; i++)
            {
                BattleUnitState unit = _units[i];
                if (!unit.IsAlive)
                {
                    unit.AdvanceDeath(dt);
                    continue;
                }

                TickAliveUnit(unit, dt);
                if (IsEnded) return;
            }

            TickGramophoneTower(LeftBase, dt);
            TickGramophoneTower(RightBase, dt);

            TickProjectiles(dt);
            CleanupExpiredDeadUnits();
        }

        private void TickGramophoneTower(BaseTowerState tower, float dt)
        {
            if (tower == null || !tower.TickAttackReady(dt)) return;

            // 明日方舟 L-44 留声机标志性索敌：优先锁定射程内【最大生命值最高】的敌方单位
            BattleUnitState bestEnemy = null;
            float bestMaxHp = -1f;
            float bestDist = float.MaxValue;

            for (int i = 0; i < _units.Count; i++)
            {
                BattleUnitState u = _units[i];
                if (u.Side == tower.Side || !u.IsAlive) continue;
                float dist = Mathf.Abs(u.X - tower.X);
                if (dist > tower.AttackRange) continue;

                bool isBetter = bestEnemy == null
                    || u.MaxHp > bestMaxHp + 0.01f
                    || (Mathf.Approximately(u.MaxHp, bestMaxHp) && dist < bestDist);
                if (isBetter)
                {
                    bestEnemy = u;
                    bestMaxHp = u.MaxHp;
                    bestDist = dist;
                }
            }

            // 同时寻找范围内受伤最重（生命比例最低）的友方单位提供留声机治疗
            BattleUnitState injuredAlly = null;
            float lowestHpRatio = 0.999f;
            for (int i = 0; i < _units.Count; i++)
            {
                BattleUnitState u = _units[i];
                if (u.Side != tower.Side || !u.IsAlive || u.MaxHp <= 0f) continue;
                if (Mathf.Abs(u.X - tower.X) > tower.AttackRange) continue;
                float ratio = u.CurrentHp / u.MaxHp;
                if (ratio < lowestHpRatio)
                {
                    lowestHpRatio = ratio;
                    injuredAlly = u;
                }
            }

            if (bestEnemy == null && injuredAlly == null) return;

            tower.ResetAttackCooldown();
            bool healed = false;
            if (injuredAlly != null && tower.HealAmount > 0f)
            {
                float gained = injuredAlly.ApplyHeal(tower.HealAmount);
                if (gained > 0f)
                {
                    healed = true;
                    _bus.Publish(new UnitHealedEvent(injuredAlly.UnitId, injuredAlly.Side, gained, injuredAlly.X, injuredAlly.VisualYOffset));
                }
            }

            float targetX = bestEnemy != null ? bestEnemy.X : (injuredAlly != null ? injuredAlly.X : tower.X);
            if (bestEnemy != null)
            {
                _projectiles.Add(new ProjectileState(
                    _nextProjectileId++,
                    tower.Side,
                    tower.X,
                    bestEnemy.X,
                    0.95f,
                    tower.ProjectileSpeed,
                    tower.AttackDamage,
                    0f,
                    bestEnemy.UnitId,
                    false,
                    true));
            }

            _bus.Publish(new TowerAttackedEvent(tower.Side, tower.X, targetX, healed));
        }

        private void HandleSkillBallScored(SkillBallScoredEvent evt)
        {
            if (IsEnded) return;
            if (evt.Side == FactionSide.Left) LeftSkill.AddSkillBall();
            else RightSkill.AddSkillBall();
        }

        private void HandleUnitSpawnRequested(UnitSpawnRequestedEvent evt)
        {
            EnqueueSpawn(evt.Side, evt.Definition);
        }

        private void DrainSpawnQueue(FactionSide side, Queue<PendingSpawn> queue)
        {
            int aliveCount = CountAliveUnits(side);
            while (queue.Count > 0 && aliveCount < _setup.maxUnitsPerSide)
            {
                PendingSpawn req = queue.Dequeue();
                float startX = side == FactionSide.Left ? 0.25f : (_setup.laneLength - 0.25f);
                float yOffset = _rng.NextFloat(-0.6f, 0.6f);
                float windup = req.CustomWindupSeconds
                    ?? CustomWindupResolver?.Invoke(req.Definition)
                    ?? (req.Definition.attackInterval * req.Definition.attackWindupRatio);
                BattleUnitState unit = new BattleUnitState(_nextUnitId++, side, req.Definition, startX, yOffset, windup);
                _units.Add(unit);
                aliveCount++;

                _bus.Publish(new UnitSpawnedEvent(unit.UnitId, side, req.Definition, unit.X, unit.VisualYOffset));
            }
        }

        private void TickAliveUnit(BattleUnitState unit, float dt)
        {
            FactionSkillController skill = unit.Side == FactionSide.Left ? LeftSkill : RightSkill;

            switch (unit.Phase)
            {
                case UnitActionPhase.Move:
                    if (HasTargetInRange(unit))
                    {
                        unit.BeginWindup();
                    }
                    else
                    {
                        unit.MoveForward(skill.MoveSpeedMultiplier, dt, _setup.laneLength);
                    }
                    break;

                case UnitActionPhase.Windup:
                    if (unit.AdvanceWindup(dt))
                    {
                        ExecuteUnitAttack(unit, skill.AttackMultiplier);
                    }
                    break;

                case UnitActionPhase.Cooldown:
                    if (unit.AdvanceCooldown(dt))
                    {
                        if (HasTargetInRange(unit)) unit.BeginWindup();
                        else unit.MoveForward(skill.MoveSpeedMultiplier, 0f, _setup.laneLength);
                    }
                    break;
            }
        }

        private bool HasTargetInRange(BattleUnitState attacker)
        {
            float range = attacker.Definition.attackRange;
            for (int i = 0; i < _units.Count; i++)
            {
                BattleUnitState candidate = _units[i];
                if (candidate.Side == attacker.Side || !candidate.IsAlive) continue;
                float signedDist = (candidate.X - attacker.X) * attacker.ForwardDirection;
                if (signedDist >= -0.35f && signedDist <= range) return true;
            }

            BaseTowerState enemyBase = attacker.Side == FactionSide.Left ? RightBase : LeftBase;
            float baseDist = (enemyBase.X - attacker.X) * attacker.ForwardDirection;
            return enemyBase.IsAlive && baseDist <= range;
        }

        private void ExecuteUnitAttack(BattleUnitState attacker, float attackMultiplier)
        {
            float damage = attacker.Definition.attackDamage * attackMultiplier;
            CollectNearestTargets(attacker, _targetScratch);

            if (_targetScratch.Count > 0)
            {
                if (attacker.Definition.archetype == UnitArchetype.Ranged && attacker.Definition.projectileSpeed > 0f)
                {
                    for (int i = 0; i < _targetScratch.Count; i++)
                    {
                        BattleUnitState t = _targetScratch[i];
                        _projectiles.Add(new ProjectileState(
                            _nextProjectileId++, attacker.Side, attacker.X, t.X, attacker.VisualYOffset,
                            attacker.Definition.projectileSpeed, damage, attacker.Definition.knockbackForce,
                            t.UnitId, false));
                    }
                }
                else
                {
                    for (int i = 0; i < _targetScratch.Count; i++)
                    {
                        ApplyHitToUnit(_targetScratch[i], damage, attacker.ForwardDirection * attacker.Definition.knockbackForce);
                    }
                }
                return;
            }

            BaseTowerState enemyBase = attacker.Side == FactionSide.Left ? RightBase : LeftBase;
            float baseDist = (enemyBase.X - attacker.X) * attacker.ForwardDirection;
            if (!enemyBase.IsAlive || baseDist > attacker.Definition.attackRange) return;

            if (attacker.Definition.archetype == UnitArchetype.Ranged && attacker.Definition.projectileSpeed > 0f)
            {
                _projectiles.Add(new ProjectileState(
                    _nextProjectileId++, attacker.Side, attacker.X, enemyBase.X, attacker.VisualYOffset,
                    attacker.Definition.projectileSpeed, damage, 0f, -1, true));
            }
            else
            {
                ApplyHitToBase(enemyBase, damage);
            }
        }

        private void CollectNearestTargets(BattleUnitState attacker, List<BattleUnitState> output)
        {
            output.Clear();
            float range = attacker.Definition.attackRange;
            for (int i = 0; i < _units.Count; i++)
            {
                BattleUnitState c = _units[i];
                if (c.Side == attacker.Side || !c.IsAlive) continue;
                float signedDist = (c.X - attacker.X) * attacker.ForwardDirection;
                if (signedDist >= -0.35f && signedDist <= range)
                {
                    output.Add(c);
                }
            }

            output.Sort((a, b) =>
            {
                float da = Mathf.Abs(a.X - attacker.X);
                float db = Mathf.Abs(b.X - attacker.X);
                int cmp = da.CompareTo(db);
                return cmp != 0 ? cmp : a.UnitId.CompareTo(b.UnitId);
            });

            int max = attacker.Definition.maxTargets;
            if (output.Count > max)
            {
                output.RemoveRange(max, output.Count - max);
            }
        }

        private void TickProjectiles(float dt)
        {
            for (int i = _projectiles.Count - 1; i >= 0; i--)
            {
                if (i >= _projectiles.Count) continue;
                ProjectileState proj = _projectiles[i];
                if (!proj.Advance(dt)) continue;

                // Remove BEFORE resolving impact because a 500 HP base emergency purge may remove other projectiles from _projectiles
                _projectiles.RemoveAt(i);

                if (proj.TargetsBase)
                {
                    BaseTowerState enemyBase = proj.Side == FactionSide.Left ? RightBase : LeftBase;
                    ApplyHitToBase(enemyBase, proj.Damage);
                }
                else
                {
                    BattleUnitState victim = FindAliveUnitById(proj.TargetUnitId) ?? FindNearestEnemyNearX(proj.Side, proj.TargetX, ProjectileFallbackRadius);
                    if (victim != null)
                    {
                        ApplyHitToUnit(victim, proj.Damage, proj.Direction * proj.KnockbackForce);
                    }
                }

                if (IsEnded) return;
                if (i > _projectiles.Count) i = _projectiles.Count;
            }
        }

        private void ApplyHitToUnit(BattleUnitState victim, float damage, float signedKnockback)
        {
            if (!victim.IsAlive) return;
            DamageResult res = victim.ApplyDamage(damage);
            victim.ApplyKnockback(signedKnockback, _setup.laneLength);

            _bus.Publish(new UnitDamagedEvent(victim.UnitId, victim.Side, res.HpDamage + res.ShieldAbsorbed, res.ShieldAbsorbed, victim.X, victim.VisualYOffset));
            if (res.Killed)
            {
                _bus.Publish(new UnitDiedEvent(victim.UnitId, victim.Side));
            }
        }

        private void ApplyHitToBase(BaseTowerState enemyBase, float damage)
        {
            if (!enemyBase.IsAlive) return;
            float hpBefore = enemyBase.CurrentHp;
            DamageResult res = enemyBase.ApplyDamage(damage);
            bool triggeredPurge = enemyBase.TryConsumeEmergencyPurge(hpBefore);
            float effectiveDamage = Mathf.Max(0f, hpBefore - enemyBase.CurrentHp);

            _bus.Publish(new BaseDamagedEvent(enemyBase.Side, enemyBase.CurrentHp, enemyBase.MaxHp, effectiveDamage));

            if (triggeredPurge)
            {
                float maxRadius = _setup.laneLength + PurgeWaveMargin;
                ActivePurgeWave wave = new ActivePurgeWave
                {
                    DefendingSide = enemyBase.Side,
                    OriginX = enemyBase.X,
                    CurrentRadius = 0.35f,
                    Speed = PurgeWaveSpeed,
                    MaxRadius = maxRadius
                };
                SweepPurgeWave(wave);
                _purgeWaves.Add(wave);
                _bus.Publish(new BaseEmergencyPurgeEvent(enemyBase.Side, enemyBase.CurrentHp, enemyBase.X, PurgeWaveSpeed, maxRadius));
                return;
            }

            if (res.Killed)
            {
                IsEnded = true;
                Winner = enemyBase.Side == FactionSide.Left ? FactionSide.Right : FactionSide.Left;
                _bus.Publish(new MatchEndedEvent(Winner.Value));
            }
        }

        private void TickPurgeWaves(float dt)
        {
            for (int i = _purgeWaves.Count - 1; i >= 0; i--)
            {
                ActivePurgeWave wave = _purgeWaves[i];
                wave.CurrentRadius += wave.Speed * dt;
                SweepPurgeWave(wave);

                if (wave.CurrentRadius >= wave.MaxRadius)
                {
                    _purgeWaves.RemoveAt(i);
                }
                else
                {
                    _purgeWaves[i] = wave;
                }
            }
        }

        private void SweepPurgeWave(ActivePurgeWave wave)
        {
            for (int i = 0; i < _units.Count; i++)
            {
                BattleUnitState u = _units[i];
                if (!u.IsAlive || u.Side == wave.DefendingSide) continue;
                if (Mathf.Abs(u.X - wave.OriginX) > wave.CurrentRadius) continue;

                DamageResult killRes = u.ApplyDamage(u.CurrentHp + u.CurrentShield + 1f);
                _bus.Publish(new UnitDamagedEvent(u.UnitId, u.Side, killRes.HpDamage + killRes.ShieldAbsorbed, killRes.ShieldAbsorbed, u.X, u.VisualYOffset));
                _bus.Publish(new UnitDiedEvent(u.UnitId, u.Side));
            }

            for (int i = _projectiles.Count - 1; i >= 0; i--)
            {
                ProjectileState proj = _projectiles[i];
                if (proj.Side != wave.DefendingSide && Mathf.Abs(proj.X - wave.OriginX) <= wave.CurrentRadius)
                {
                    _projectiles.RemoveAt(i);
                }
            }
        }

        private BattleUnitState FindAliveUnitById(int id)
        {
            for (int i = 0; i < _units.Count; i++)
            {
                if (_units[i].UnitId == id && _units[i].IsAlive) return _units[i];
            }
            return null;
        }

        private BattleUnitState FindNearestEnemyNearX(FactionSide attackerSide, float x, float radius)
        {
            BattleUnitState best = null;
            float bestDist = radius;
            for (int i = 0; i < _units.Count; i++)
            {
                BattleUnitState u = _units[i];
                if (u.Side == attackerSide || !u.IsAlive) continue;
                float d = Mathf.Abs(u.X - x);
                if (d <= bestDist)
                {
                    bestDist = d;
                    best = u;
                }
            }
            return best;
        }

        private int CountAliveUnits(FactionSide side)
        {
            int count = 0;
            for (int i = 0; i < _units.Count; i++)
            {
                if (_units[i].Side == side && _units[i].IsAlive) count++;
            }
            return count;
        }

        private void CleanupExpiredDeadUnits()
        {
            for (int i = _units.Count - 1; i >= 0; i--)
            {
                if (!_units[i].IsAlive && _units[i].DeathElapsed >= DeadUnitCleanupDelay)
                {
                    _units.RemoveAt(i);
                }
            }
        }
    }
}
