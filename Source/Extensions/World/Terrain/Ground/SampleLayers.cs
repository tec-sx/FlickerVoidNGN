using System;

namespace Straylight.Extensions.Terrain.Ground;

/// <summary>
/// The two layers a sample has, one over the other, and how much the upper one covers, in the 32 bits of
/// <see cref="TerrainDataType.Control"/>.
/// </summary>
internal static class SampleLayers
{
    /// <summary>A sample of which so much is a layer now: of three layers the weakest gives way, the new one too.</summary>
    public static uint Cover(uint control, int layer, float share)
    {
        int below = (int)(control & 255);
        int over = (int)((control >> 8) & 255);
        float blend = ((control >> 16) & 255) / 255f;
        if (layer == below)
        {
            return Pack(below, over, MathF.Min(blend, 1 - share));
        }

        if (layer == over)
        {
            return Pack(below, over, MathF.Max(blend, share));
        }

        float belowShare = (1 - blend) * (1 - share);
        float overShare = blend * (1 - share);
        if (overShare <= MathF.Min(belowShare, share))
        {
            return Pack(below, layer, share / (belowShare + share));
        }

        if (belowShare <= share)
        {
            return Pack(over, layer, share / (overShare + share));
        }

        return control;
    }

    /// <summary>One layer over another; one that covers all of it is alone.</summary>
    public static uint Pack(int below, int over, float blend)
    {
        uint share = (uint)((Math.Clamp(blend, 0, 1) * 255) + 0.5f);
        if (share == 255)
        {
            return (uint)over;
        }

        return (uint)below | ((uint)over << 8) | (share << 16);
    }
}
