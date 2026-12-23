using System;
using System.Numerics;

namespace Straylight.Extensions.Architect.Plans;

/// <summary>A hole in its storey's floor, as a gallery, an atrium or a hatch has: its outline and whether a railing stands round it.</summary>
public sealed class PlanHole
{
    public const int LeastPoints = 3;
    public const int MostPoints = 32;

    public int Id;
    public Vector2[] Points = Array.Empty<Vector2>();
    public bool Railing = true;

    public PlanHole(int id)
    {
        Id = id;
    }
}
