using System;

using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Materials;
using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Managers.Graphics.Rendering.Geometry;

/// <summary>
/// The frame's draws, one for each part a mesh the camera or a shadow sees draws at its level of detail, one array per field; a draw's number is its
/// place here and its record's place among the frame buffer's draws. Made once and refilled every frame.
/// </summary>
public sealed class DrawList
{
    public int Count;

    /// <summary>The mesh's row in the scene's <c>MeshInstances</c>, or -1 for an instance batch's draw.</summary>
    public int[] Row = Array.Empty<int>();

    /// <summary>The instance batch the draw draws copies of, by its place among the frame's batches; -1 for a mesh's draw.</summary>
    public int[] Batch = Array.Empty<int>();

    /// <summary>The part's number in its mesh.</summary>
    public int[] Part = Array.Empty<int>();
    public MeshHandle[] Mesh = Array.Empty<MeshHandle>();
    public MaterialHandle[] Material = Array.Empty<MaterialHandle>();

    /// <summary>The material's master by number, or <see cref="MaterialTable.NoMaster"/>.</summary>
    public int[] Master = Array.Empty<int>();
    public MaterialFlags[] MaterialFlags = Array.Empty<MaterialFlags>();
    public GpuBuffer?[] Indices = Array.Empty<GpuBuffer?>();
    public int[] FirstIndex = Array.Empty<int>();
    public int[] IndexCount = Array.Empty<int>();

    /// <summary>Whether the camera sees the part; the rest are drawn only into shadows.</summary>
    public bool[] InView = Array.Empty<bool>();

    /// <summary>Whether a pose moves the part, so what is drawn of it, such as its shadow, is drawn anew every frame.</summary>
    public bool[] Posed = Array.Empty<bool>();

    /// <summary>
    /// Where the draw reads its vertices, by bindless index: its positions now and the frame before, and its attributes; a posed
    /// part's are its pose's, the rest its mesh's own.
    /// </summary>
    public uint[] Positions = Array.Empty<uint>();
    public uint[] PreviousPositions = Array.Empty<uint>();
    public uint[] Attributes = Array.Empty<uint>();

    /// <summary>Whether the part is drawn into shadows.</summary>
    public bool[] Casts = Array.Empty<bool>();

    /// <summary>The box round the part in the world, or round every copy of a batch.</summary>
    public Bounds[] Box = Array.Empty<Bounds>();

    public int Capacity
    {
        get
        {
            return Row.Length;
        }
    }

    public void Clear()
    {
        Count = 0;
    }

    public int Add(int row, int part, MeshHandle mesh, MaterialHandle material)
    {
        int draw = Count;
        if (draw == Row.Length)
        {
            Grow(draw + 1);
        }

        Row[draw] = row;
        Batch[draw] = -1;
        Part[draw] = part;
        Mesh[draw] = mesh;
        Material[draw] = material;
        Count = draw + 1;
        return draw;
    }

    private void Grow(int wanted)
    {
        int least = Math.Max(wanted, 64);
        int capacity = Math.Max(Row.Length * 2, least);
        Array.Resize(ref Row, capacity);
        Array.Resize(ref Batch, capacity);
        Array.Resize(ref Casts, capacity);
        Array.Resize(ref Part, capacity);
        Array.Resize(ref Mesh, capacity);
        Array.Resize(ref Material, capacity);
        Array.Resize(ref Master, capacity);
        Array.Resize(ref MaterialFlags, capacity);
        Array.Resize(ref Indices, capacity);
        Array.Resize(ref FirstIndex, capacity);
        Array.Resize(ref IndexCount, capacity);
        Array.Resize(ref InView, capacity);
        Array.Resize(ref Posed, capacity);
        Array.Resize(ref Positions, capacity);
        Array.Resize(ref PreviousPositions, capacity);
        Array.Resize(ref Attributes, capacity);
        Array.Resize(ref Box, capacity);
    }
}
