using System.Numerics;
using System.Runtime.InteropServices;
using Straylight.Engine.Graphics.Rendering.Post;
using Straylight.Engine.Graphics.Rendering.Sky;

namespace Straylight.Engine.Graphics.Rendering.Water;

/// <summary>What the water's shaders share in a frame (Water.hlsl), at the start of the water's buffer, before the surfaces' records.</summary>
[StructLayout(LayoutKind.Sequential, Size = Size)]
internal struct GpuWaterFrame
{
    public const int Size = 320;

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

    /// <summary>The highest any water in the frame wets its banks, in metres.</summary>
    public float WetHeight;

    /// <summary>The simulation's window: the least x and z it covers, the same when its ripples were last stepped, and the seconds since.</summary>
    public Vector2 WindowMin;
    public Vector2 RipplesMin;
    public float RippleSeconds;

    /// <summary>How many seconds foam the water whipped up lasts.</summary>
    public float FoamLife;

    /// <summary>The water from above, and its ripples now and before the step, none while they rest.</summary>
    public uint Info;
    public uint Ripples;
    public uint RipplesBefore;

    /// <summary>The byte of this buffer the touches start at.</summary>
    public uint Touches;

    /// <summary>
    /// The picture of the water over an eye in it (Underwater.cs): the least x and z it covers, over how many metres, the height its
    /// heights count from, and the picture, none while the eye is over the water.
    /// </summary>
    public Vector2 NearMin;
    public float NearSize;
    public float NearLevel;
    public uint Near;
}
