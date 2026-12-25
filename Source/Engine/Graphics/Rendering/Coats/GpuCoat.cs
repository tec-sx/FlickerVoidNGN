using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Graphics.Rendering.Coats;

/// <summary>
/// A coat in the frame buffer, as Coat.hlsl reads it: three rows that turn a place in the world into its thing's cells, the buffer
/// its bricks lie in, how a key finds its slot there, where the bricks' amounts start after the slots, a cell's metres, and the
/// places of its layers' materials by the layers' numbers. 96 bytes.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct GpuCoat
{
    public const int Size = 96;

    /// <summary>The material of a layer that is not drawn.</summary>
    public const ushort NoLayer = ushort.MaxValue;

    public Vector4 X;
    public Vector4 Y;
    public Vector4 Z;
    public uint Buffer;
    public uint Shift;
    public uint Samples;
    public float Cell;
    public LayerPlaces Layers;

    /// <summary>A material's place for each number a layer can have, the first for none.</summary>
    [InlineArray(16)]
    internal struct LayerPlaces
    {
        private ushort _first;
    }
}
