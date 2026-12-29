using ArknightsPlinko.Data;

namespace ArknightsPlinko.Core
{
    public readonly struct SkillBallScoredEvent
    {
        public readonly FactionSide Side;
        public SkillBallScoredEvent(FactionSide side) { Side = side; }
    }

    public readonly struct UnitChargeChangedEvent
    {
        public readonly FactionSide Side;
        public readonly int SlotIndex;
        public readonly int CurrentBalls;
        public readonly int CostBalls;
        public readonly bool IsLocked;
        public readonly float UnlockProgress;

        public UnitChargeChangedEvent(FactionSide side, int slotIndex, int currentBalls, int costBalls, bool isLocked, float unlockProgress)
        {
            Side = side;
            SlotIndex = slotIndex;
            CurrentBalls = currentBalls;
            CostBalls = costBalls;
            IsLocked = isLocked;
            UnlockProgress = unlockProgress;
        }
    }

    public readonly struct ReinforcementChargeChangedEvent
    {
        public readonly FactionSide Side;
        public readonly int CurrentBalls;
        public readonly int RequiredBalls;

        public ReinforcementChargeChangedEvent(FactionSide side, int currentBalls, int requiredBalls)
        {
            Side = side;
            CurrentBalls = currentBalls;
            RequiredBalls = requiredBalls;
        }
    }

    public readonly struct UnitSpawnRequestedEvent
    {
        public readonly FactionSide Side;
        public readonly UnitDefinitionSO Definition;

        public UnitSpawnRequestedEvent(FactionSide side, UnitDefinitionSO definition)
        {
            Side = side;
            Definition = definition;
        }
    }

    public readonly struct UnitSpawnedEvent
    {
        public readonly int UnitId;
        public readonly FactionSide Side;
        public readonly UnitDefinitionSO Definition;
        public readonly float X;
        public readonly float VisualYOffset;

        public UnitSpawnedEvent(int unitId, FactionSide side, UnitDefinitionSO definition, float x, float visualYOffset)
        {
            UnitId = unitId;
            Side = side;
            Definition = definition;
            X = x;
            VisualYOffset = visualYOffset;
        }
    }

    public readonly struct UnitDamagedEvent
    {
        public readonly int UnitId;
        public readonly FactionSide VictimSide;
        public readonly float DamageDealt;
        public readonly float ShieldAbsorbed;
        public readonly float X;
        public readonly float VisualYOffset;
        public readonly HitEffectKind HitKind;
        public readonly string SourceDefinitionId;
        public readonly int HitDirection;

        // Friendly drone strikes and the cost of a broken link use the owner's colour.
        public FactionSide SourceSide => HitKind == HitEffectKind.SponsorDrone || HitKind == HitEffectKind.LinkLoss ? VictimSide :
            (VictimSide == FactionSide.Left ? FactionSide.Right : FactionSide.Left);

        public readonly bool KnightGuard;

        public UnitDamagedEvent(
            int unitId,
            FactionSide victimSide,
            float damageDealt,
            float shieldAbsorbed,
            float x,
            float visualYOffset,
            HitEffectKind hitKind = HitEffectKind.MeleeSlash,
            int hitDirection = 1,
            bool knightGuard = false,
            string sourceDefinitionId = null)
        {
            KnightGuard = knightGuard;
            UnitId = unitId;
            VictimSide = victimSide;
            DamageDealt = damageDealt;
            ShieldAbsorbed = shieldAbsorbed;
            X = x;
            VisualYOffset = visualYOffset;
            HitKind = hitKind;
            SourceDefinitionId = sourceDefinitionId;
            HitDirection = hitDirection >= 0 ? 1 : -1;
        }
    }

    public readonly struct UnitDiedEvent
    {
        public readonly int UnitId;
        public readonly FactionSide Side;

        public readonly UnitDefinitionSO Definition;

        public UnitDiedEvent(int unitId, FactionSide side, UnitDefinitionSO definition = null)
        {
            UnitId = unitId;
            Side = side;
            Definition = definition;
        }
    }

    public readonly struct BaseDamagedEvent
    {
        public readonly FactionSide Side;
        public readonly float CurrentHp;
        public readonly float MaxHp;
        public readonly float DamageDealt;
        public readonly HitEffectKind HitKind;
        public readonly string SourceDefinitionId;

        public BaseDamagedEvent(
            FactionSide side,
            float currentHp,
            float maxHp,
            float damageDealt,
            HitEffectKind hitKind = HitEffectKind.MeleeSlash,
            string sourceDefinitionId = null)
        {
            Side = side;
            CurrentHp = currentHp;
            MaxHp = maxHp;
            DamageDealt = damageDealt;
            HitKind = hitKind;
            SourceDefinitionId = sourceDefinitionId;
        }
    }

    public readonly struct ProjectileDetonatedEvent
    {
        public readonly FactionSide Side;
        public readonly ProjectileVisualKind VisualKind;
        public readonly bool IsTowerArtsShot;
        public readonly float X;
        public readonly float VisualYOffset;
        public readonly float ImpactAngleDeg;
        public readonly float SplashRadius;
        public readonly bool HitTarget;
        public readonly bool IsSkullGrenade;
        public readonly string SourceDefinitionId;

        public ProjectileDetonatedEvent(
            FactionSide side,
            ProjectileVisualKind visualKind,
            bool isTowerArtsShot,
            float x,
            float visualYOffset,
            float impactAngleDeg,
            float splashRadius,
            bool hitTarget,
            bool isSkullGrenade = false,
            string sourceDefinitionId = null)
        {
            Side = side;
            VisualKind = visualKind;
            IsTowerArtsShot = isTowerArtsShot;
            X = x;
            VisualYOffset = visualYOffset;
            ImpactAngleDeg = impactAngleDeg;
            SplashRadius = splashRadius;
            HitTarget = hitTarget;
            IsSkullGrenade = isSkullGrenade;
            SourceDefinitionId = sourceDefinitionId;
        }
    }

    public readonly struct FactionSkillStateChangedEvent
    {
        public readonly FactionSide Side;
        public readonly int CurrentCharge;
        public readonly int RequiredCharge;
        public readonly float StackPercent;
        public readonly bool IsActive;
        public readonly float RemainingSeconds;

        public FactionSkillStateChangedEvent(FactionSide side, int currentCharge, int requiredCharge, float stackPercent, bool isActive, float remainingSeconds)
        {
            Side = side;
            CurrentCharge = currentCharge;
            RequiredCharge = requiredCharge;
            StackPercent = stackPercent;
            IsActive = isActive;
            RemainingSeconds = remainingSeconds;
        }
    }

    public readonly struct MatchEndedEvent
    {
        public readonly FactionSide Winner;
        public MatchEndedEvent(FactionSide winner) { Winner = winner; }
    }

    public readonly struct PlinkoSupplyChangedEvent
    {
        public readonly FactionSide Side;
        public readonly int UpperQueued;
        public readonly int LowerQueued;
        public readonly int ActiveBalls;
        public readonly int TotalOwnedBalls;
        public readonly int MaxTotalBalls;
        public readonly float UpperFireIntervalSeconds;

        public PlinkoSupplyChangedEvent(
            FactionSide side,
            int upperQueued,
            int lowerQueued,
            int activeBalls,
            int totalOwnedBalls,
            int maxTotalBalls,
            float upperFireIntervalSeconds = 5f)
        {
            Side = side;
            UpperQueued = upperQueued;
            LowerQueued = lowerQueued;
            ActiveBalls = activeBalls;
            TotalOwnedBalls = totalOwnedBalls;
            MaxTotalBalls = maxTotalBalls;
            UpperFireIntervalSeconds = upperFireIntervalSeconds;
        }
    }

    public readonly struct TowerAttackedEvent
    {
        public readonly FactionSide Side;
        public readonly float TowerX;
        public readonly float TargetX;
        public readonly bool HealedAlly;
        public readonly bool Fired;

        public TowerAttackedEvent(FactionSide side, float towerX, float targetX, bool healedAlly, bool fired = true)
        {
            Side = side;
            TowerX = towerX;
            TargetX = targetX;
            HealedAlly = healedAlly;
            Fired = fired;
        }
    }

    public readonly struct UnitHealedEvent
    {
        public readonly int UnitId;
        public readonly FactionSide Side;
        public readonly float HealAmount;
        public readonly float X;
        public readonly float VisualYOffset;

        public UnitHealedEvent(int unitId, FactionSide side, float healAmount, float x, float visualYOffset)
        {
            UnitId = unitId;
            Side = side;
            HealAmount = healAmount;
            X = x;
            VisualYOffset = visualYOffset;
        }
    }

    public readonly struct BaseEmergencyPurgeEvent
    {
        public readonly FactionSide DefendingSide;
        public readonly float RemainingHp;
        public readonly float OriginX;
        public readonly float WaveSpeed;
        public readonly float MaxRadius;

        public BaseEmergencyPurgeEvent(
            FactionSide defendingSide,
            float remainingHp,
            float originX,
            float waveSpeed,
            float maxRadius)
        {
            DefendingSide = defendingSide;
            RemainingHp = remainingHp;
            OriginX = originX;
            WaveSpeed = waveSpeed;
            MaxRadius = maxRadius;
        }
    }
}
