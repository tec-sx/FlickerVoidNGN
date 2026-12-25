using System.Collections.Generic;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Architect.Plans;

/// <summary>
/// A lift through several storeys: the middle of its shaft and the side one steps in from, in degrees from +Z toward +X, its inner
/// size, the storeys of its lowest and highest stop and those between it passes, and where it rests when a game starts.
/// </summary>
public sealed class PlanElevator
{
    public const float DefaultSize = 1.6f;
    public const float DefaultSpeed = 1.5f;

    public int Id;

    /// <summary>Whether it is an open platform with a railing, instead of a cab in a closed shaft.</summary>
    public bool Platform;

    public float X;
    public float Z;
    public float Heading;
    public float Width = DefaultSize;
    public float Depth = DefaultSize;
    public int From;
    public int To;
    public readonly List<int> Skips = new List<int>();
    public float Speed = DefaultSpeed;
    public int Rests;

    /// <summary>The scene's call buttons, one a stop from the lowest; the building stands each beside its stop's door.</summary>
    public readonly List<EntityId> Buttons = new List<EntityId>();

    public PlanElevator(int id, float x, float z)
    {
        Id = id;
        X = x;
        Z = z;
    }
}
