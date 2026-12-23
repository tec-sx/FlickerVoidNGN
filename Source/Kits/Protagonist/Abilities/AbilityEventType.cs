namespace Straylight.Kits.Abilities;

/// <summary>What happened to an ability.</summary>
public enum AbilityEventType : byte
{
    /// <summary>It was asked for by the player or a rule and can't be used; the event says why.</summary>
    Refused,

    /// <summary>It was paid for and its check failed.</summary>
    Failed,

    Started,
    Ended,
    Cancelled,
}
