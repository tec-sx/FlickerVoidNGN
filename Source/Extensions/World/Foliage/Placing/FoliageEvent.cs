using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Foliage.Placing;

/// <summary>What happened to a plant this frame.</summary>
public struct FoliageEvent
{
    public FoliageEventType Type;
    public PlantId Plant;
    public Tag Species;
    public Vector3 Position;

    /// <summary>The way it fell.</summary>
    public Vector3 Direction;
    public float Height;

    /// <summary>The fallen trunk, or who came in.</summary>
    public Entity Other;
}
