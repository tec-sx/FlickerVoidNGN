using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Rendering.Shadows;

/// <summary>
/// The push constants of Shadow.hlsl for one shadow view: its view and projection, the frame buffer, and for a draw of copies its number
/// and where the copies lie (None for single meshes, whose number each row of the draw carries).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct ShadowConstants
{
    public Matrix4x4 ViewProjection;
    public uint Frame;
    public uint Draw;
    public uint Copies;
}
