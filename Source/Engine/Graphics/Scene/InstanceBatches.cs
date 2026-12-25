using System;

using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;

namespace Straylight.Engine.Graphics.Scene;

/// <summary>
/// Copies of one mesh drawn together, such as a chunk of grass or the bushes along a street, one row a batch across all the arrays.
/// Whatever owns a chunk keeps its copies in an array of its own and names it here with how many it holds; the renderer only reads
/// them, and sends them to the GPU again when the row's <see cref="Version"/> moves on. A row's materials, one for each of its mesh's
/// parts, lie one after another in <see cref="Materials"/>, as <see cref="MeshInstances"/>'s do.
/// </summary>
public sealed class InstanceBatches
{
    public int Count;

    /// <summary>Stays the same across frames: the renderer keeps the batch's buffers by it.</summary>
    public int[] Id = Array.Empty<int>();
    public MeshHandle[] Mesh = Array.Empty<MeshHandle>();

    /// <summary>The owner's copies; the first <see cref="CopyCount"/> are drawn.</summary>
    public Instance[][] Copies = Array.Empty<Instance[]>();
    public int[] CopyCount = Array.Empty<int>();

    /// <summary>Goes up each time the owner changes the copies, so the renderer sends them again.</summary>
    public uint[] Version = Array.Empty<uint>();

    /// <summary>The size of a copy whose <see cref="Instance.Scale"/> is 0, as a share of the mesh's.</summary>
    public float[] MinScale = Array.Empty<float>();

    /// <summary>The size of a copy whose <see cref="Instance.Scale"/> is 1.</summary>
    public float[] MaxScale = Array.Empty<float>();

    /// <summary>A simpler mesh the whole batch draws in place of its own beyond <see cref="StandInDistance"/>; none for no stand-in.</summary>
    public MeshHandle[] StandIn = Array.Empty<MeshHandle>();

    /// <summary>How far from the focus (else the camera) the batch's box may be before it draws its stand-in.</summary>
    public float[] StandInDistance = Array.Empty<float>();

    /// <summary>A simpler mesh the shadows draw in place of the batch's own at every distance, such as a shell round a canopy's leaf cards; none for its own.</summary>
    public MeshHandle[] ShadowMesh = Array.Empty<MeshHandle>();

    /// <summary>How its copies move in the wind, yield to touches and fade before the focus.</summary>
    public SwayProfile[] Sway = Array.Empty<SwayProfile>();

    /// <summary>Whether its copies are drawn into shadows and seen by rays.</summary>
    public bool[] CastsShadows = Array.Empty<bool>();

    /// <summary>
    /// What a copy's size on screen is multiplied by before the mesh's level of detail is picked for the whole batch; 0 draws the
    /// finest level at any size.
    /// </summary>
    public float[] DetailScale = Array.Empty<float>();

    /// <summary>
    /// Whether fewer copies are drawn, each larger, once they are too small for the coarsest level: the owner's first ones, so it
    /// orders them for any first share to lie evenly. For batches that cast no shadow.
    /// </summary>
    public bool[] Thins = Array.Empty<bool>();

    public int[] MaterialStart = Array.Empty<int>();
    public int[] MaterialCount = Array.Empty<int>();

    /// <summary>The materials of all rows, one after another.</summary>
    public MaterialHandle[] Materials = Array.Empty<MaterialHandle>();
    public int MaterialTotal;

    /// <summary>Adds a batch of the owner's first <paramref name="count"/> copies at full size, standing still, with no stand-in, no shadow mesh and no materials.</summary>
    public int Add(int id, MeshHandle mesh, Instance[] copies, int count, uint version)
    {
        int row = Count;
        if (row == Id.Length)
        {
            int capacity = TableArrays.Grown(Id.Length, row + 1);
            EnsureCapacity(capacity, Materials.Length);
        }

        Id[row] = id;
        Mesh[row] = mesh;
        Copies[row] = copies;
        CopyCount[row] = count;
        Version[row] = version;
        MinScale[row] = 1;
        MaxScale[row] = 1;
        StandIn[row] = MeshHandle.None;
        StandInDistance[row] = float.PositiveInfinity;
        ShadowMesh[row] = MeshHandle.None;
        Sway[row] = SwayProfile.Still;
        CastsShadows[row] = true;
        DetailScale[row] = 0;
        Thins[row] = false;
        MaterialStart[row] = MaterialTotal;
        MaterialCount[row] = 0;
        Count = row + 1;
        return row;
    }

    /// <summary>The row's materials, by part; they follow the materials set so far, so set them once a row.</summary>
    public void SetMaterials(int row, ReadOnlySpan<MaterialHandle> materials)
    {
        int start = MaterialTotal;
        if (start + materials.Length > Materials.Length)
        {
            int capacity = TableArrays.Grown(Materials.Length, start + materials.Length);
            TableArrays.Resize(ref Materials, capacity);
        }

        Span<MaterialHandle> placed = new Span<MaterialHandle>(Materials, start, materials.Length);
        materials.CopyTo(placed);
        MaterialStart[row] = start;
        MaterialCount[row] = materials.Length;
        MaterialTotal = start + materials.Length;
    }

    /// <summary>The material the row's part draws with; none for a part beyond the row's materials.</summary>
    public MaterialHandle GetMaterial(int row, int part)
    {
        if (part >= MaterialCount[row])
        {
            return MaterialHandle.None;
        }

        return Materials[MaterialStart[row] + part];
    }

    /// <summary>The row's copies to draw.</summary>
    public ReadOnlySpan<Instance> GetCopies(int row)
    {
        return new ReadOnlySpan<Instance>(Copies[row], 0, CopyCount[row]);
    }

    /// <summary>The scale range as the shaders read it, both ends grown so many times: the smallest and the largest as two halves.</summary>
    public uint PackScales(int row, float growth)
    {
        Half smallest = (Half)(MinScale[row] * growth);
        Half largest = (Half)(MaxScale[row] * growth);
        ushort smallestBits = BitConverter.HalfToUInt16Bits(smallest);
        ushort largestBits = BitConverter.HalfToUInt16Bits(largest);
        return smallestBits | ((uint)largestBits << 16);
    }

    public void Clear()
    {
        Count = 0;
        MaterialTotal = 0;
    }

    public void EnsureCapacity(int rows, int materials)
    {
        TableArrays.Resize(ref Id, rows);
        TableArrays.Resize(ref Mesh, rows);
        TableArrays.Resize(ref Copies, rows);
        TableArrays.Resize(ref CopyCount, rows);
        TableArrays.Resize(ref Version, rows);
        TableArrays.Resize(ref MinScale, rows);
        TableArrays.Resize(ref MaxScale, rows);
        TableArrays.Resize(ref StandIn, rows);
        TableArrays.Resize(ref StandInDistance, rows);
        TableArrays.Resize(ref ShadowMesh, rows);
        TableArrays.Resize(ref Sway, rows);
        TableArrays.Resize(ref CastsShadows, rows);
        TableArrays.Resize(ref DetailScale, rows);
        TableArrays.Resize(ref Thins, rows);
        TableArrays.Resize(ref MaterialStart, rows);
        TableArrays.Resize(ref MaterialCount, rows);
        TableArrays.Resize(ref Materials, materials);
    }

    public void CopyFrom(InstanceBatches other)
    {
        int count = other.Count;
        TableArrays.Copy(other.Id, ref Id, count);
        TableArrays.Copy(other.Mesh, ref Mesh, count);
        TableArrays.Copy(other.Copies, ref Copies, count);
        TableArrays.Copy(other.CopyCount, ref CopyCount, count);
        TableArrays.Copy(other.Version, ref Version, count);
        TableArrays.Copy(other.MinScale, ref MinScale, count);
        TableArrays.Copy(other.MaxScale, ref MaxScale, count);
        TableArrays.Copy(other.StandIn, ref StandIn, count);
        TableArrays.Copy(other.StandInDistance, ref StandInDistance, count);
        TableArrays.Copy(other.ShadowMesh, ref ShadowMesh, count);
        TableArrays.Copy(other.Sway, ref Sway, count);
        TableArrays.Copy(other.CastsShadows, ref CastsShadows, count);
        TableArrays.Copy(other.DetailScale, ref DetailScale, count);
        TableArrays.Copy(other.Thins, ref Thins, count);
        TableArrays.Copy(other.MaterialStart, ref MaterialStart, count);
        TableArrays.Copy(other.MaterialCount, ref MaterialCount, count);
        TableArrays.Copy(other.Materials, ref Materials, other.MaterialTotal);
        Count = count;
        MaterialTotal = other.MaterialTotal;
    }
}
