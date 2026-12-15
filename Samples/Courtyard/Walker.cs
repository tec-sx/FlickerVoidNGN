using System.Numerics;
using Straylight.Framework.Entities;

namespace Straylight.Samples.Courtyard;

/// <summary>Someone who walks the courtyard: how fast, how far from home, and whom they gather at when the bell rings.</summary>
public struct Walker
{
    public float Speed;
    public float Radius;
    public Entity Gather;

    /// <summary>Where they stood when play began.</summary>
    public Vector3 Home;
}
