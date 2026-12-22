using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Rendering.Sky;

/// <summary>
/// The start of the fog's own data (LoadFogData in Lighting.hlsl): how many fog volumes follow it, the mood's noise share and wisp
/// size, and how far the wind has carried the noise so far.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct GpuFogHeader
{
    public const int Size = 32;

    public uint VolumeCount;
    public float Noise;
    public float NoiseScale;
    public float Padding;
    public Vector3 Drift;
    public float Padding2;
}
