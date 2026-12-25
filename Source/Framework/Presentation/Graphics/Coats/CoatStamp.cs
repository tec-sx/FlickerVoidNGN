using System.Numerics;

namespace Straylight.Framework.Graphics.Coats;

/// <summary>One touch of the brush on a coat, told in the coat's cells (<see cref="Straylight.Engine.Graphics.Scene.Coat.ToCells"/>). A stroke is many of them.</summary>
public struct CoatStamp
{
    /// <summary>Its middle, on the surface.</summary>
    public Vector3 Centre;

    /// <summary>The way the surface faces there, of length 1.</summary>
    public Vector3 Normal;

    /// <summary>Cells from its middle to where it ends.</summary>
    public float Radius;

    /// <summary>0 to 1, how much of its rate the brush works at.</summary>
    public float Strength;

    /// <summary>The share of its radius over which it fades out: 0 hard to its end, 1 soft from its middle.</summary>
    public float Falloff;

    /// <summary>The time it stands for; a stroke of the same seconds comes to the same paint at any frame rate.</summary>
    public float Seconds;

    /// <summary>Takes away what the brush lays.</summary>
    public bool IsInverted;

    /// <summary>Which stamp of its stroke it is: amounts are rounded by a chance that falls by it, so a stroke done again gives the same paint.</summary>
    public uint Number;
}
