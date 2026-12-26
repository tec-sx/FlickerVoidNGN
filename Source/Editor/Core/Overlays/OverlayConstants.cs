using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Editor.Core.Overlays;

/// <summary>The overlay shader's push constants; mirrors OverlayConstants in Overlay.hlsl.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct OverlayConstants
{
    public Matrix4x4 ViewProjection;
    public uint Vertices;

    /// <summary>The scene's depth, by its bindless index, and how many of its pixels one of the picture's has.</summary>
    public uint Depth;
    public Vector2 DepthScale;
}
