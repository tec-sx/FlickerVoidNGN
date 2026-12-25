namespace Straylight.Extensions.Acts.Files;

/// <summary>What becomes of an act when somebody leaves it.</summary>
public enum ActLeaveType
{
    /// <summary>It ends for everybody.</summary>
    Stop,

    /// <summary>The others go on where they stand.</summary>
    CarryOn,

    /// <summary>The others go on, and those in a ring close the gap.</summary>
    Close,
}
