namespace Straylight.Kits.Interaction;

/// <summary>How an interaction ended.</summary>
public enum InteractionEndType : byte
{
    None,
    Succeeded,
    Cancelled,
    Released,
    TimedOut,
    FocusLost,
    OutOfReach,
    RequirementFailed,
    Removed,
}
