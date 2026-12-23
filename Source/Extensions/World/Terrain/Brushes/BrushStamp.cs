using System.Numerics;

namespace Straylight.Extensions.Terrain.Brushes;

/// <summary>One touch of a brush: where, how wide and strong it is, and how long it lasts. A stroke is many of them.</summary>
public struct BrushStamp
{
    /// <summary>Its middle in the world, x and z.</summary>
    public Vector2 Centre;

    /// <summary>Metres from its middle to where it ends.</summary>
    public float Radius;

    /// <summary>0 to 1, how much of its rate a brush works at.</summary>
    public float Strength;

    /// <summary>The share of its radius over which it fades out: 0 hard to its end, 1 soft from its middle.</summary>
    public float Falloff;

    /// <summary>The time it stands for; a stroke of the same seconds comes to the same ground at any frame rate.</summary>
    public float Seconds;

    /// <summary>Lowers what the brush raises, takes away what it lays.</summary>
    public bool IsInverted;

    /// <summary>Which stamp of its stroke it is: whatever falls by chance falls by it, so a stroke done again gives the same ground.</summary>
    public uint Number;
}
