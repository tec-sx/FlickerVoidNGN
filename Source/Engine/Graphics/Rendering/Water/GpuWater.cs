using System.Numerics;
using System.Runtime.InteropServices;
using Straylight.Engine.Graphics.Scene;

namespace Straylight.Engine.Graphics.Rendering.Water;

/// <summary>A water surface as Water.hlsl reads it, 448 bytes, a row each after the <see cref="GpuWaterFrame"/>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct GpuWater
{
    public const int Size = 448;

    public WaterWaves Waves;
    public WaterLookValues Look;
    public float Level;
    public float Share;
    public Vector2 Drift;
    public Vector4 MapPlace;

    /// <summary>The surface's pictures by their bindless indices, and its <see cref="WaterSurfaceType"/>.</summary>
    public uint Map;
    public uint NormalMap;
    public uint FoamMap;
    public uint Type;

    /// <summary>The buffer its mesh lies in, and the bytes its positions and attributes start at.</summary>
    public uint Vertices;
    public uint Positions;
    public uint Attributes;
    public uint Padding;

    /// <summary>Where a following grid stands, on x and z.</summary>
    public Vector2 Origin;
    public Vector2 OriginPadding;
}
