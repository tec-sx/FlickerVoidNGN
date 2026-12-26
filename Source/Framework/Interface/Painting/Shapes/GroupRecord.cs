using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Framework.Painting.Shapes;

/// <summary>What shapes that move as one share, as the GPU reads it (Paint.hlsl): their place, how solid they are, what cuts them off.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
internal struct GroupRecord
{
    public const int Size = 32;

    /// <summary>The bit over the clip's: boxes' edges lie on whole pixels.</summary>
    public const uint WholeBit = 1u << 31;

    /// <summary>The bits between them: what moves the pixels, its number plus one, or 0.</summary>
    public const int WarpShift = 16;
    public const uint WarpBits = 0x7fffu << WarpShift;

    public Matrix3x2 Place;
    public float Opacity;

    /// <summary>The clip's number plus one, or 0.</summary>
    public uint Clip;
}
