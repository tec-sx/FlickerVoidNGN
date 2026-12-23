using System;
using System.Numerics;

namespace Straylight.Extensions.Terrain.Ground;

/// <summary>What a ground's <c>.slterrain</c> file says: its size, the material it is drawn with and its layers.</summary>
public sealed class TerrainHead
{
    public const string Extension = ".slterrain";

    /// <summary>The most tiles a ground has a side.</summary>
    public const int MostTiles = 32;

    public const int MostLayers = 16;

    /// <summary>The material of a ground that names none.</summary>
    public const string DefaultMaterial = "Extensions/Terrain/Materials/Ground.slmat";

    /// <summary>Metres between two samples: 0.25, 0.5, 1 or 2.</summary>
    public float Cell = 0.5f;

    public int TilesX = 1;
    public int TilesZ = 1;
    public string Material = DefaultMaterial;

    private TerrainLayer[] _layers = Array.Empty<TerrainLayer>();
    private string[] _names = Array.Empty<string>();

    public TerrainHead()
    {
        SetLayers(new TerrainLayer[] { new TerrainLayer("Ground", default, new Vector3(0.3f)) });
    }

    /// <summary>One to sixteen; a layer's number is its place here and that of its painting in the material.</summary>
    public ReadOnlySpan<TerrainLayer> Layers
    {
        get
        {
            return _layers;
        }
    }

    public ReadOnlySpan<string> LayerNames
    {
        get
        {
            return _names;
        }
    }

    /// <summary>Whether a ground's samples may lie so far apart.</summary>
    public static bool IsCell(float cell)
    {
        return cell == 0.25f || cell == 0.5f || cell == 1 || cell == 2;
    }

    public void SetLayers(ReadOnlySpan<TerrainLayer> layers)
    {
        if (layers.Length < 1 || layers.Length > MostLayers)
        {
            throw new ArgumentException("A ground has 1 to 16 layers, not " + layers.Length + ".", nameof(layers));
        }

        string[] names = new string[layers.Length];
        for (int i = 0; i < names.Length; i++)
        {
            names[i] = layers[i].Name;
        }

        _names = names;
        _layers = layers.ToArray();
    }
}
