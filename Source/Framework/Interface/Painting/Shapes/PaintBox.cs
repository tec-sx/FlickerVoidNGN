using System.Numerics;

namespace Straylight.Framework.Painting.Shapes;

/// <summary>A box to paint: where it lies, what fills it, and the line inside its edge, laid over the fill.</summary>
public struct PaintBox
{
    public Vector2 Position;
    public Vector2 Size;
    public PaintColor Fill;

    /// <summary>A gradient or picture of the list to fill it with instead of the colour; -1 for none.</summary>
    public int FillEntry;

    public PaintColor Line;
    public PaintSides LineWidths;
    public PaintCorners Corners;

    public PaintBox(Vector2 position, Vector2 size, PaintColor fill)
    {
        Position = position;
        Size = size;
        Fill = fill;
        FillEntry = PaintList.None;
        Line = PaintColor.Clear;
        LineWidths = default;
        Corners = default;
    }
}
