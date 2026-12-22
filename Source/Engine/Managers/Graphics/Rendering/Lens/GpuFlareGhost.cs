using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Rendering.Lens;

/// <summary>A flare ghost as Flare.hlsl reads it: its colour, then its scale.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct GpuFlareGhost
{
    public const int Size = 16;

    public Vector3 Color;
    public float Scale;
}
