using System.Numerics;

namespace Straylight.Extensions.Water;

/// <summary>A point of a river's course, in the space of its entity.</summary>
public struct RiverPoint
{
    /// <summary>Where the middle of the surface is.</summary>
    public Vector3 Position;

    /// <summary>How wide the water is and how deep in its middle, in metres.</summary>
    public float Width;
    public float Depth;

    /// <summary>How fast it runs there, in metres a second.</summary>
    public float Speed;
}
