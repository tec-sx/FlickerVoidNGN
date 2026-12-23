namespace Straylight.Extensions.Acts;

/// <summary>What happened to an act.</summary>
public enum ActEventType
{
    /// <summary>It was asked for and does not start; the event's refusal says why.</summary>
    Refused,

    /// <summary>It was called off before it began: somebody walked away, or could not get there.</summary>
    Withdrawn,

    /// <summary>Everybody was on their mark and it began.</summary>
    Started,

    /// <summary>What it is for was done, as something changed hands.</summary>
    Used,

    /// <summary>It lasts from now on.</summary>
    Held,

    /// <summary>Somebody came to it while it lasted.</summary>
    Joined,

    /// <summary>Somebody left it and the others go on.</summary>
    Left,

    Ended,

    Cut,
}
