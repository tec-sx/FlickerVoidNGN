using System;
using System.Numerics;
using Straylight.Framework.Rules;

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

    /// <summary>Gives it the layers of <see cref="DefaultMaterial"/>, in its paintings' order, each with its painting's mean colour.</summary>
    public void SetDefaultLayers(TagRegistry tags)
    {
        TerrainLayer[] layers = new TerrainLayer[6];
        layers[0] = MakeLayer(tags, "Grass", "Surface.Grass", new Vector3(0.171f, 0.205f, 0.05f));
        layers[0].Autumn = new Vector3(0.235f, 0.17f, 0.052f);
        layers[0].Winter = new Vector3(0.215f, 0.178f, 0.112f);
        layers[1] = MakeLayer(tags, "Dirt", "Surface.Dirt", new Vector3(0.183f, 0.126f, 0.073f));
        layers[2] = MakeLayer(tags, "Rock", "Surface.Stone", new Vector3(0.178f, 0.161f, 0.141f));
        layers[3] = MakeLayer(tags, "Sand", "Surface.Sand", new Vector3(0.524f, 0.386f, 0.216f));
        layers[4] = MakeLayer(tags, "Snow", "Surface.Snow", new Vector3(0.762f, 0.789f, 0.844f));
        layers[5] = MakeLayer(tags, "Cobble", "Surface.Stone", new Vector3(0.238f, 0.203f, 0.164f));
        SetLayers(layers);
    }

    /// <summary>The head as its file has it.</summary>
    public byte[] ToFile(TagRegistry tags)
    {
        return TerrainFiles.WriteHead(this, tags);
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

    // The surface is left empty in a game that has no such tag.
    private static TerrainLayer MakeLayer(TagRegistry tags, string name, string surface, Vector3 color)
    {
        Tag tag;
        tags.TryGet(surface, out tag);
        return new TerrainLayer(name, tag, color);
    }
}
