using System.Numerics;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Water;

/// <summary>What the water is at a place.</summary>
public struct WaterSample
{
    /// <summary>The surface's height in the world, its waves in it.</summary>
    public float Height;

    /// <summary>The height less the bed's; 0 or less is dry.</summary>
    public float Depth;

    public Vector3 Normal;

    /// <summary>How the water runs, in metres a second, without the to and fro of its waves.</summary>
    public Vector3 Velocity;

    /// <summary>Which body of water; none where there is none.</summary>
    public Entity Body;
}
