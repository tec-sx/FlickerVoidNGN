namespace Straylight.Kits.Attributes.Rolls;

/// <summary>How a check went for a person at a thing the last time it was rolled.</summary>
public enum CheckStateType : byte
{
    Untried,
    Failed,
    Passed,
}
