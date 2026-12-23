using System;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Graphics.Meshes;

/// <summary>
/// How a vertex goes along when its mesh sways, in a stream of their own beside the attributes, 4 bytes: how far it follows its
/// branch, its place in the swing, half the side of the card it is a corner of, and its shade.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct VertexSway
{
    public const int Size = 4;

    /// <summary>The largest half side a card has, in metres.</summary>
    public const float MostHalf = 2;

    /// <summary>From 0, on the trunk, to 1 at a branch's tip.</summary>
    public byte Weight;

    /// <summary>The branch's own place in the swing, a whole turn over 256 steps.</summary>
    public byte Phase;

    /// <summary>Half the card's side in steps of <see cref="MostHalf"/> / 255; 0 for a vertex of no card.</summary>
    public byte Half;

    /// <summary>How much light the mesh's own mass leaves the vertex, from 0 to 1.</summary>
    public byte Shade;

    /// <summary>Packs shares from 0 to 1, a phase of any size in whole turns, and a card's half side in metres.</summary>
    public VertexSway(float weight, float phase, float half, float shade)
    {
        Weight = ToByte(weight);
        Phase = (byte)((int)MathF.Floor((phase - MathF.Floor(phase)) * 256) & 0xFF);
        Half = 0;
        if (half > 0)
        {
            Half = Math.Max(ToByte(half / MostHalf), (byte)1);
        }

        Shade = ToByte(shade);
    }

    private static byte ToByte(float share)
    {
        float held = Math.Clamp(share, 0, 1);
        return (byte)MathF.Round(held * 255);
    }
}
