using System;
using System.Numerics;

namespace Straylight.Extensions.Terrain.Ground;

/// <summary>Packs a linear colour into a texel as pictures are kept, which gives dark colours more of its 256 steps.</summary>
internal static class Srgb
{
    /// <summary>Red in the lowest byte, then green and blue, all of it there in the highest.</summary>
    public static uint Pack(Vector3 color)
    {
        uint red = Encode(color.X);
        uint green = Encode(color.Y);
        uint blue = Encode(color.Z);
        return red | (green << 8) | (blue << 16) | 0xFF000000;
    }

    private static uint Encode(float linear)
    {
        float held = Math.Clamp(linear, 0, 1);
        float shown = held * 12.92f;
        if (held > 0.0031308f)
        {
            shown = (1.055f * MathF.Pow(held, 1 / 2.4f)) - 0.055f;
        }

        return (uint)((shown * 255) + 0.5f);
    }
}
