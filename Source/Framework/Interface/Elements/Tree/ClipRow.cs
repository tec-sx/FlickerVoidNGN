using System.Numerics;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Elements.Tree;

/// <summary>A box things are cut off at, or one that things are cut out of, as it was painted, to be put elsewhere as its group moves.</summary>
internal struct ClipRow
{
    public int Group;
    public Vector2 Position;
    public Vector2 Size;
    public PaintCorners Corners;

    /// <summary>What is left of the box, where it is no box to cut off at.</summary>
    public PaintCut Cut;
    public bool IsCut;

    /// <summary>The clip around it.</summary>
    public int Inside;
}
