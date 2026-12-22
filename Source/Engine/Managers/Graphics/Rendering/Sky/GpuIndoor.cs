using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Rendering.Sky;

/// <summary>An indoor volume's box and ambient share as Frame.hlsl reads it from the frame buffer: 32 bytes.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct GpuIndoor
{
    public const int Size = 32;

    public Vector3 Min;
    public float Ambient;
    public Vector3 Max;
    public float Padding;
}
