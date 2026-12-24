using System.Numerics;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Elements.Tree;

/// <summary>A box things are cut off at, as it was painted, to be put elsewhere as its group moves.</summary>
internal struct ClipRow
{
    public int Group;
    public Vector2 Position;
    public Vector2 Size;
    public PaintCorners Corners;

    /// <summary>The clip around it.</summary>
    public int Inside;
}
