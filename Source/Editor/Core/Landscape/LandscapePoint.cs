using System.Numerics;

namespace Straylight.Editor.Core.Landscape;

/// <summary>A point of a shape drawn over the ground, in the world, with what a road or a river is there.</summary>
public struct LandscapePoint
{
    public Vector3 Place;

    /// <summary>Metres across; 0 in an outline.</summary>
    public float Width;

    /// <summary>A river's metres of water in its middle, and how many metres a second it runs.</summary>
    public float Depth;
    public float Speed;
}
