namespace ArknightsPlinko.Data
{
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
}
