using System;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Graphics.Rendering.Decals;

/// <summary>
/// A decal in the frame buffer, as Decal.hlsl reads it: three rows that turn a place in the world into its box, whose inside is -0.5
/// to 0.5 along each, then its material's place, with <see cref="PremultipliedBit"/> where its picture's colours are times their
/// alpha, its opacity, what takes it along and its tiling as two halves. 64 bytes.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct GpuDecal
{
    public const int Size = 64;
    public const uint PremultipliedBit = 1u << 31;

    public Vector4 X;
    public Vector4 Y;
    public Vector4 Z;
    public uint Material;
    public float Opacity;
    public uint Carrier;
    public Half TilingX;
    public Half TilingY;
}
