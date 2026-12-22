using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Rendering.Shadows;

/// <summary>
/// The push constants of Shadow.hlsl, for one mesh part in one shadow view: where it lands, its positions, the frame buffer and draw
/// number a cutout part reads its paint through, copies, and its attributes stream.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct ShadowConstants
{
    public Matrix4x4 WorldViewProjection;
    public uint Vertices;
    public uint Frame;
    public uint Draw;
    public uint Copies;
    public uint Attributes;
}
