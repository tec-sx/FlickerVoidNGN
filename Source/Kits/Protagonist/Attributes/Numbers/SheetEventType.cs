namespace Straylight.Kits.Attributes.Numbers;

/// <summary>What happened to a sheet.</summary>
public enum SheetEventType : byte
{
    /// <summary>An attribute's value moved, from <c>Old</c> to <c>New</c>.</summary>
    NumberChanged,

    /// <summary>A modifier came on, at level <c>New</c>.</summary>
    Applied,

    /// <summary>A modifier went, taken away or at its end.</summary>
    Removed,

    /// <summary>A modifier's level moved, from <c>Old</c> to <c>New</c>.</summary>
    LevelChanged,
    Woke,
    Slept,

    /// <summary>A person event was told, such as a rest.</summary>
    Told,
}
