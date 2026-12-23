using System.Numerics;

namespace Straylight.Extensions.Water.Bodies;

/// <summary>Where a river runs out into a lake or the sea: its current and its foam run on into them for a while.</summary>
internal struct RiverMouth
{
    /// <summary>Its end and the way it runs there, on x and z.</summary>
    public Vector2 Place;
    public Vector2 Down;

    public float HalfWidth;
    public float Speed;

    /// <summary>How much foam it brings, 0 to 1.</summary>
    public float Foam;
}
