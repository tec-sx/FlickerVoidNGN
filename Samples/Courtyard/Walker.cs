using System.Numerics;
using Straylight.Framework.Entities;

namespace Straylight.Samples.Courtyard;

/// <summary>Someone who walks the courtyard: how far from home, and whom they gather at when the bell rings; the Navigation part's mover walks them.</summary>
public struct Walker
{
    public float Radius;
    public Entity Gather;

    /// <summary>Where they stood when play began.</summary>
    public Vector3 Home;
}
