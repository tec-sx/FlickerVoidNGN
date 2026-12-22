using System.Numerics;

namespace Straylight.Framework.Gameplay.Navigation.Ground;

/// <summary>A way from one polygon into another, across one of its edges: the polygon reached, the edge, and the stretch of the edge open to it.</summary>
internal struct NavigationLink
{
    public int Target;
    public int Edge;

    /// <summary>The end of the opening on the side of the edge's first corner.</summary>
    public Vector3 Left;

    /// <summary>The end of the opening on the side of the edge's second corner.</summary>
    public Vector3 Right;
}
