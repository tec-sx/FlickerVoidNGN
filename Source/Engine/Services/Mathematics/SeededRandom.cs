using System;
using System.Runtime.CompilerServices;

namespace Straylight.Engine.Services.Mathematics;

/// <summary>
/// Chance that can be repeated (SplitMix64): a seed, and a state that can be saved and set back, so the same numbers follow. A struct
/// that lives inside its owner and is handed on by reference. It rolls what the old engine's GameRandom rolled.
/// </summary>
public struct SeededRandom
{
    /// <summary>The whole state: save it, set it back, and the same numbers follow.</summary>
    public ulong State;

    public SeededRandom(ulong seed)
    {
        State = seed;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ulong NextUInt64()
    {
        State += 0x9E3779B97F4A7C15;
        ulong value = State;
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EB;
        return value ^ (value >> 31);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public uint NextUInt32()
    {
        ulong value = NextUInt64();
        return (uint)(value >> 32);
    }

    /// <summary>A whole number from <paramref name="minValue"/> up to, not including, <paramref name="maxValue"/>; an empty range gives its start.</summary>
    public int Next(int minValue, int maxValue)
    {
        if (minValue > maxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(minValue), "The range starts after it ends.");
        }

        ulong range = (ulong)((long)maxValue - minValue);
        ulong below = NextBelow(range);
        return (int)(minValue + (long)below);
    }

    /// <summary>From 0 up to, not including, 1.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float NextSingle()
    {
        ulong value = NextUInt64();
        return (value >> 40) * (1.0f / (1U << 24));
    }

    /// <summary>From 0 up to, not including, 1.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public double NextDouble()
    {
        ulong value = NextUInt64();
        return (value >> 11) * (1.0 / (1UL << 53));
    }

    /// <summary>A number from zero up to the range, unbiased (Lemire's multiply and reject, as .NET's own generator does).</summary>
    private ulong NextBelow(ulong range)
    {
        ulong next = NextUInt64();
        ulong low;
        ulong high = Math.BigMul(next, range, out low);
        if (low < range)
        {
            ulong threshold = (0 - range) % range;
            while (low < threshold)
            {
                next = NextUInt64();
                high = Math.BigMul(next, range, out low);
            }
        }

        return high;
    }
}
