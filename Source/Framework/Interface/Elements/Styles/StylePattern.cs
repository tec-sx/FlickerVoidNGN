using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Elements.Styles;

/// <summary>A pattern that fills a box from its top left: what it repeats, how far apart and how wide, and its two colours.</summary>
public sealed class StylePattern
{
    public PaintPatternType Type;
    public float Turn;
    public float Cell;
    public float Width;
    public uint Color;
    public uint Behind;
}
