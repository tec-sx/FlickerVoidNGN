using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Framework.Painting.Shapes;

/// <summary>A shape as the GPU reads it (Paint.hlsl).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
internal struct ShapeRecord
{
    public const int Size = 48;

    /// <summary>The bits of <see cref="Kind"/>: an outline rather than a box, and a fill that is an entry rather than a colour.</summary>
    public const uint OutlineBit = 1;
    public const uint EntryBit = 2;

    /// <summary>An outline whose place across and down is moved to a whole pixel.</summary>
    public const uint WholeXBit = 4;
    public const uint WholeYBit = 8;

    public const int GroupShift = 16;

    /// <summary>A box's position and size; an outline's position and its scales across and down.</summary>
    public Vector4 Place;

    public uint Kind;
    public uint Fill;
    public uint Line;

    /// <summary>An outline's first word.</summary>
    public uint Outline;

    /// <summary>A box's four corners, then its four line widths, each half a number long.</summary>
    public ulong Corners;
    public ulong LineWidths;
}
