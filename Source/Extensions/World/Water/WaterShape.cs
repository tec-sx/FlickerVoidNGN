using System;
using System.Numerics;

namespace Straylight.Extensions.Water;

/// <summary>What a scene says of a body of water; the surface of a lake and of the sea lies at the entity's height.</summary>
public sealed class WaterShape
{
    public const string DefaultLook = "Extensions/Water/Looks/CalmLake.slwater";

    /// <summary>The fewest and most points of a course, and corners of an outline.</summary>
    public const int LeastPoints = 2;
    public const int LeastCorners = 3;
    public const int MostPoints = 128;

    public WaterShapeType Type;

    /// <summary>The <c>.slwater</c> file of its look.</summary>
    public string Look = DefaultLook;

    /// <summary>A river's course, down it.</summary>
    public RiverPoint[] Points = Array.Empty<RiverPoint>();

    /// <summary>A lake's corners on x and z, in the entity's space, either way round.</summary>
    public Vector2[] Outline = Array.Empty<Vector2>();

    /// <summary>How deep a lake's basin is dug, in metres.</summary>
    public float Depth = 2;

    /// <summary>Whether it cuts its bed into the Terrain.</summary>
    public bool Carves;

    /// <summary>The metres over which the bed it cuts eases back to the ground beside it.</summary>
    public float Bank = 1.5f;

    /// <summary>The compass degrees the waves of a lake or the sea run toward; 0 is toward -Z.</summary>
    public float Heading;

    /// <summary>The side of the square round the sea's entity whose bed is looked at, in metres; past it the sea is deep.</summary>
    public float Shore = 1024;

    /// <summary>Whether its look's sound is heard.</summary>
    public bool Sounds = true;
}
