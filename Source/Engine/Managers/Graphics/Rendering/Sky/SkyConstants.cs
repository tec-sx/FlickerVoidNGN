using System.Numerics;
using System.Runtime.InteropServices;
using Straylight.Engine.Managers.Graphics.Rendering.Post;

namespace Straylight.Engine.Managers.Graphics.Rendering.Sky;

/// <summary>The push constants of Sky.hlsl.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct SkyConstants
{
    public Grading Grade;
    public uint Canvas;
    public uint Frame;
    public uint Output;
    public Vector3 CanvasTint;
    public uint WrapSampler;
    public float Orthographic;
    public uint Data;
    public uint Mask;
}
