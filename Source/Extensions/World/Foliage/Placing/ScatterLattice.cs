using System;

namespace Straylight.Extensions.Foliage.Placing;

/// <summary>
/// The places plants may stand at: a square grid over the whole world, one jittered place a square, each with a threshold in the order of
/// an ordered dither. All of it comes from the square's numbers and a salt, so a changed density or rule adds plants or takes them and
/// never moves one, and half a density is an even half.
/// </summary>
internal static class ScatterLattice
{
    private static ReadOnlySpan<byte> Bayer
    {
        get
        {
            return new byte[]
            {
                0, 32, 8, 40, 2, 34, 10, 42, 48, 16, 56, 24, 50, 18, 58, 26, 12, 44, 4, 36, 14, 46, 6, 38, 60, 28, 52, 20, 62, 30, 54, 22,
                3, 35, 11, 43, 1, 33, 9, 41, 51, 19, 59, 27, 49, 17, 57, 25, 15, 47, 7, 39, 13, 45, 5, 37, 63, 31, 55, 23, 61, 29, 53, 21,
            };
        }
    }

    public static LatticePlace At(int column, int row, float spacing, uint salt)
    {
        uint first = Hash((uint)column + Hash((uint)row + Hash(salt)));
        uint second = Hash(first);
        uint third = Hash(second);
        uint fourth = Hash(third);
        LatticePlace place = new LatticePlace();
        place.X = (column + 0.5f + 0.8f * (ToUnit(first) - 0.5f)) * spacing;
        place.Z = (row + 0.5f + 0.8f * (ToUnit(second) - 0.5f)) * spacing;
        place.Threshold = (Bayer[(row & 7) * 8 + (column & 7)] + ToUnit(third)) / 64;
        place.Turn = ToUnit(fourth) * MathF.Tau;
        uint fifth = Hash(fourth);
        place.Size = ToUnit(fifth);
        place.Pick = (int)(Hash(fifth) >> 8);
        return place;
    }

    /// <summary>The density from which there is a plant at a place: its square's, or a chance of its own for a place that is not the square's.</summary>
    public static float FindThreshold(float x, float z, float spacing, uint salt)
    {
        LatticePlace place = At((int)MathF.Floor(x / spacing), (int)MathF.Floor(z / spacing), spacing, salt);
        if (MathF.Abs(place.X - x) < 0.003f && MathF.Abs(place.Z - z) < 0.003f)
        {
            return place.Threshold;
        }

        return ToUnit(Hash((uint)(int)(x * 100) + Hash((uint)(int)(z * 100) + salt)));
    }

    /// <summary>A rule's own salt, by its plant and the scatter's seed.</summary>
    public static uint SaltOf(string plant, int seed)
    {
        uint hash = 2166136261;
        for (int i = 0; i < plant.Length; i++)
        {
            hash = (hash ^ plant[i]) * 16777619;
        }

        return Hash(hash + (uint)seed);
    }

    /// <summary>Value noise from 0 to 1, smooth over squares of 1.</summary>
    public static float Noise(float x, float z, uint salt)
    {
        int column = (int)MathF.Floor(x);
        int row = (int)MathF.Floor(z);
        float across = x - column;
        float down = z - row;
        across = across * across * (3 - 2 * across);
        down = down * down * (3 - 2 * down);
        float upper = float.Lerp(Corner(column, row, salt), Corner(column + 1, row, salt), across);
        float lower = float.Lerp(Corner(column, row + 1, salt), Corner(column + 1, row + 1, salt), across);
        return float.Lerp(upper, lower, down);
    }

    /// <summary>A permuted congruential generator's step (Jarzynski and Olano 2020), as the Engine's shaders hash.</summary>
    public static uint Hash(uint value)
    {
        uint state = value * 747796405 + 2891336453;
        uint word = ((state >> (int)((state >> 28) + 4)) ^ state) * 277803737;
        return (word >> 22) ^ word;
    }

    private static float Corner(int column, int row, uint salt)
    {
        return ToUnit(Hash((uint)column + Hash((uint)row + salt)));
    }

    private static float ToUnit(uint hash)
    {
        return (hash >> 8) * (1f / (1 << 24));
    }
}
