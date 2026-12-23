using System.Numerics;

namespace Straylight.Extensions.Water.Waves;

/// <summary>A point of a waved surface: how far the waves move it from where it rests, which way the surface faces there and how much of its area it keeps.</summary>
public struct WavePoint
{
    public Vector3 Offset;
    public Vector3 Normal;

    /// <summary>1 on still water, toward 0 where a crest folds.</summary>
    public float Area;
}
