using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Runtime.Entities;

/// <summary>
/// Marks an entity the fixed steps move, such as a character or a body, to be drawn between where its last two steps left it, so it
/// moves smoothly at any frame rate; <see cref="MotionSmoothing"/> keeps the rest.
/// </summary>
public struct SmoothedMotion
{
    public SmoothedMotion()
    {
    }

    /// <summary>Where the step before the last left it.</summary>
    public Transform Previous { get; set; } = new();

    /// <summary>Where the last step left it.</summary>
    public Transform Current { get; set; } = new();

    /// <summary>Where it was last drawn.</summary>
    public Transform Shown { get; set; } = new();

    /// <summary>The step that last saw it; 0 before any.</summary>
    public long Step { get; set; }
}
