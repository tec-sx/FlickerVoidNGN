using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Framework.Painting.Shapes;

/// <summary>A box shapes are cut off at, as the GPU reads it (Paint.hlsl).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
internal struct ClipRecord
{
    public const int Size = 64;

    /// <summary>From the target's pixels to pixels from the box's middle, along its own sides.</summary>
    public Matrix3x2 ToBox;

    /// <summary>Half the box's size in pixels.</summary>
    public Vector2 Half;
    public ulong Corners;

    /// <summary>The clip around this one plus one, or 0.</summary>
    public uint Next;

    private readonly uint _left0;
    private readonly uint _left1;
    private readonly uint _left2;
    private readonly uint _left3;
    private readonly uint _left4;
}
