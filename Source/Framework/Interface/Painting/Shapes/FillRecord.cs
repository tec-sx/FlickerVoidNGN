using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Framework.Painting.Shapes;

/// <summary>A gradient, a picture or a pattern as the GPU reads it (Paint.hlsl).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
internal struct FillRecord
{
    public const int Size = 64;

    public const uint Linear = 0;
    public const uint Round = 1;
    public const uint Picture = 2;
    public const uint Pattern = 3;

    /// <summary>The bits over the kind's: a picture stored as sRGB, and one whose colours are times its alpha.</summary>
    public const uint SrgbBit = 4;
    public const uint PremultipliedBit = 8;

    /// <summary>Where a pattern's type begins, a <see cref="PaintPatternType"/>.</summary>
    public const int PatternShift = 4;

    public uint Kind;
    public uint Texture;
    public uint Sampler;
    private readonly uint _left;

    /// <summary>A gradient's start and end; the part of a picture shown; a pattern's box, its cell and its width.</summary>
    public Vector4 Way;

    public uint Color0;
    public uint Color1;
    public uint Color2;
    public uint Color3;

    /// <summary>Where a gradient's colours lie; the way of a pattern across and down.</summary>
    public Vector4 Stops;
}
