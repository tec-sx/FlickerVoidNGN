using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Framework.Painting.Shapes;

/// <summary>A box shapes are cut off at, or a cut out of one, as the GPU reads it (Paint.hlsl).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
internal struct ClipRecord
{
    public const int Size = 96;

    /// <summary>
    /// The bits of <see cref="Cuts"/>: a sweep, one over more than half a turn, segments beside each other or around, a wipe, and
    /// nothing left at all.
    /// </summary>
    public const uint SweepBit = 1;
    public const uint WideBit = 2;
    public const uint AcrossBit = 4;
    public const uint DownBit = 8;
    public const uint AroundBit = 16;
    public const uint RevealBit = 32;
    public const uint NothingBit = 64;

    /// <summary>From the target's pixels to pixels from the box's middle, along its own sides.</summary>
    public Matrix3x2 ToBox;

    /// <summary>Half the box's size in pixels.</summary>
    public Vector2 Half;
    public ulong Corners;

    /// <summary>The clip around this one plus one, or 0.</summary>
    public uint Next;

    public uint Cuts;

    /// <summary>The way that leads into the sweep where it begins, and where it ends.</summary>
    public Vector4 Sweep;

    /// <summary>
    /// Segments: how far apart the gaps are, half a gap in pixels, how far they lean a pixel and where the first segment begins; around,
    /// the distance is an angle, and the last two are the angle the first begins at and how many gaps there are.
    /// </summary>
    public Vector4 Segments;

    /// <summary>The way a wipe goes, and how far along it things show, in pixels from the middle.</summary>
    public Vector3 Reveal;
    private readonly uint _left;
}
