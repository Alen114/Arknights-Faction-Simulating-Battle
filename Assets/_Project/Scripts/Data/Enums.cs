namespace ArknightsPlinko.Data
{
    public enum FactionSkillKind { StatBuff, Stealth, Sponsorship, BurningReeds, BloodDebt, RelicAmplification, Division }
    public enum UnitAbility
    {
        None, Skullshatterer, BloodKnight, SponsorDrone, BloodBlade, FlameSoldier, Igniter, FlameGuard, Eblana,
        FamilySoldier, FamilyCaster, FamilyCar, Cleaner, Zaaro,
        Mingjian, Xintao, Tanghuang, Xinxing, Relic, Predator, Gatherer, Breeder, Maritus
    }

    public enum FactionSide
    {
        Left = 0,
        Right = 1
    }

    public enum UnitArchetype
    {
        Melee = 0,
        Ranged = 1,
        ShieldTank = 2,
        Boss = 3
    }

    public enum MatchPhase
    {
        Setup = 0,
        Running = 1,
        Ended = 2
    }

    public enum PlinkoSlotType
    {
        Skill = 0,
        Split = 1,
        Unit = 2
    }

    public enum ProjectileVisualKind
    {
        Auto = 0,
        CrossbowBolt = 1,
        Arrow = 2,
        ArtilleryShell = 3,
        ArtsOrb = 4
    }

    public enum HitEffectKind
    {
        MeleeSlash = 0,
        HeavySlam = 1,
        ArrowPierce = 2,
        ArtilleryBlast = 3,
        ArtsBurst = 4,
        TowerArts = 5,
        BloodStrike,
        BloodShot,
        BloodBind,
        SkullSlam,
        SponsorDrone, Scorch, Dominion, Terror, Ignition, WolfSecond,
        LeaderSpear, LeaderSweep, LeaderThrust, Execution, TowerPurge, ScorchTick,
        NeuralBurst, RelicImpact, LinkLoss, BladeStrike
    }
}
