using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Rendering.Shadows;

/// <summary>The push constants of ShadowRays.hlsl.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct ShadowRayConstants
{
    /// <summary>The view depth axis of the frame before, which the history's depths were measured along.</summary>
    public Vector4 PreviousDepthAxis;
    public uint Frame;
    public uint Raw;
    public uint RawOcclusion;
    public uint Visibility;
    public uint History;

    /// <summary>None when there is no history to filter with.</summary>
    public uint PreviousVisibility;
    public uint PreviousHistory;
    public uint Number;

    /// <summary>The tangent of half the sun's angle.</summary>
    public float SunRadius;
    public uint Lamp0;
    public uint Lamp1;
    public uint Lamp2;
}
