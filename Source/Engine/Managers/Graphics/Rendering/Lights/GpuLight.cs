using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Rendering.Lights;

/// <summary>
/// A point or spot light as Light.hlsl reads it: 80 bytes. The colour is scaled by the intensity; a point light's cone cosines lie
/// below -1, so its whole sphere is inside the cone. Cookie and Shadow are a bindless texture and the first shadow (six for a point
/// light), or <see cref="None"/>; RayShadow is the light's channel of the traced shadows, or <see cref="None"/>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Size = 80)]
public struct GpuLight
{
    public const int Size = 80;

    /// <summary>No resource, as the shaders' None.</summary>
    public const uint None = uint.MaxValue;

    public Vector3 Position;
    public float Range;
    public Vector3 Color;
    public float CosOuter;
    public Vector3 Direction;
    public float CosInner;
    public Vector3 Right;
    public uint Cookie;
    public uint Shadow;
    public float SourceRadius;
    public uint RayShadow;
}
