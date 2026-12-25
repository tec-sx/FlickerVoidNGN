namespace Straylight.Editor.Core.Landscape;

/// <summary>What of a shape a press takes hold of.</summary>
public enum LandscapeHandleType
{
    None,
    Point,

    /// <summary>An end of the bar across the hot point.</summary>
    Width,

    /// <summary>The mark under the hot point, and the tip of the arrow down its river.</summary>
    Depth,
    Speed,

    /// <summary>The arrow in the middle of a lake or the sea.</summary>
    Level,
}
