using System;

namespace ArcaneTowers
{
    public enum Team
    {
        Player = 0,
        Enemy = 1
    }

    public enum Lane
    {
        Left = 0,
        Right = 1
    }

    public enum EntityDomain
    {
        GroundUnit = 0,
        AirUnit = 1,
        Building = 2
    }

    [Flags]
    public enum TargetMask
    {
        None = 0,
        GroundUnits = 1 << 0,
        AirUnits = 1 << 1,
        Buildings = 1 << 2,
        AllGround = GroundUnits | Buildings,
        AllUnits = GroundUnits | AirUnits,
        All = GroundUnits | AirUnits | Buildings
    }

    public enum CardKind
    {
        Unit = 0,
        Fireball = 1,
        Heal = 2,
        Arrows = 3
    }

    public enum MatchResult
    {
        None = 0,
        Victory = 1,
        Defeat = 2,
        Draw = 3
    }
}
