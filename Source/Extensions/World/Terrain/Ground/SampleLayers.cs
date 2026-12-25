using System;

namespace Straylight.Extensions.Terrain.Ground;

/// <summary>
/// What painting makes of a sample's two layers, one over the other, and how much the upper one covers (0 to 255), in the 32 bits of
/// <see cref="TerrainDataType.Control"/>. A sample has room for two: a third takes the place of the weakest.
/// </summary>
internal static class SampleLayers
{
    private const float Whole = 255;

    // While a brush paints a third layer, the weaker of the two goes so much faster than the new one comes, down to a tenth.
    private const int Haste = 3;
    private const float Tenth = Whole / 10;

    /// <summary>A sample at least a share of which is a layer, as a road lays its own; where the layer would be the weakest of three it stays as it was.</summary>
    public static uint Cover(uint control, int layer, float share)
    {
        int below = (int)(control & 255);
        int over = (int)((control >> 8) & 255);
        float blend = (control >> 16) & 255;
        float cover = share * Whole;
        if (layer == below)
        {
            return Pack(below, over, MathF.Min(blend, Whole - cover), 0.5f);
        }

        if (layer == over)
        {
            return Pack(below, over, MathF.Max(blend, cover), 0.5f);
        }

        float belowCover = (Whole - blend) * (1 - share);
        float overCover = blend * (1 - share);
        if (overCover <= belowCover && overCover <= cover)
        {
            return Pack(below, layer, Whole * cover / (belowCover + cover), 0.5f);
        }

        if (belowCover <= cover)
        {
            return Pack(over, layer, Whole * cover / (overCover + cover), 0.5f);
        }

        return control;
    }

    /// <summary>
    /// A sample painted a share of the way to a layer alone. The chance, 0 to 1, rounds the cover, so shares too small for a step of it
    /// still add up.
    /// </summary>
    public static uint Paint(uint control, int layer, float share, float chance)
    {
        int below = (int)(control & 255);
        int over = (int)((control >> 8) & 255);
        float blend = (control >> 16) & 255;
        if (layer == below)
        {
            return Pack(below, over, blend * (1 - share), chance);
        }

        if (layer == over || blend == 0)
        {
            return Pack(below, layer, blend + (share * (Whole - blend)), chance);
        }

        float left = MathF.Pow(1 - share, Haste);
        if (blend < Whole / 2)
        {
            blend *= left;
            if (blend > Tenth)
            {
                return Pack(below, over, blend, chance);
            }

            return Pack(below, layer, share * Whole, chance);
        }

        blend = Whole - ((Whole - blend) * left);
        if (blend < Whole - Tenth)
        {
            return Pack(below, over, blend, chance);
        }

        return Pack(over, layer, share * Whole, chance);
    }

    /// <summary>A sample from which a share of a layer is taken, as long as there is another to show.</summary>
    public static uint Erase(uint control, int layer, float share, float chance)
    {
        int below = (int)(control & 255);
        int over = (int)((control >> 8) & 255);
        float blend = (control >> 16) & 255;
        if (blend > 0 && layer == over)
        {
            return Pack(below, over, blend * (1 - share), chance);
        }

        if (blend > 0 && layer == below)
        {
            return Pack(below, over, blend + (share * (Whole - blend)), chance);
        }

        return control;
    }

    /// <summary>Eases a byte a share of the way to another, rounded by chance as <see cref="Paint"/> does.</summary>
    public static uint Ease(uint value, float to, float share, float chance)
    {
        return (uint)(value + ((to - value) * share) + chance);
    }

    // A layer that covers all or nothing of the other leaves one alone.
    private static uint Pack(int below, int over, float blend, float chance)
    {
        uint cover = (uint)(blend + chance);
        if (cover == 0)
        {
            return (uint)below;
        }

        if (cover >= (uint)Whole)
        {
            return (uint)over;
        }

        return (uint)below | ((uint)over << 8) | (cover << 16);
    }
}
