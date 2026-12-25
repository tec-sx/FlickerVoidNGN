using System;

using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Graphics.Rendering.Geometry;

/// <summary>
/// The frame's draws, one for each part a mesh the camera or a shadow sees draws at its level of detail, one array per field; a draw's number is its
/// place here and its record's place among the frame buffer's draws. Made once and refilled every frame.
/// </summary>
public sealed class DrawList
{
    /// <summary>The <see cref="Group"/> of a draw the geometry pass leaves out.</summary>
    public const int Left = int.MinValue;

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

    /// <summary>Whether a decal or paint of a coat lies on the part, so its laid shader draws it.</summary>
    public bool[] Laid = Array.Empty<bool>();

    /// <summary>The coat with paint on the part, by its place among the frame's; -1 for none.</summary>
    public int[] Coat = Array.Empty<int>();

    /// <summary>What the pass drawing now draws the draw with: the geometry pass its master, plain or laid, the coverage pass after it its kind.</summary>
    public int[] Group = Array.Empty<int>();
    public GpuBuffer?[] Indices = Array.Empty<GpuBuffer?>();

    /// <summary>The part's first index, counted from its buffer's start.</summary>
    public int[] FirstIndex = Array.Empty<int>();
    public int[] IndexCount = Array.Empty<int>();

    /// <summary>Whether the camera sees the part; the rest are drawn only into shadows.</summary>
    public bool[] InView = Array.Empty<bool>();

    /// <summary>Whether a pose moves the part, so what is drawn of it, such as its shadow, is drawn anew every frame.</summary>
    public bool[] Posed = Array.Empty<bool>();

    public VertexPlace[] Vertices = Array.Empty<VertexPlace>();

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
        Laid[draw] = false;
        Coat[draw] = -1;
        Count = draw + 1;
        return draw;
    }

    /// <summary>Names the part's indices and vertices where the mesh lies.</summary>
    internal void Place(int draw, in MeshPlace mesh, in MeshPart part)
    {
        Indices[draw] = mesh.Buffer;
        FirstIndex[draw] = mesh.FirstIndex + part.FirstIndex;
        IndexCount[draw] = part.IndexCount;
        Vertices[draw] = mesh.Vertices;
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
        Array.Resize(ref Laid, capacity);
        Array.Resize(ref Coat, capacity);
        Array.Resize(ref Group, capacity);
        Array.Resize(ref Indices, capacity);
        Array.Resize(ref FirstIndex, capacity);
        Array.Resize(ref IndexCount, capacity);
        Array.Resize(ref InView, capacity);
        Array.Resize(ref Posed, capacity);
        Array.Resize(ref Vertices, capacity);
        Array.Resize(ref Box, capacity);
    }
}
