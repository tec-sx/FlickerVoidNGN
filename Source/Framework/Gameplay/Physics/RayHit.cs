using System.Numerics;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Gameplay.Physics;

/// <summary>Where a trace hit: whose body, the point, the surface's normal there, and how far along the trace.</summary>
public struct RayHit
{
    public Entity Entity;
    public Vector3 Point;
    public Vector3 Normal;
    public float Distance;
}
