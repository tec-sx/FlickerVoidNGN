using System.Numerics;
using System.Runtime.InteropServices;

using Straylight.Engine.Managers.Graphics.Scene;

namespace Straylight.Engine.Managers.Graphics.Rendering;

/// <summary>
/// A fog volume as the fog kernels read it (FogVolumeDensity in Lighting.hlsl): its box's centre and densest density, its three axes
/// in the world with its half size along each, its colour and edge softness, and its height falloff, noise share and shape.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct GpuFogVolume
{
    public const int Size = 96;

    public Vector3 Center;
    public float Density;
    public Vector3 AxisX;
    public float HalfX;
    public Vector3 AxisY;
    public float HalfY;
    public Vector3 AxisZ;
    public float HalfZ;
    public Vector3 Color;
    public float EdgeSoftness;
    public float HeightFalloff;
    public float Noise;
    public uint Shape;
    public float Padding;

    /// <summary>The record of the table's row, its box standing on the row's position.</summary>
    public static GpuFogVolume From(FogVolumes volumes, int row)
    {
        FogVolume fog = volumes.Volume[row];
        Quaternion rotation = volumes.Rotation[row];
        Vector3 half = fog.Size / 2;
        GpuFogVolume record = new GpuFogVolume();
        record.AxisX = Vector3.Transform(Vector3.UnitX, rotation);
        record.AxisY = Vector3.Transform(Vector3.UnitY, rotation);
        record.AxisZ = Vector3.Transform(Vector3.UnitZ, rotation);
        record.Center = volumes.Position[row] + (record.AxisY * half.Y);
        record.Density = fog.Density;
        record.HalfX = half.X;
        record.HalfY = half.Y;
        record.HalfZ = half.Z;
        record.Color = fog.Color;
        record.EdgeSoftness = fog.EdgeSoftness;
        record.HeightFalloff = fog.HeightFalloff;
        record.Noise = fog.Noise;
        record.Shape = (uint)fog.Shape;
        return record;
    }
}
