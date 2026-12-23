using System;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Scene;
using Straylight.Extensions.Foliage.Growing;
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
        Shadows = new Mesh?[file.Variants * PlantMesher.ShadowSteps];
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

    /// <summary>Metres from the ground to its top at a scale of 1.</summary>
    public float Height
    {
        get
        {
            return File.Height;
        }
    }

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

    /// <summary>What throws an individual's shadow at each step of <see cref="PlantMesher.ShadowSteps"/>, one individual after another; null where it throws none, and after the first step of a plant that keeps its leaves.</summary>
    internal Mesh?[] Shadows { get; }

    /// <summary>How many of its leaves fall in a season that drops all, from 0 to 1, as its material says.</summary>
    internal float Falls;

    /// <summary>What a felled individual leaves; null for a plant that leaves nothing.</summary>
    public Mesh?[] Stumps { get; }

    /// <summary>What a stump is drawn with.</summary>
    public Material[] StumpMaterials { get; internal set; } = Array.Empty<Material>();

    /// <summary>What throws an individual's shadow in a season that has dropped so much of the leaves, from 0 to 1; null for a plant that throws none.</summary>
    public Mesh? GetShadow(int variant, float leafFall)
    {
        int step = (int)MathF.Round(Math.Clamp(leafFall * Falls, 0, 1) * (PlantMesher.ShadowSteps - 1));
        return Shadows[variant * PlantMesher.ShadowSteps + step];
    }

    public void Dispose()
    {
        for (int i = 0; i < Meshes.Length; i++)
        {
            Meshes[i]?.Dispose();
            Stumps[i]?.Dispose();
        }

        for (int i = 0; i < Shadows.Length; i++)
        {
            Shadows[i]?.Dispose();
        }
    }
}
