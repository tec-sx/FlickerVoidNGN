using System.Numerics;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Elements.Tree;

/// <summary>A glitch or a ripple over an element as it was painted, to be put elsewhere as its group moves.</summary>
internal struct WarpRow
{
    /// <summary>The group its place is in, and that place.</summary>
    public int Group;
    public Vector2 Position;
    public PaintGlitch Glitch;
    public PaintRipple Ripple;
    public bool IsRipple;

    /// <summary>The seconds from one burst of the glitch to the next, 0 for one that never stops, and whether it moves anything now.</summary>
    public float Every;
    public bool IsOn;

    /// <summary>The box round all that was painted in it, in its group.</summary>
    public Vector2 Least;
    public Vector2 Most;

    /// <summary>The warp around it.</summary>
    public int Around;
}
