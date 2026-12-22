using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Rendering.Shadows;

/// <summary>
/// A shadow as Lighting.hlsl reads it: 96 bytes. The matrix maps world space to atlas coordinates and depth; the rect keeps
/// filtering inside the tile (min u, min v, max u, max v); a texel covers TexelPerDistance * distance + TexelConstant world units,
/// for the normal offset that keeps surfaces from shadowing themselves.
/// </summary>
[StructLayout(LayoutKind.Sequential, Size = 96)]
public struct GpuShadow
{
    public const int Size = 96;

    public Matrix4x4 WorldToAtlas;
    public Vector4 Rect;
    public float TexelPerDistance;
    public float TexelConstant;
}
