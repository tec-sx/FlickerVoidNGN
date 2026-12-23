using System;

namespace Straylight.Framework.Navigation.Ground;

/// <summary>
/// What covers the ground of an area seen from above, as a grid of heights: ground lower than the height over it by more than the
/// first depth is of the shallow kind, by more than the second of the deep one.
/// </summary>
public struct NavigationCover
{
    /// <summary>The grid's least corner.</summary>
    public float X;
    public float Z;

    /// <summary>Metres across a square of the grid, and its squares along x and z.</summary>
    public float Cell;
    public int Width;
    public int Depth;

    public float ShallowDepth;
    public byte ShallowKind;
    public float DeepDepth;
    public byte DeepKind;
}
