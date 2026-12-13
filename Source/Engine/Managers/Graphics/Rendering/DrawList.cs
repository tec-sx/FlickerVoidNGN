using System;

using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Materials;
using Straylight.Engine.Managers.Graphics.Meshes;

namespace Straylight.Engine.Managers.Graphics.Rendering;

/// <summary>
/// The frame's draws, one for each part a visible mesh draws at its level of detail, one array per field; a draw's number is its
/// place here and its record's place among the frame buffer's draws. Made once and refilled every frame.
/// </summary>
public sealed class DrawList
{
    public int Count;

    /// <summary>The mesh's row in the scene's <c>MeshInstances</c>.</summary>
    public int[] Row = Array.Empty<int>();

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
        Array.Resize(ref Part, capacity);
        Array.Resize(ref Mesh, capacity);
        Array.Resize(ref Material, capacity);
        Array.Resize(ref Master, capacity);
        Array.Resize(ref MaterialFlags, capacity);
        Array.Resize(ref Indices, capacity);
        Array.Resize(ref FirstIndex, capacity);
        Array.Resize(ref IndexCount, capacity);
    }
}
