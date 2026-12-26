namespace Straylight.Framework.Painting.Shapes;

/// <summary>Which way the segments of a box follow each other.</summary>
public enum PaintSegmentType : byte
{
    Across,
    Down,

    /// <summary>Round its middle, over its sweep.</summary>
    Around,
}
