using System;
using System.Collections.Generic;
using UnityEngine;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Battle
{
    public sealed partial class BattleSimulation : IDisposable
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
        private const float MeleeBackDetectMargin = 0.55f;
        private const float MeleeImpactBackGrace = 0.95f;
        private const float MeleeImpactReachGrace = 0.95f;
        private const float MeleeLockedTargetMaxGrace = 1.65f;
        private const float RangedImpactReachGrace = 1.25f;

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
        private double _battleSeconds;

        public IReadOnlyList<BattleUnitState> Units => _units;
        public IReadOnlyList<ProjectileState> Projectiles => _projectiles;
        public BaseTowerState LeftBase { get; }
        public BaseTowerState RightBase { get; }
        public FactionSkillController LeftSkill { get; }
        public FactionSkillController RightSkill { get; }
        public float LaneLength => _setup.laneLength;
        public bool SingleLine => _setup.episodeNumber == 2;
        public bool IsEnded { get; private set; }
        public FactionSide? Winner { get; private set; }
        public Func<UnitDefinitionSO, float?> CustomWindupResolver { get; set; }

        public BattleSimulation(MatchSetupSO setup, MatchEventBus bus, DeterministicRng rng)
        {
            _setup = setup;
            _bus = bus;
            _rng = rng;

            float coverage = setup.towerRangeOverride > 0 ? setup.towerRangeOverride : BaseTowerState.DefaultAttackRange;
            float power = setup.towerDamageOverride > 0 ? setup.towerDamageOverride : BaseTowerState.DefaultAttackDamage;
            LeftBase = new BaseTowerState(FactionSide.Left, 0f, setup.leftFaction.baseMaxHp, coverage, attackDamage: power);
            RightBase = new BaseTowerState(FactionSide.Right, setup.laneLength, setup.rightFaction.baseMaxHp, coverage, attackDamage: power);
            LeftSkill = new FactionSkillController(FactionSide.Left, setup.leftFaction.factionSkill, bus);
            RightSkill = new FactionSkillController(FactionSide.Right, setup.rightFaction.factionSkill, bus);

            IsTerraMatch = Fire(FactionSide.Left) != null || Fire(FactionSide.Right) != null ||
                Family(FactionSide.Left) != null || Family(FactionSide.Right) != null;
            LeftSkill.Requested += RequestTerraSkill;
            RightSkill.Requested += RequestTerraSkill;
            LeftSkill.DroneRequested += SummonDrone;
            RightSkill.DroneRequested += SummonDrone;
            _bus.Subscribe<SkillBallScoredEvent>(HandleSkillBallScored);
            _bus.Subscribe<UnitSpawnRequestedEvent>(HandleUnitSpawnRequested);
        }

        public void Dispose()
        {
            LeftSkill.Requested -= RequestTerraSkill;
            RightSkill.Requested -= RequestTerraSkill;
            LeftSkill.DroneRequested -= SummonDrone;
            RightSkill.DroneRequested -= SummonDrone;
            _bus.Unsubscribe<SkillBallScoredEvent>(HandleSkillBallScored);
            _bus.Unsubscribe<UnitSpawnRequestedEvent>(HandleUnitSpawnRequested);
        }

        public int BossLimit => _setup.secondBossUnlockAtSeconds <= 0f ? int.MaxValue :
            (_battleSeconds + .0001 >= _setup.secondBossUnlockAtSeconds ? 2 : 1);

        private bool HoldBossForTowerSweep(FactionSide side)
        {
            if (_setup.episodeNumber != 2 || _setup.secondBossUnlockAtSeconds <= 0f) return false;
            foreach (var wave in _purgeWaves)
                if (wave.DefendingSide != side) return true;
            return false;
        }

        public bool CanDeployBoss(FactionSide side)
        {
            if (IsEnded || HoldBossForTowerSweep(side)) return false;
            int free = BossLimit;
            if (free == int.MaxValue) return true;
            foreach (var unit in _units)
                if (unit.Side == side && unit.IsAlive && unit.Definition.archetype == UnitArchetype.Boss && --free == 0)
                    return false;
            // Physics, a filled reserve and the manual controls may all request a spawn in one tick.
            foreach (var pending in side == FactionSide.Left ? _leftSpawnQueue : _rightSpawnQueue)
                if (pending.Definition.archetype == UnitArchetype.Boss && --free == 0)
                    return false;
            return true;
        }

        public void EnqueueSpawn(FactionSide side, UnitDefinitionSO def, float? customWindupSeconds = null)
        {
            if (IsEnded || def == null) return;
            if (def.archetype == UnitArchetype.Boss && !CanDeployBoss(side)) return;
            PendingSpawn item = new PendingSpawn { Side = side, Definition = def, CustomWindupSeconds = customWindupSeconds };
            if (side == FactionSide.Left) _leftSpawnQueue.Enqueue(item);
            else _rightSpawnQueue.Enqueue(item);
        }

        public void Tick(float dt)
        {
            if (IsEnded || dt <= 0f) return;
            _battleSeconds += dt;

            LeftSkill.Tick(dt);
            RightSkill.Tick(dt);

            DrainSpawnQueue(FactionSide.Left, _leftSpawnQueue);
            DrainSpawnQueue(FactionSide.Right, _rightSpawnQueue);

            TickPurgeWaves(dt);
            if (IsTerraMatch) TickTerra(dt);
            if (IsEnded) return;
            TickAbilities(dt);

            for (int i = 0; i < _units.Count; i++)
            {
                BattleUnitState unit = _units[i];
                if (!unit.IsAlive)
                {
                    unit.AdvanceDeath(dt);
                    continue;
                }

                if (unit.IsDrone || unit.IsBlade || unit.IsEmber || unit.Sealed || !unit.CanFight || unit.Stun > 0f) continue;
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
            if (tower == null) return;
            bool canFire = tower.TickAttackReady(dt);
            bool canHeal = tower.TickHealReady(dt);
            if (!canFire && !canHeal) return;

            // 明日方舟 L-44 留声机标志性索敌：优先锁定射程内【最大生命值最高】的敌方单位
            BattleUnitState bestEnemy = null;
            float bestMaxHp = -1f;
            float bestDist = float.MaxValue;

            for (int i = 0; canFire && i < _units.Count; i++)
            {
                BattleUnitState u = _units[i];
                if (u.Side == tower.Side || !u.Targetable) continue;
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
            for (int i = 0; canHeal && i < _units.Count; i++)
            {
                BattleUnitState u = _units[i];
                if (u.Side != tower.Side || !u.CanFight || u.IsSummon || u.MaxHp <= 0f) continue;
                if (Mathf.Abs(u.X - tower.X) > tower.AttackRange) continue;
                float ratio = u.CurrentHp / u.MaxHp;
                if (ratio < lowestHpRatio)
                {
                    lowestHpRatio = ratio;
                    injuredAlly = u;
                }
            }

            if (bestEnemy == null && injuredAlly == null) return;

            bool healed = false;
            if (injuredAlly != null)
            {
                float gained = injuredAlly.ApplyHeal(tower.HealAmount);
                if (gained > 0f)
                {
                    tower.ResetHealCooldown();
                    healed = true;
                    _bus.Publish(new UnitHealedEvent(injuredAlly.UnitId, injuredAlly.Side, gained, injuredAlly.X, injuredAlly.VisualYOffset));
                }
            }

            float targetX = bestEnemy != null ? bestEnemy.X : (injuredAlly != null ? injuredAlly.X : tower.X);
            if (bestEnemy != null)
            {
                tower.ResetAttackCooldown();
                // 留声机防御塔保持直线精准锁敌（不走抛物线）
                _projectiles.Add(new ProjectileState(
                    _nextProjectileId++,
                    tower.Side,
                    tower.X,
                    bestEnemy.X,
                    2.15f,
                    bestEnemy.VisualYOffset + 0.85f,
                    tower.ProjectileSpeed,
                    tower.AttackDamage,
                    0f,
                    bestEnemy.UnitId,
                    false,
                    true,
                    true,
                    0f,
                    ProjectileVisualKind.ArtsOrb,
                    ProjectileState.DefaultSingleHitRadius,
                    0f));
            }

            _bus.Publish(new TowerAttackedEvent(tower.Side, tower.X, targetX, healed, bestEnemy != null));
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
            if (queue.Count == 0) return;
            int aliveCount = CountAliveUnits(side);
            int held = 0;
            while (queue.Count > held && aliveCount < _setup.maxUnitsPerSide)
            {
                PendingSpawn req = queue.Dequeue();
                // A paid order can predate the wave, e.g. at the unit cap. Pass
                // infantry through and visit each held order only once this tick.
                if (req.Definition.archetype == UnitArchetype.Boss && HoldBossForTowerSweep(side))
                {
                    queue.Enqueue(req);
                    held++;
                    continue;
                }
                float startX = side == FactionSide.Left ? 0.25f : (_setup.laneLength - 0.25f);
                float yOffset = _rng.NextFloat(-0.6f, 0.6f);
                if (SingleLine) yOffset = 0f; // Keep the existing spread RNG sequence for shots.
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
                    if (!TryStartAttack(unit))
                    {
                        float speed = unit.Enraged ? unit.Skull.rageMovement : unit.SecondForm ? unit.Knight.secondMoveSpeed / unit.Definition.moveSpeed : 1f;
                        unit.MoveForward(skill.MoveSpeedMultiplier * speed, dt, LaneLength);
                    }
                    break;

                case UnitActionPhase.Windup:
                    if (unit.AdvanceWindup(dt * unit.AnimationSpeed) && !ExecuteUnitAttack(unit, skill.AttackMultiplier))
                        unit.ResetToMoveAfterWhiff();
                    break;

                case UnitActionPhase.Cooldown:
                    if (unit.SecondStrike)
                    {
                        float elapsed = unit.PhaseTimer + dt * unit.AnimationSpeed;
                        if (unit.Mode == AttackMode.LeaderMelee)
                        {
                            if (elapsed >= 25f / 30f - .0001f) StrikeSpear(unit, true);
                        }
                        else if (elapsed >= .3f - .0001f) StrikeWolf(unit, true);
                        if (IsEnded) return;
                    }
                    if (unit.AdvanceCooldown(dt * unit.AnimationSpeed) && !TryStartAttack(unit))
                        unit.ResetToMoveAfterWhiff();
                    break;
            }
        }

        // Only absorb rounding error from subtracting two lane coordinates.
        // No reach extension for the unit that happened to start the animation.
        private static bool InMeleeReach(BattleUnitState attacker, float x, float reach)
        {
            const float epsilon = .00001f;
            float ahead = (x - attacker.X) * attacker.ForwardDirection;
            return ahead >= -epsilon && ahead <= reach + epsilon;
        }

        // Take a fresh snapshot per impact, before a death can create an ember or passengers.
        private void CollectMeleeSweep(BattleUnitState attacker, float reach, List<BattleUnitState> output)
        {
            output.Clear();
            foreach (var u in _units)
                if (u.Side != attacker.Side && u.Targetable && !u.IsInvincible && InMeleeReach(attacker, u.X, reach))
                    output.Add(u);
        }

        private static bool UsesProjectile(BattleUnitState unit, AttackMode mode) =>
            mode == AttackMode.Grenade || mode == AttackMode.BloodShot ||
            (mode != AttackMode.LeaderMelee && (unit.Ability == UnitAbility.Eblana ||
                unit.Definition.archetype == UnitArchetype.Ranged) && unit.Definition.projectileSpeed > 0f);

        private bool TryAcquireTargetForWindup(BattleUnitState attacker, out int targetUnitId, out bool targetIsBase)
        {
            targetUnitId = 0;
            targetIsBase = false;

            float range = attacker.Reach;
            bool forwardOnly = _setup.meleeHitsAllInReach && !attacker.SecondForm &&
                (attacker.Ability == UnitAbility.Eblana || !UsesProjectile(attacker, AttackMode.Normal));
            BattleUnitState bestUnit = null;
            float bestAbsDist = float.MaxValue;

            for (int i = 0; i < _units.Count; i++)
            {
                BattleUnitState candidate = _units[i];
                if (candidate.Side == attacker.Side || !candidate.Targetable) continue;
                float signedDist = (candidate.X - attacker.X) * attacker.ForwardDirection;
                if (forwardOnly ? !candidate.IsInvincible && InMeleeReach(attacker, candidate.X, range)
                    : signedDist >= -MeleeBackDetectMargin && signedDist <= range)
                {
                    float absDist = Mathf.Abs(candidate.X - attacker.X);
                    if (bestUnit != null && bestUnit.IsBlade && !candidate.IsBlade) continue;
                    if (bestUnit == null || (candidate.IsBlade && !bestUnit.IsBlade)
                        || absDist < bestAbsDist - 0.0001f
                        || (Mathf.Approximately(absDist, bestAbsDist) && candidate.UnitId < bestUnit.UnitId))
                    {
                        bestUnit = candidate;
                        bestAbsDist = absDist;
                    }
                }
            }

            if (bestUnit != null)
            {
                targetUnitId = bestUnit.UnitId;
                return true;
            }

            BaseTowerState enemyBase = attacker.Side == FactionSide.Left ? RightBase : LeftBase;
            float baseDist = (enemyBase.X - attacker.X) * attacker.ForwardDirection;
            if (enemyBase.IsAlive && (forwardOnly ? InMeleeReach(attacker, enemyBase.X, range)
                : baseDist >= -MeleeBackDetectMargin && baseDist <= range))
            {
                targetIsBase = true;
                return true;
            }

            return false;
        }

        private bool ExecuteUnitAttack(BattleUnitState attacker, float attackMultiplier)
        {
            if (attacker.Mode == AttackMode.Sponsor) return StrikeSponsor(attacker);
            if (attacker.Mode == AttackMode.BloodBind) return CastBloodBind(attacker);
            if (attacker.Mode == AttackMode.LeaderMelee) return StrikeSpear(attacker, false);
            if (attacker.Mode == AttackMode.Dominion || attacker.Mode == AttackMode.Sacrifice ||
                attacker.Mode == AttackMode.Terror || attacker.Mode == AttackMode.Kindle)
                return CastTerraSkill(attacker);
            if (attacker.Ability == UnitAbility.Zaaro) return StrikeWolf(attacker, false);
            bool grenade = attacker.Mode == AttackMode.Grenade;
            bool isRanged = UsesProjectile(attacker, attacker.Mode);
            float damage = (grenade ? attacker.Skull.grenadeDamage * (attacker.Enraged ? attacker.Skull.rageAttack : 1f) : attacker.Power) * attackMultiplier;
            CollectTargetsForImpact(attacker, isRanged, _targetScratch);
            BaseTowerState enemyBase = attacker.Side == FactionSide.Left ? RightBase : LeftBase;
            bool terraVolley = isRanged && (attacker.Ability == UnitAbility.Eblana ||
                attacker.Ability == UnitAbility.FamilyCaster || attacker.Ability == UnitAbility.Igniter || attacker.IsCleaner);
            // A unit spawned during the windup cannot steal a shot already aimed at the tower.
            bool lockedTower = terraVolley && attacker.LockedTargetIsBase &&
                Mathf.Abs(enemyBase.X - attacker.X) <= attacker.Reach + RangedImpactReachGrace;
            if (lockedTower && _targetScratch.Count > 0 && attacker.Definition.maxTargets == 1)
                _targetScratch.Clear();

            if (_targetScratch.Count > 0)
            {
                if (IsTerraMatch) damage *= FamilySupport(attacker);
                if (isRanged)
                {
                    int shots = attacker.Definition.maxTargets + (attacker.Kindled ? 1 : 0);
                    int targets = _targetScratch.Count;
                    float extra = attacker.Ability == UnitAbility.Eblana ? Fire(attacker.Side).secondaryDamage *
                        (attacker.Kindled ? attacker.EmpoweredAttack : 1f) : attacker.Power;
                    if (terraVolley && enemyBase.IsAlive &&
                        (lockedTower || targets < shots && Mathf.Abs(enemyBase.X - attacker.X) <= attacker.Reach))
                    {
                        // A tower uses one of the existing projectiles. Only unit hits can
                        // receive family bonuses or trigger the cleaner's execution damage.
                        targets = Mathf.Min(targets, shots - 1);
                        SpawnUnitProjectile(attacker, enemyBase.X, .35f,
                            lockedTower ? attacker.Power : extra, -1, true);
                    }
                    for (int i = 0; i < targets; i++)
                    {
                        BattleUnitState t = _targetScratch[i];
                        float jitter = attacker.IsCleaner && attacker.Executing ? 0 : _rng.NextFloat(-0.14f, 0.14f);
                        float aimX = Mathf.Clamp(t.X + jitter, 0f, _setup.laneLength);
                        float hit = attacker.IsCleaner && attacker.Executing ? Family(attacker.Side).executionDamage :
                            attacker.Ability == UnitAbility.Eblana && (i > 0 || lockedTower) ? extra : damage;
                        SpawnUnitProjectile(attacker, aimX, t.VisualYOffset, hit, t.UnitId, false);
                    }
                }
                else
                {
                    HitEffectKind meleeHitKind = (attacker.Definition.archetype == UnitArchetype.Boss || attacker.Definition.attackDamage >= 90f)
                        ? HitEffectKind.HeavySlam
                        : HitEffectKind.MeleeSlash;
                    for (int i = 0; i < _targetScratch.Count; i++)
                    {
                        float dealt = !_setup.meleeHitsAllInReach && attacker.Mode == AttackMode.Slam && i > 0
                            ? damage * attacker.Skull.secondaryDamageMultiplier : damage;
                        ApplyHitToUnit(_targetScratch[i], dealt, attacker.ForwardDirection * attacker.Definition.knockbackForce, MeleeEffect(attacker, meleeHitKind), attacker.ForwardDirection,
                            sourceDefinitionId: attacker.Definition.unitId);
                        if (attacker.NearFlame)
                        {
                            var field = Fire(attacker.Side);
                            AddBurn(_targetScratch[i], field, attacker.Ability == UnitAbility.FlameGuard ? field.guardBurn : field.soldierBurn);
                        }
                    }
                }
                attacker.ClearTargetLock();
                return true;
            }

            float baseDist = (enemyBase.X - attacker.X) * attacker.ForwardDirection;
            float baseReachGrace = isRanged
                ? RangedImpactReachGrace
                : (attacker.LockedTargetIsBase ? MeleeLockedTargetMaxGrace : MeleeImpactReachGrace);
            bool inBaseRange = !isRanged && _setup.meleeHitsAllInReach
                ? InMeleeReach(attacker, enemyBase.X, MeleeReach(attacker))
                : baseDist >= -MeleeImpactBackGrace && baseDist <= (attacker.Mode == AttackMode.Slam ? attacker.Skull.slamRadius : attacker.Reach + baseReachGrace);
            if (!enemyBase.IsAlive || !inBaseRange)
            {
                attacker.ClearTargetLock();
                return false;
            }

            if (isRanged)
            {
                SpawnUnitProjectile(attacker, enemyBase.X, 0.35f, damage, -1, true);
            }
            else
            {
                HitEffectKind meleeHitKind = (attacker.Definition.archetype == UnitArchetype.Boss || attacker.Definition.attackDamage >= 90f)
                    ? HitEffectKind.HeavySlam
                    : HitEffectKind.MeleeSlash;
                ApplyHitToBase(enemyBase, damage, MeleeEffect(attacker, meleeHitKind), attacker.Definition.unitId);
            }

            attacker.ClearTargetLock();
            return true;
        }

        private static HitEffectKind MeleeEffect(BattleUnitState attacker, HitEffectKind fallback)
        {
            if (attacker.Mode == AttackMode.Slam) return HitEffectKind.SkullSlam;
            return attacker.IsKnight ? HitEffectKind.BloodStrike : fallback;
        }

        private void SpawnUnitProjectile(
            BattleUnitState attacker,
            float aimX,
            float targetVisualYOffset,
            float damage,
            int targetUnitId,
            bool targetsBase)
        {
            ProjectileVisualKind kind = attacker.SecondForm ? ProjectileVisualKind.ArtsOrb : UnitDefinitionSO.ResolveProjectileKind(attacker.Definition);
            float dist = Mathf.Abs(aimX - attacker.X);
            float arcHeight = ResolveProjectileArcHeight(attacker.Definition, kind, dist);
            float splashRadius = attacker.Definition.projectileSplashRadius > 0f
                ? attacker.Definition.projectileSplashRadius
                : (kind == ProjectileVisualKind.ArtilleryShell ? ProjectileState.DefaultArtillerySplashRadius : 0f);

            float startY = attacker.VisualYOffset + 0.95f;
            float endY = targetsBase
                ? (kind == ProjectileVisualKind.ArtilleryShell ? 0.45f : 1.15f)
                : targetVisualYOffset + (arcHeight == 0f ? ProjectileState.DirectAimHeight :
                    kind == ProjectileVisualKind.ArtilleryShell ? 0.25f : 0.62f);

            _projectiles.Add(new ProjectileState(
                _nextProjectileId++,
                attacker.Side,
                attacker.X,
                aimX,
                startY,
                endY,
                attacker.Definition.projectileSpeed,
                damage,
                targetsBase ? 0f : attacker.Definition.knockbackForce,
                targetUnitId,
                targetsBase,
                false,
                false,
                arcHeight,
                kind,
                ProjectileState.DefaultSingleHitRadius,
                splashRadius)
            {
                Source = IsTerraMatch ? attacker : null,
                SourceUnitId = attacker.UnitId,
                SourceDefinitionId = attacker.Definition.unitId,
                Fracture = attacker.Mode == AttackMode.Grenade ? attacker.Skull : null,
                IsBloodShot = attacker.SecondForm,
                IsExecution = attacker.Executing && !targetsBase,
                IsSponsorShot = attacker.Mode == AttackMode.Sponsor
            });
            _bus.Publish(new CombatActionEvent(CombatAction.Launch, attacker));
        }

        private static float ResolveProjectileArcHeight(UnitDefinitionSO def, ProjectileVisualKind kind, float distance)
        {
            // These two casters use zero as a literal straight trajectory. Older units
            // keep their visual-kind fallback when the serialized height is zero.
            if (def != null && (def.projectileArcHeight > 0f ||
                def.ability == UnitAbility.Igniter || def.ability == UnitAbility.FamilyCaster))
            {
                return def.projectileArcHeight;
            }

            switch (kind)
            {
                case ProjectileVisualKind.ArtilleryShell:
                    return Mathf.Clamp(distance * 0.34f, 1.35f, 3.60f);
                case ProjectileVisualKind.Arrow:
                    return Mathf.Clamp(distance * 0.22f, 0.65f, 2.20f);
                case ProjectileVisualKind.ArtsOrb:
                    return Mathf.Clamp(distance * 0.18f, 0.55f, 1.80f);
                default:
                    return Mathf.Clamp(distance * 0.16f, 0.48f, 1.50f);
            }
        }

        private static HitEffectKind ResolveProjectileHitKind(ProjectileState proj)
        {
            if (proj.IsTowerArtsShot) return HitEffectKind.TowerArts;
            if (proj.IsExecution) return HitEffectKind.Execution;
            if (proj.IsBloodShot) return HitEffectKind.BloodShot;
            switch (proj.VisualKind)
            {
                case ProjectileVisualKind.ArtilleryShell:
                    return HitEffectKind.ArtilleryBlast;
                case ProjectileVisualKind.ArtsOrb:
                    return HitEffectKind.ArtsBurst;
                default:
                    return HitEffectKind.ArrowPierce;
            }
        }

        private static float MeleeReach(BattleUnitState attacker) =>
            attacker.Mode == AttackMode.Slam ? attacker.Skull.slamRadius : attacker.Reach;

        private void CollectTargetsForImpact(BattleUnitState attacker, bool isRanged, List<BattleUnitState> output)
        {
            if (!isRanged && _setup.meleeHitsAllInReach)
            {
                CollectMeleeSweep(attacker, MeleeReach(attacker), output);
                return;
            }
            output.Clear();
            float range = attacker.Reach;
            float backMargin = isRanged ? MeleeBackDetectMargin : MeleeImpactBackGrace;
            float reachGrace = isRanged ? RangedImpactReachGrace : MeleeImpactReachGrace;
            bool knightSweep = attacker.IsKnight && !isRanged;
            if (attacker.Executing && !attacker.LockedTargetIsBase)
            {
                var chosen = FindAliveUnitById(attacker.LockedTargetUnitId);
                if (chosen == null || !chosen.Targetable || chosen.IsInvincible || chosen.IsEmber ||
                    Mathf.Abs(chosen.X - attacker.X) > range + RangedImpactReachGrace)
                    chosen = ExecutionTarget(attacker);
                if (chosen != null)
                {
                    output.Add(chosen);
                    return;
                }
            }
            float impactRange = knightSweep ? range : attacker.Mode == AttackMode.Slam ? attacker.Skull.slamRadius : range + reachGrace;
            if (knightSweep) backMargin = 0f;

            for (int i = 0; i < _units.Count; i++)
            {
                BattleUnitState c = _units[i];
                if (c.Side == attacker.Side || !c.Targetable) continue;
                float signedDist = (c.X - attacker.X) * attacker.ForwardDirection;
                if (signedDist >= -backMargin && signedDist <= impactRange)
                {
                    output.Add(c);
                }
            }

            // Commit-to-strike guarantee: if the target that initiated this swing is still alive nearby
            // (e.g. pushed slightly beyond attackRange by knockback during Spine OnAttack windup), it still connects!
            if (attacker.LockedTargetUnitId > 0)
            {
                BattleUnitState locked = FindAliveUnitById(attacker.LockedTargetUnitId);
                if (locked != null && locked.Targetable && locked.Side != attacker.Side && !output.Contains(locked))
                {
                    float lockedGrace = isRanged ? RangedImpactReachGrace : MeleeLockedTargetMaxGrace;
                    if (Mathf.Abs(locked.X - attacker.X) <= (attacker.Mode == AttackMode.Slam ? attacker.Skull.slamRadius : range + lockedGrace))
                    {
                        output.Add(locked);
                    }
                }
            }

            // One full-strength sweep across the entire front rank. Ranged form still fires just one shot.
            if (knightSweep) return;
            output.Sort((a, b) =>
            {
                if (a.IsBlade != b.IsBlade) return a.IsBlade ? -1 : 1;
                float da = Mathf.Abs(a.X - attacker.X);
                float db = Mathf.Abs(b.X - attacker.X);
                int cmp = da.CompareTo(db);
                return cmp != 0 ? cmp : a.UnitId.CompareTo(b.UnitId);
            });

            int max = isRanged && (attacker.IsSkull || attacker.IsKnight) ? 1 : attacker.Definition.maxTargets;
            if (attacker.Kindled && isRanged) max++;
            if (output.Count > max)
            {
                output.RemoveRange(max, output.Count - max);
            }
        }

        private void ApplyProjectileHit(ProjectileState proj, BattleUnitState victim, HitEffectKind kind)
        {
            float damage = proj.Damage;
            if (proj.Source != null && (proj.Source.Ability == UnitAbility.Igniter || proj.Source.Ability == UnitAbility.Eblana))
                damage = ScorchAttackDamage(victim, damage);
            ApplyHitToUnit(victim, damage, proj.Direction * proj.KnockbackForce, kind,
                proj.Direction, proj.StartX, proj.SourceDefinitionId);
        }

        private void TickProjectiles(float dt)
        {
            for (int i = _projectiles.Count - 1; i >= 0; i--)
            {
                if (i >= _projectiles.Count) continue;
                ProjectileState proj = _projectiles[i];

                float? liveHomingX = null;
                if (proj.IsHoming && !proj.TargetsBase && proj.TargetUnitId > 0)
                {
                    BattleUnitState liveTarget = FindAliveUnitById(proj.TargetUnitId);
                    if (liveTarget != null && liveTarget.Targetable) liveHomingX = liveTarget.X;
                }

                if (!proj.Advance(dt, liveHomingX)) continue;

                // Remove BEFORE resolving impact because a 500 HP base emergency purge may remove other projectiles from _projectiles
                _projectiles.RemoveAt(i);

                HitEffectKind hitKind = ResolveProjectileHitKind(proj);
                BaseTowerState enemyBase = proj.Side == FactionSide.Left ? RightBase : LeftBase;
                bool hitAny = false;

                if (proj.IsSponsorShot)
                {
                    BattleUnitState drone = FindAliveUnitById(proj.TargetUnitId);
                    hitAny = drone != null && drone.IsDrone;
                    FinishSponsor(drone);
                }
                else if (proj.IsHoming)
                {
                    if (proj.TargetsBase)
                    {
                        if (enemyBase.IsAlive)
                        {
                            ApplyHitToBase(enemyBase, proj.Damage, hitKind, proj.SourceDefinitionId);
                            hitAny = true;
                        }
                    }
                    else
                    {
                        BattleUnitState victim = FindAliveUnitById(proj.TargetUnitId) ?? FindNearestEnemyNearX(proj.Side, proj.TargetX, proj.HitRadius);
                        if (victim != null && victim.Targetable)
                        {
                            ApplyProjectileHit(proj, victim, hitKind);
                            hitAny = true;
                        }
                    }
                }
                else if (proj.SplashRadius > 0f)
                {
                    // Parabolic artillery shell: non-homing area detonation around landing TargetX
                    _targetScratch.Clear();
                    for (int u = 0; u < _units.Count; u++)
                    {
                        BattleUnitState cand = _units[u];
                        if (cand.Side == proj.Side || !cand.CanFight || cand.IsDrone) continue;
                        if (proj.IsBloodShot && cand.Hidden) continue;
                        if (Mathf.Abs(cand.X - proj.TargetX) <= proj.SplashRadius)
                        {
                            _targetScratch.Add(cand);
                        }
                    }

                    if (proj.AppliesFracture && _targetScratch.Count > proj.Fracture.grenadeTargets)
                    {
                        _targetScratch.Sort((a, b) => Mathf.Abs(a.X - proj.TargetX).CompareTo(Mathf.Abs(b.X - proj.TargetX)));
                        _targetScratch.RemoveRange(proj.Fracture.grenadeTargets, _targetScratch.Count - proj.Fracture.grenadeTargets);
                    }
                    for (int u = 0; u < _targetScratch.Count; u++)
                    {
                        BattleUnitState victim = _targetScratch[u];
                        ApplyProjectileHit(proj, victim, hitKind);
                        if (proj.AppliesFracture && victim.CanFight && !victim.IsInvincible)
                        {
                            victim.Mark = proj.Fracture.fractureSeconds;
                            victim.MarkMultiplier = proj.Fracture.fractureMultiplier;
                        }
                        hitAny = true;
                        if (IsEnded) break;
                    }

                    if (!IsEnded && enemyBase.IsAlive && Mathf.Abs(enemyBase.X - proj.TargetX) <= proj.SplashRadius)
                    {
                        ApplyHitToBase(enemyBase, proj.Damage, hitKind, proj.SourceDefinitionId);
                        hitAny = true;
                    }
                }
                else
                {
                    // Non-homing arrow / bolt / arts orb:
                    // Shots aimed at the tall stationary base tower hit the tower; unit-aimed shots use pure spatial check so moving enemies can dodge!
                    if (proj.TargetsBase)
                    {
                        if (enemyBase.IsAlive)
                        {
                            ApplyHitToBase(enemyBase, proj.Damage, hitKind, proj.SourceDefinitionId);
                            hitAny = true;
                        }
                    }
                    else
                    {
                        // Two independent shots must not both hit the same stacked target.
                        BattleUnitState victim;
                        if (proj.Source != null && (proj.Source.Ability == UnitAbility.Eblana ||
                            proj.Source.Ability == UnitAbility.FamilyCaster || proj.Source.IsCleaner))
                        {
                            victim = FindAliveUnitById(proj.TargetUnitId);
                            if (victim != null && Mathf.Abs(victim.X - proj.TargetX) > proj.HitRadius) victim = null;
                        }
                        else victim = FindNearestEnemyNearX(proj.Side, proj.TargetX, proj.HitRadius);
                        if (victim != null && victim.Targetable)
                        {
                            ApplyProjectileHit(proj, victim, hitKind);
                            if (proj.Source != null && proj.Source.Ability == UnitAbility.Igniter)
                                IgniteImpact(proj.Source, victim, proj.TargetX);
                            hitAny = true;
                        }
                        else if (!proj.IsExecution && enemyBase.IsAlive && Mathf.Abs(enemyBase.X - proj.TargetX) <= 0.45f)
                        {
                            ApplyHitToBase(enemyBase, proj.Damage, hitKind, proj.SourceDefinitionId);
                            hitAny = true;
                        }
                    }
                }

                _bus.Publish(new ProjectileDetonatedEvent(
                    proj.Side,
                    proj.VisualKind,
                    proj.IsTowerArtsShot,
                    proj.X,
                    proj.VisualYOffset,
                    proj.FlightAngleDeg,
                    proj.SplashRadius,
                    hitAny,
                    proj.AppliesFracture));

                if (IsEnded) return;
                if (i > _projectiles.Count) i = _projectiles.Count;
            }
        }

        private void ApplyHitToUnit(
            BattleUnitState victim,
            float damage,
            float signedKnockback,
            HitEffectKind hitKind = HitEffectKind.MeleeSlash,
            int hitDirection = 1,
            float? shotOrigin = null,
            string sourceDefinitionId = null)
        {
            if (!victim.CanFight || victim.IsInvincible) return;
            bool fixedDamage = hitKind == HitEffectKind.Scorch || hitKind == HitEffectKind.ScorchTick || hitKind == HitEffectKind.Terror;
            if (victim.IsEmber)
            {
                if (fixedDamage || hitKind == HitEffectKind.BloodBind || damage <= 0) return;
                damage = 1f;
            }
            bool guard = !fixedDamage && hitKind != HitEffectKind.TowerArts && victim.IsKnight &&
                         shotOrigin.HasValue && Mathf.Abs(victim.X - shotOrigin.Value) > victim.Knight.guardDistance;
            if (!fixedDamage && !victim.IsEmber && hitKind != HitEffectKind.TowerArts)
            {
                if (victim.NearFlame && victim.Ability == UnitAbility.FlameGuard)
                    damage *= 1f - Fire(victim.Side).guardReduction;
                if (victim.IsCleaner && victim.Executing)
                    damage *= 1f - Family(victim.Side).executionReduction;
                if (victim.Mark > 0f) damage *= victim.MarkMultiplier;
                if (guard)
                    damage *= victim.SecondForm ? victim.Knight.secondGuardMultiplier : victim.Knight.firstGuardMultiplier;
            }
            DamageResult res = victim.ResolveDamage(damage, hitKind == HitEffectKind.Terror);
            if (victim.Ability == UnitAbility.Zaaro)
                foreach (var affected in _units)
                    if (affected.FearCaster == victim && (res.Killed || victim.LostLife - affected.FearStart >= Family(victim.Side).breakDamage))
                        affected.FearCaster = null;

            _bus.Publish(new UnitDamagedEvent(
                victim.UnitId,
                victim.Side,
                hitKind == HitEffectKind.Scorch ? damage : res.HpDamage + res.ShieldAbsorbed,
                res.ShieldAbsorbed,
                victim.X,
                victim.VisualYOffset,
                hitKind,
                hitDirection, guard, sourceDefinitionId));
            if (res.Killed)
            {
                if (IsTerraMatch && HandleTerraDeath(victim)) return;
                _bus.Publish(new UnitDiedEvent(victim.UnitId, victim.Side, victim.Definition));
            }
        }

        private void ApplyHitToBase(BaseTowerState enemyBase, float damage, HitEffectKind hitKind = HitEffectKind.MeleeSlash,
            string sourceDefinitionId = null)
        {
            if (!enemyBase.IsAlive) return;
            float hpBefore = enemyBase.CurrentHp;
            DamageResult res = enemyBase.ApplyDamage(damage);
            bool triggeredPurge = enemyBase.TryConsumeEmergencyPurge(hpBefore);
            float effectiveDamage = Mathf.Max(0f, hpBefore - enemyBase.CurrentHp);

            _bus.Publish(new BaseDamagedEvent(enemyBase.Side, enemyBase.CurrentHp, enemyBase.MaxHp, effectiveDamage, hitKind, sourceDefinitionId));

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
                // Final defeat bypasses damage, shields and rebirth. No extra damage popups.
                _projectiles.Clear();
                if (IsTerraMatch) ClearTerra();
                foreach (BattleUnitState unit in _units)
                {
                    if (!unit.IsAlive || unit.Side != enemyBase.Side) continue;
                    unit.RemoveImmediately();
                    _bus.Publish(new UnitDiedEvent(unit.UnitId, unit.Side, unit.Definition));
                }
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

                // Emergency purge bypasses shields, revival and temporary invincibility.
                DamageResult killRes = u.RemoveImmediately();
                _bus.Publish(new UnitDamagedEvent(u.UnitId, u.Side, killRes.HpDamage + killRes.ShieldAbsorbed,
                    killRes.ShieldAbsorbed, u.X, u.VisualYOffset,
                    _setup.episodeNumber == 2 ? HitEffectKind.TowerPurge : HitEffectKind.MeleeSlash));
                _bus.Publish(new UnitDiedEvent(u.UnitId, u.Side, u.Definition));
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
                if (u.Side == attackerSide || !u.Targetable) continue;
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
                if (_units[i].Side == side && _units[i].IsAlive && !_units[i].IsSummon) count++;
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
