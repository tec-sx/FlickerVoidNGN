using System;

namespace Straylight.Extensions.Terrain.Ground;

/// <summary>Chance and noise that come to the same on every machine: both are made of whole numbers.</summary>
internal static class GroundNoise
{
    private const int Octaves = 4;

    // The four octaves' heights together: 1, a half, a quarter and an eighth.
    private const float Highest = 1.875f;

    /// <summary>A chance share for a place and a seed, 0 to just under 1.</summary>
    public static float GetShare(int x, int z, uint seed)
    {
        return (Hash(x, z, seed) >> 8) / 16777216f;
    }

    /// <summary>Hills and dales a metre or so apart, -1 to 1: four octaves, each half as wide and half as high as the one before.</summary>
    public static float GetHills(float x, float z, uint seed)
    {
        float sum = 0;
        float height = 1;
        for (uint octave = 0; octave < Octaves; octave++)
        {
            sum += GetValue(x, z, seed + octave) * height;
            x *= 2;
            z *= 2;
            height *= 0.5f;
        }

        return sum / Highest;
    }

    // A chance height at each whole place, eased between them.
    private static float GetValue(float x, float z, uint seed)
    {
        float floorX = MathF.Floor(x);
        float floorZ = MathF.Floor(z);
        int cellX = (int)floorX;
        int cellZ = (int)floorZ;
        float shareX = Ease(x - floorX);
        float shareZ = Ease(z - floorZ);
        float a = GetShare(cellX, cellZ, seed);
        float b = GetShare(cellX + 1, cellZ, seed);
        float c = GetShare(cellX, cellZ + 1, seed);
        float d = GetShare(cellX + 1, cellZ + 1, seed);
        float near = a + ((b - a) * shareX);
        float far = c + ((d - c) * shareX);
        return ((near + ((far - near) * shareZ)) * 2) - 1;
    }

    private static float Ease(float share)
    {
        return share * share * share * ((share * ((share * 6) - 15)) + 10);
    }

    // Evenly spread bits, by the last steps of MurmurHash3.
    private static uint Hash(int x, int z, uint seed)
    {
        uint hash = ((uint)x * 0x8DA6B343) ^ ((uint)z * 0xD8163841) ^ (seed * 0xCB1AB31F);
        hash ^= hash >> 16;
        hash *= 0x85EBCA6B;
        hash ^= hash >> 13;
        hash *= 0xC2B2AE35;
        return hash ^ (hash >> 16);
    }
}
