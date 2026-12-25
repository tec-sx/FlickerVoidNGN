using System.Numerics;

namespace Straylight.Extensions.Boids;

/// <summary>How a flock flies: how many boids, the size of the home they stay about, and how they keep to each other.</summary>
public struct FlockDescription
{
    public const int MostBoids = 4096;

    public static readonly FlockDescription Default = new FlockDescription(40, new Vector3(16, 6, 16), 4, 2, 0.8f);

    public int Count;

    /// <summary>The home round the flock's entity, in metres across, up and deep.</summary>
    public Vector3 Size;

    /// <summary>Metres a second.</summary>
    public float Speed;

    /// <summary>How far a boid sees the others it flies with, in metres.</summary>
    public float Sight;

    /// <summary>How near another may come before a boid gives way, in metres.</summary>
    public float Spacing;

    public FlockDescription(int count, Vector3 size, float speed, float sight, float spacing)
    {
        Count = count;
        Size = size;
        Speed = speed;
        Sight = sight;
        Spacing = spacing;
    }
}
