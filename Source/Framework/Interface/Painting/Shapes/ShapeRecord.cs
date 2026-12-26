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

    /// <summary>The light round a shape instead of the shape, and one inside a box's edge.</summary>
    public const uint GlowBit = 16;
    public const uint InsideBit = 32;

    public const int GroupShift = 16;

    /// <summary>A box's position and size; an outline's position and its scales across and down.</summary>
    public Vector4 Place;

    public uint Kind;
    public uint Fill;
    public uint Line;

    /// <summary>An outline's first word, or that of its curves for a glow.</summary>
    public uint Outline;

    /// <summary>A box's four corners, then its four line widths, or a glow's reach, its offset and the width of a frame it is of; each half a number long.</summary>
    public ulong Corners;
    public ulong LineWidths;
}
