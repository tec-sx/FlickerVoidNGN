using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Rendering.Lens;

/// <summary>The push constants of Bloom.hlsl, for one level.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct BloomConstants
{
    public Vector2 SourceTexel;
    public Vector2 DestinationSize;
    public uint Source;
    public uint Destination;
    public uint Sampler;
    public float Radius;
}
