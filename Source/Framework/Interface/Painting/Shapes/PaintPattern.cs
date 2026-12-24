namespace Straylight.Framework.Painting.Shapes;

/// <summary>A pattern to fill a box with, worked out for each pixel and so sharp at any size; it starts at the box's top left.</summary>
public struct PaintPattern
{
    public PaintPatternType Type;

    /// <summary>The way stripes run and a halftone grows, in degrees: 0 to the right, 90 down.</summary>
    public float Turn;

    /// <summary>How far from one to the next.</summary>
    public float Cell;

    /// <summary>How wide a stripe or a line is, or how far a dot reaches from its middle.</summary>
    public float Width;

    public PaintColor Color;

    /// <summary>The colour between.</summary>
    public PaintColor Behind;
}
