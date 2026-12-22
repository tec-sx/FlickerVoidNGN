using System.Runtime.CompilerServices;

namespace Straylight.Engine.Services.Common;

/// <summary>
/// Two numbers as one dictionary key. A long's hash is its halves combined, which for neighbouring numbers gives a few hashes for
/// thousands of pairs; each half multiplied by an odd number first still names one pair, the way round it is given, and gives many.
/// </summary>
public static class PairKey
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static long Of(int first, int second)
    {
        uint high = (uint)first * 0x9E3779B1u;
        uint low = (uint)second * 0x85EBCA77u;
        return ((long)high << 32) | low;
    }
}
