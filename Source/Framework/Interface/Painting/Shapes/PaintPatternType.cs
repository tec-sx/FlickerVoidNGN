namespace Straylight.Framework.Painting.Shapes;

/// <summary>What a pattern repeats.</summary>
public enum PaintPatternType : byte
{
    Stripes,

    /// <summary>Lines across and down.</summary>
    Grid,

    Dots,

    /// <summary>The edges of a honeycomb.</summary>
    Hexagons,

    /// <summary>Dots that grow over the box from nothing until they fill it.</summary>
    Halftone,
}
