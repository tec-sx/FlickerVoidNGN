using System.Numerics;

namespace Straylight.Framework.Painting.Shapes;

/// <summary>
/// Colours that run into each other over a box, up to four of them. Places are parts of the box, 0 at its left and top, 1 at its right
/// and bottom. A line runs from its start to its end; a circle grows from its start, the end being its reach across and down.
/// </summary>
public struct PaintGradient
{
    public bool IsRound;
    public Vector2 Start;
    public Vector2 End;
    public PaintColor Color0;
    public PaintColor Color1;
    public PaintColor Color2;
    public PaintColor Color3;

    /// <summary>Where along the way each colour lies, from 0 to 1, rising.</summary>
    public Vector4 Stops;
}
