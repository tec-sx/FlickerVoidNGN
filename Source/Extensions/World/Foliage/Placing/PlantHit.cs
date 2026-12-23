using System.Numerics;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Foliage.Placing;

/// <summary>A plant found by a question.</summary>
public struct PlantHit
{
    public PlantId Plant;
    public Vector3 Position;

    /// <summary>In metres, with its scale; the trunk's is 0 for a plant without one.</summary>
    public float Height;
    public float TrunkRadius;
    public Tag Species;
    public bool IsFelled;
}
