using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Graphics.Rendering.Water;

/// <summary>A ball that touches the water as WaterSimulation.hlsl reads it, 32 bytes.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct GpuTouch
{
    public const int Size = 32;

    public Vector3 Position;
    public float Radius;
    public Vector3 Velocity;
    public float Padding;
}
