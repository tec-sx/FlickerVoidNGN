using System;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Scene;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Foliage.Plants;

/// <summary>A plant ready to stand in a scene: its individuals' meshes, the solids that throw their shadows, its stumps and what they are drawn with.</summary>
public sealed class Plant : IDisposable
{
    internal readonly string Path;
    internal readonly PlantFile File;

    internal Plant(string path, PlantFile file)
    {
        Path = path;
        File = file;
        Meshes = new Mesh[file.Variants];
        Materials = new Material[file.Variants][];
        Shadows = new Mesh?[file.Variants];
        Stumps = new Mesh?[file.Variants];
    }

    /// <summary>Its number in the library, by which its batches are told apart.</summary>
    internal int Number;

    /// <summary>What a game asks for it by; none when its file names none.</summary>
    public Tag Species { get; internal set; }

    /// <summary>How the copies move in the wind.</summary>
    public SwayProfile Sway;

    /// <summary>How far the widest individual reaches from its middle, at a scale of 1.</summary>
    public float Radius { get; internal set; }

    /// <summary>What a copy's size on screen is multiplied by before its level of detail is picked.</summary>
    public float Detail
    {
        get
        {
            return File.Detail;
        }
    }

    /// <summary>One mesh an individual, and a material for each part of it.</summary>
    public Mesh[] Meshes { get; }

    public Material[][] Materials { get; }

    /// <summary>What throws an individual's shadow; null for one that throws none.</summary>
    public Mesh?[] Shadows { get; }

    /// <summary>What a felled individual leaves; null for a plant that leaves nothing.</summary>
    public Mesh?[] Stumps { get; }

    /// <summary>What a stump is drawn with.</summary>
    public Material[] StumpMaterials { get; internal set; } = Array.Empty<Material>();

    public void Dispose()
    {
        for (int i = 0; i < Meshes.Length; i++)
        {
            Meshes[i]?.Dispose();
            Shadows[i]?.Dispose();
            Stumps[i]?.Dispose();
        }
    }
}
