using System;
using System.Numerics;

namespace Straylight.Engine.Managers.Graphics.Scene;

/// <summary>
/// The frame's irradiance volumes, one row across all the arrays: boxes (unturned) filled with a grid of probes that light what
/// stands inside with light bounced off the scene. A frame that traces rays traces the first volume's probes live; the others,
/// and every volume of a frame that doesn't, light with the probes baked for them, or with the ambient light alone without.
/// </summary>
public sealed class ProbeVolumes
{
    public int Count;

    /// <summary>The volume's id from Framework, which stays while the volume does.</summary>
    public int[] Id = Array.Empty<int>();
    public Vector3[] Center = Array.Empty<Vector3>();

    /// <summary>The box's size in world units.</summary>
    public Vector3[] Size = Array.Empty<Vector3>();
    public int[] CountX = Array.Empty<int>();
    public int[] CountY = Array.Empty<int>();
    public int[] CountZ = Array.Empty<int>();

    /// <summary>The probes baked for the volume, with the same counts, or null.</summary>
    public IrradianceProbes?[] Baked = Array.Empty<IrradianceProbes?>();

    public int Add(int id, Vector3 center, Vector3 size, int countX, int countY, int countZ)
    {
        int row = Count;
        if (row == Id.Length)
        {
            int capacity = TableArrays.Grown(Id.Length, row + 1);
            EnsureCapacity(capacity);
        }

        Id[row] = id;
        Center[row] = center;
        Size[row] = size;
        CountX[row] = Math.Max(countX, 1);
        CountY[row] = Math.Max(countY, 1);
        CountZ[row] = Math.Max(countZ, 1);
        Baked[row] = null;
        Count = row + 1;
        return row;
    }

    /// <summary>
    /// Where a probe sits: the box splits into equal cells, a probe in the middle of each, so probes keep off the walls and floors a
    /// volume is fitted to; surfaces between the outer probes and the box's sides take the outer probes' light.
    /// </summary>
    public Vector3 GetProbePosition(int row, int x, int y, int z)
    {
        Vector3 cells = new Vector3(CountX[row], CountY[row], CountZ[row]);
        Vector3 cell = new Vector3(x + 0.5f, y + 0.5f, z + 0.5f);
        Vector3 min = Center[row] - (Size[row] / 2);
        return min + (Size[row] * cell / cells);
    }

    public void Clear()
    {
        Count = 0;
    }

    public void EnsureCapacity(int rows)
    {
        TableArrays.Resize(ref Id, rows);
        TableArrays.Resize(ref Center, rows);
        TableArrays.Resize(ref Size, rows);
        TableArrays.Resize(ref CountX, rows);
        TableArrays.Resize(ref CountY, rows);
        TableArrays.Resize(ref CountZ, rows);
        TableArrays.Resize(ref Baked, rows);
    }

    public void CopyFrom(ProbeVolumes other)
    {
        int count = other.Count;
        TableArrays.Copy(other.Id, ref Id, count);
        TableArrays.Copy(other.Center, ref Center, count);
        TableArrays.Copy(other.Size, ref Size, count);
        TableArrays.Copy(other.CountX, ref CountX, count);
        TableArrays.Copy(other.CountY, ref CountY, count);
        TableArrays.Copy(other.CountZ, ref CountZ, count);
        TableArrays.Copy(other.Baked, ref Baked, count);
        Count = count;
    }
}
