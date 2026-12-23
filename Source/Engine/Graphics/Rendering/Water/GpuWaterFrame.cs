using System.Numerics;
using System.Runtime.InteropServices;
using Straylight.Engine.Graphics.Rendering.Post;
using Straylight.Engine.Graphics.Rendering.Sky;

namespace Straylight.Engine.Graphics.Rendering.Water;

/// <summary>What the water's shaders share in a frame (Water.hlsl), at the start of the water's buffer, before the surfaces' records.</summary>
[StructLayout(LayoutKind.Sequential, Size = Size)]
internal struct GpuWaterFrame
{
    public const int Size = 256;

    /// <summary>The sky the water mirrors, its discs left out: the sun's and the moon's highlights stand for them.</summary>
    public GpuSky Sky;
    public Grading Grade;
    public uint Canvas;
    public Vector3 CanvasTint;
    public uint WrapSampler;
    public uint SkyMask;

    /// <summary>The waves' time now and in the frame before, which turn round after their period.</summary>
    public float Time;
    public float PreviousTime;

    /// <summary>What the surface draw leaves for the shading, and the depth behind the water.</summary>
    public uint Surface;
    public uint DepthBehind;

    /// <summary>The painted ripples and foam a look without its own takes (WaterPaint.hlsl).</summary>
    public uint Paint;
}
