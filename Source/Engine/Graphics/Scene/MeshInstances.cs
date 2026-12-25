using System;
using System.Numerics;

using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Graphics.Scene;

/// <summary>
/// Every mesh to draw this frame, one row across all the arrays. Culling reads the four bounds arrays and nothing else; drawing
/// reads the rows that passed. A row's materials, one for each of its mesh's parts, lie one after another in
/// <see cref="Materials"/>; a part beyond them draws with the default material.
/// </summary>
public sealed class MeshInstances
{
    public int Count;

    /// <summary>Stays the same across frames: finds where the mesh stood the frame before and its pose.</summary>
    public int[] Id = Array.Empty<int>();

    /// <summary>The centre of the ball around the mesh, in the world.</summary>
    public float[] BoundsX = Array.Empty<float>();
    public float[] BoundsY = Array.Empty<float>();
    public float[] BoundsZ = Array.Empty<float>();
    public float[] BoundsRadius = Array.Empty<float>();
    public Matrix4x4[] World = Array.Empty<Matrix4x4>();
    public MeshHandle[] Mesh = Array.Empty<MeshHandle>();
    public int[] MaterialStart = Array.Empty<int>();
    public int[] MaterialCount = Array.Empty<int>();
    public MeshFlags[] Flags = Array.Empty<MeshFlags>();

    /// <summary>The level of detail to draw whatever its size; -1 picks it by its size on screen.</summary>
    public sbyte[] Level = Array.Empty<sbyte>();

    /// <summary>The colour of the line drawn around the mesh over whatever stands in front of it; a w of 0 draws none.</summary>
    public Vector4[] Outline = Array.Empty<Vector4>();

    /// <summary>
    /// The pose in the scene's <see cref="SkinPalette"/> that moves the mesh's skinned parts, whose ball must hold them in it; -1
    /// draws them in their bind pose.
    /// </summary>
    public int[] Pose = Array.Empty<int>();

    /// <summary>How the skinned parts blend their joints whatever each part says, as a <see cref="SkinMethod"/>; -1 keeps each part's own.</summary>
    public sbyte[] Method = Array.Empty<sbyte>();

    /// <summary>What takes the mesh along, a number of whoever fills the scene, 0 for the world: only decals of the same one lie on it.</summary>
    public int[] Carrier = Array.Empty<int>();

    /// <summary>The row of the scene's <see cref="CoatInstances"/> that is painted on the mesh, -1 for none; a posed mesh's skinned parts take none.</summary>
    public int[] Coat = Array.Empty<int>();

    /// <summary>The materials of all rows, one after another.</summary>
    public MaterialHandle[] Materials = Array.Empty<MaterialHandle>();
    public int MaterialTotal;

    public int Capacity
    {
        get
        {
            return Id.Length;
        }
    }

    /// <summary>Adds a row that stands in the world with no flags, no outline, no materials, no pose, no coat and its level by size, and returns it so the caller can set the rest.</summary>
    public int Add(int id, in Matrix4x4 world, MeshHandle mesh, in BoundingSphere bounds)
    {
        int row = Count;
        if (row == Id.Length)
        {
            int capacity = TableArrays.Grown(Id.Length, row + 1);
            EnsureCapacity(capacity, Materials.Length);
        }

        Id[row] = id;
        BoundsX[row] = bounds.Center.X;
        BoundsY[row] = bounds.Center.Y;
        BoundsZ[row] = bounds.Center.Z;
        BoundsRadius[row] = bounds.Radius;
        World[row] = world;
        Mesh[row] = mesh;
        MaterialStart[row] = MaterialTotal;
        MaterialCount[row] = 0;
        Flags[row] = MeshFlags.None;
        Level[row] = -1;
        Outline[row] = Vector4.Zero;
        Pose[row] = -1;
        Method[row] = -1;
        Carrier[row] = 0;
        Coat[row] = -1;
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

    /// <summary>Forgets every row; no memory is given back.</summary>
    public void Clear()
    {
        Count = 0;
        MaterialTotal = 0;
    }

    /// <summary>Grows the arrays to hold that many rows and materials, outside a frame, so adding never allocates.</summary>
    public void EnsureCapacity(int rows, int materials)
    {
        TableArrays.Resize(ref Id, rows);
        TableArrays.Resize(ref BoundsX, rows);
        TableArrays.Resize(ref BoundsY, rows);
        TableArrays.Resize(ref BoundsZ, rows);
        TableArrays.Resize(ref BoundsRadius, rows);
        TableArrays.Resize(ref World, rows);
        TableArrays.Resize(ref Mesh, rows);
        TableArrays.Resize(ref MaterialStart, rows);
        TableArrays.Resize(ref MaterialCount, rows);
        TableArrays.Resize(ref Flags, rows);
        TableArrays.Resize(ref Level, rows);
        TableArrays.Resize(ref Outline, rows);
        TableArrays.Resize(ref Pose, rows);
        TableArrays.Resize(ref Method, rows);
        TableArrays.Resize(ref Carrier, rows);
        TableArrays.Resize(ref Coat, rows);
        TableArrays.Resize(ref Materials, materials);
    }

    public void CopyFrom(MeshInstances other)
    {
        int count = other.Count;
        TableArrays.Copy(other.Id, ref Id, count);
        TableArrays.Copy(other.BoundsX, ref BoundsX, count);
        TableArrays.Copy(other.BoundsY, ref BoundsY, count);
        TableArrays.Copy(other.BoundsZ, ref BoundsZ, count);
        TableArrays.Copy(other.BoundsRadius, ref BoundsRadius, count);
        TableArrays.Copy(other.World, ref World, count);
        TableArrays.Copy(other.Mesh, ref Mesh, count);
        TableArrays.Copy(other.MaterialStart, ref MaterialStart, count);
        TableArrays.Copy(other.MaterialCount, ref MaterialCount, count);
        TableArrays.Copy(other.Flags, ref Flags, count);
        TableArrays.Copy(other.Level, ref Level, count);
        TableArrays.Copy(other.Outline, ref Outline, count);
        TableArrays.Copy(other.Pose, ref Pose, count);
        TableArrays.Copy(other.Method, ref Method, count);
        TableArrays.Copy(other.Carrier, ref Carrier, count);
        TableArrays.Copy(other.Coat, ref Coat, count);
        TableArrays.Copy(other.Materials, ref Materials, other.MaterialTotal);
        Count = count;
        MaterialTotal = other.MaterialTotal;
    }
}
