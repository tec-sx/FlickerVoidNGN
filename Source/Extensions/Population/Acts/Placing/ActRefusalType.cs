namespace Straylight.Extensions.Acts.Placing;

/// <summary>Why an act, or a version of it, does not start.</summary>
public enum ActRefusalType
{
    None,

    /// <summary>There is no such act.</summary>
    Unknown,

    /// <summary>As many acts play as can.</summary>
    TooMany,

    /// <summary>Nobody is there for a role.</summary>
    Missing,

    /// <summary>Somebody is in an act already.</summary>
    Engaged,

    /// <summary>Somebody is not what the role takes.</summary>
    NotAccepted,

    /// <summary>A thing to lift is in somebody's hands, broken or sat on.</summary>
    InUse,

    /// <summary>A thing is heavier than those who are there can lift.</summary>
    TooHeavy,

    /// <summary>What the version asks of somebody does not hold.</summary>
    Condition,

    TooFar,

    WrongSide,

    WrongHeight,

    NothingBehind,

    NothingBeside,

    /// <summary>Nobody can walk to the mark.</summary>
    NoGround,

    /// <summary>The ground is too much higher or lower.</summary>
    Uneven,

    /// <summary>Something stands on the mark.</summary>
    NoRoom,

    /// <summary>Something stands between the mark and the spot.</summary>
    InTheWay,

    /// <summary>Another act takes place there.</summary>
    Taken,

    /// <summary>Somebody could not get to their mark.</summary>
    NoWay,

    /// <summary>Somebody walked away before it began, or it was called off.</summary>
    Withdrawn,
}
