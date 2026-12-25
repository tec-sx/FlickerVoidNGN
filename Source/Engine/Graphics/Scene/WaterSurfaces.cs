using System;
using System.Numerics;
using System.Runtime.InteropServices;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Graphics.Scene;

/// <summary>The water surfaces a scene draws, one row across all the arrays; whoever owns a row writes its fields.</summary>
public sealed class WaterSurfaces
{
    /// <summary>The most rows there are; one added past them is left out.</summary>
    public const int Capacity = 64;

    public int Count;
    public readonly WaterSurfaceType[] Type = new WaterSurfaceType[Capacity];
    public readonly MeshHandle[] Mesh = new MeshHandle[Capacity];

    /// <summary>The box round everything the surface may reach, its waves' crests too.</summary>
    public readonly Bounds[] Box = new Bounds[Capacity];

    /// <summary>The height of the still water, which the mesh's heights count from.</summary>
    public readonly float[] Level = new float[Capacity];

    public readonly WaterWaves[] Waves = new WaterWaves[Capacity];

    /// <summary>How much of its waves the wind raises, from 0 to 1.</summary>
    public readonly float[] Share = new float[Capacity];

    /// <summary>How the whole surface drifts, in metres a second on x and z, beside what its map says.</summary>
    public readonly Vector2[] Drift = new Vector2[Capacity];

    public readonly WaterLookValues[] Look = new WaterLookValues[Capacity];

    /// <summary>The small ripples' tilts (0.5 none) and the foam's painting, which repeat; none takes the renderer's own.</summary>
    public readonly TextureHandle[] NormalMap = new TextureHandle[Capacity];
    public readonly TextureHandle[] FoamMap = new TextureHandle[Capacity];

    /// <summary>
    /// A half-float picture of the water's velocity (red on x, green on z, metres a second), its foam (blue, 0 to 1) and its depth
    /// (alpha, metres, below 0 on dry ground); none is deep still water, as is what lies round a following grid's.
    /// </summary>
    public readonly TextureHandle[] Map = new TextureHandle[Capacity];

    /// <summary>
    /// What the map covers: the least x and z, then 1 over its size on both; for a ribbon the distance along its course and the share
    /// across it stand for x and z.
    /// </summary>
    public readonly Vector4[] MapPlace = new Vector4[Capacity];

    /// <summary>Adds a surface of still water with every field empty and returns its row, or -1 when there are <see cref="Capacity"/>.</summary>
    public int Add(WaterSurfaceType type, MeshHandle mesh, in Bounds box)
    {
        int row = Count;
        if (row == Capacity)
        {
            return -1;
        }

        Type[row] = type;
        Mesh[row] = mesh;
        Box[row] = box;
        Level[row] = 0;
        Waves[row] = new WaterWaves();
        Share[row] = 1;
        Drift[row] = Vector2.Zero;
        Look[row] = new WaterLookValues();
        NormalMap[row] = TextureHandle.None;
        FoamMap[row] = TextureHandle.None;
        Map[row] = TextureHandle.None;
        MapPlace[row] = Vector4.Zero;
        Count = row + 1;
        return row;
    }

    /// <summary>Takes the row out and moves the last into its place; returns the row that moved, or -1.</summary>
    public int Remove(int row)
    {
        int last = Count - 1;
        Count = last;
        if (row == last)
        {
            return -1;
        }

        Type[row] = Type[last];
        Mesh[row] = Mesh[last];
        Box[row] = Box[last];
        Level[row] = Level[last];
        Waves[row] = Waves[last];
        Share[row] = Share[last];
        Drift[row] = Drift[last];
        Look[row] = Look[last];
        NormalMap[row] = NormalMap[last];
        FoamMap[row] = FoamMap[last];
        Map[row] = Map[last];
        MapPlace[row] = MapPlace[last];
        return last;
    }

    /// <summary>Whether the row's numbers are all finite: the renderer leaves out a row that is not whole.</summary>
    public bool IsWhole(int row)
    {
        ReadOnlySpan<WaterWaves> waves = new ReadOnlySpan<WaterWaves>(in Waves[row]);
        ReadOnlySpan<float> waveNumbers = MemoryMarshal.Cast<WaterWaves, float>(waves);
        ReadOnlySpan<WaterLookValues> look = new ReadOnlySpan<WaterLookValues>(in Look[row]);
        ReadOnlySpan<float> lookNumbers = MemoryMarshal.Cast<WaterLookValues, float>(look);
        Bounds box = Box[row];
        Vector4 rest = new Vector4(Drift[row], Level[row], Share[row]);
        bool placed = Finite.Is(box.Min) && Finite.Is(box.Max) && Finite.Is(rest) && Finite.Is(MapPlace[row]);
        return placed && Finite.Is(waveNumbers) && Finite.Is(lookNumbers);
    }

    public void Clear()
    {
        Count = 0;
    }

    public void CopyFrom(WaterSurfaces other)
    {
        int count = other.Count;
        Array.Copy(other.Type, Type, count);
        Array.Copy(other.Mesh, Mesh, count);
        Array.Copy(other.Box, Box, count);
        Array.Copy(other.Level, Level, count);
        Array.Copy(other.Waves, Waves, count);
        Array.Copy(other.Share, Share, count);
        Array.Copy(other.Drift, Drift, count);
        Array.Copy(other.Look, Look, count);
        Array.Copy(other.NormalMap, NormalMap, count);
        Array.Copy(other.FoamMap, FoamMap, count);
        Array.Copy(other.Map, Map, count);
        Array.Copy(other.MapPlace, MapPlace, count);
        Count = count;
    }
}
