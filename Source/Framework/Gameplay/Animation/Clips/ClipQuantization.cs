using System;
using System.Buffers.Binary;

namespace Straylight.Framework.Gameplay.Animation.Clips;

/// <summary>
/// How a compressed clip's values are packed and unpacked: normalised into the clip's range, then into the segment's 8-bit
/// range inside it, then into a whole number of bits; 32 bits keep the float itself. The compressor checks its choices
/// through the same arithmetic the sampler unpacks with.
/// </summary>
public static class ClipQuantization
{
    /// <summary>The bit counts a track may take per component, fewest first.</summary>
    public static ReadOnlySpan<byte> Rates
    {
        get
        {
            return new byte[] { 0, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 19, 23, 32 };
        }
    }

    public const int WholeFloat = 32;

    /// <summary>The most bits a component may take for a track's three to be read in one 64-bit word from any bit of a byte.</summary>
    public const int OneReadBits = 19;

    /// <summary>The level of <see cref="OneReadBits"/> in <see cref="Rates"/>.</summary>
    public const int OneReadLevel = 15;

    /// <summary>The value a component unpacks to.</summary>
    public static float Unpack(uint packed, int bits, float clipMinimum, float clipExtent, float segmentMinimum, float segmentExtent)
    {
        if (bits == WholeFloat)
        {
            return BitConverter.UInt32BitsToSingle(packed);
        }

        float scale;
        float offset;
        GetFactors(bits, clipMinimum, clipExtent, segmentMinimum, segmentExtent, out scale, out offset);
        return offset + (packed * scale);
    }

    /// <summary>
    /// What a component's packed bits are multiplied by and what is added to make its value, worked out once per segment: the
    /// value is <c>offset + packed * scale</c> for any bit count but <see cref="WholeFloat"/>.
    /// </summary>
    public static void GetFactors(int bits, float clipMinimum, float clipExtent, float segmentMinimum, float segmentExtent, out float scale, out float offset)
    {
        offset = clipMinimum + (clipExtent * segmentMinimum);
        scale = 0;
        if (bits > 0 && bits < WholeFloat)
        {
            float largest = (1u << bits) - 1;
            scale = clipExtent * segmentExtent / largest;
        }
    }

    /// <summary>The bits a value packs to.</summary>
    public static uint Pack(float value, int bits, float clipMinimum, float clipExtent, float segmentMinimum, float segmentExtent)
    {
        if (bits == WholeFloat)
        {
            return BitConverter.SingleToUInt32Bits(value);
        }

        if (bits == 0 || clipExtent <= 0 || segmentExtent <= 0)
        {
            return 0;
        }

        float inClip = (value - clipMinimum) / clipExtent;
        float fraction = (inClip - segmentMinimum) / segmentExtent;
        float largest = (1u << bits) - 1;
        float scaled = MathF.Round(fraction * largest);
        return (uint)Math.Clamp(scaled, 0, largest);
    }

    /// <summary>Reads <paramref name="bits"/> bits from a bit position; the data must have 8 readable bytes from that byte.</summary>
    public static uint Read(ReadOnlySpan<byte> data, long position, int bits)
    {
        if (bits == 0)
        {
            return 0;
        }

        int start = (int)(position >> 3);
        ReadOnlySpan<byte> bytes = data.Slice(start, sizeof(ulong));
        ulong word = BinaryPrimitives.ReadUInt64LittleEndian(bytes);
        int shift = (int)(position & 7);
        ulong mask = (1UL << bits) - 1;
        return (uint)((word >> shift) & mask);
    }

    /// <summary>A segment's range inside the clip's, each end rounded outward to 255ths: its lowest value and its extent.</summary>
    public static void RangeInClip(float lowest, float highest, float clipMinimum, float clipExtent, out byte minimum, out byte extent)
    {
        minimum = 0;
        extent = 0;
        if (clipExtent <= 0)
        {
            return;
        }

        float low = (lowest - clipMinimum) / clipExtent;
        float high = (highest - clipMinimum) / clipExtent;
        int lowestStep = Math.Clamp((int)MathF.Floor(low * 255), 0, 255);
        int highestStep = Math.Clamp((int)MathF.Ceiling(high * 255), lowestStep, 255);
        minimum = (byte)lowestStep;
        extent = (byte)(highestStep - lowestStep);
    }
}
