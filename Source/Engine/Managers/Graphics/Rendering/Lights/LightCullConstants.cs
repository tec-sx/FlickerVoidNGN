using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Rendering.Lights;

/// <summary>
/// The push constants of LightCull.hlsl: the frame buffer holding the lights, the cluster buffer written, the camera's slicing and
/// extents, and the view matrix's columns, which turn a light into view space.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct LightCullConstants
{
    public uint Frame;
    public uint Output;
    public uint LightCount;
    public uint Logarithmic;
    public float Near;
    public float Far;
    public Vector2 Extent;
    public Vector4 ViewX;
    public Vector4 ViewY;
    public Vector4 ViewZ;
}
