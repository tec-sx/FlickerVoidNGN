using System.Numerics;

namespace Straylight.Extensions.Water.Bodies;

/// <summary>What the still water of one body is at a place seen from above.</summary>
internal struct WaterPlace
{
    public float Height;
    public float Depth;
    public Vector2 Flow;

    /// <summary>On a river: metres down the course, the share across it and the speed the course has there.</summary>
    public float Along;
    public float Share;
    public float Speed;

    /// <summary>On a river: the way down it and how much it climbs a metre along that.</summary>
    public Vector2 Down;
    public float Climb;
}
