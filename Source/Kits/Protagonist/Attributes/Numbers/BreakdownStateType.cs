namespace Straylight.Kits.Attributes.Numbers;

/// <summary>Whether a line of a breakdown counts in the number, and why not.</summary>
public enum BreakdownStateType : byte
{
    Counted,

    /// <summary>Its conditions, or its modifier's, fail now.</summary>
    Asleep,

    /// <summary>Another of its group does more.</summary>
    Outdone,

    /// <summary>A later line set the number outright.</summary>
    Overridden,
}
