using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Graphics;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Foliage.Growing;
using Straylight.Extensions.Foliage.Painting;

namespace Straylight.Extensions.Foliage.Plants;

/// <summary>
/// Reads each <c>.slfoliage</c> once and grows its individuals; one that can't be read is told once and is a round tree. A changed file is
/// let go and grown again when it is next asked for. The painted pictures are made at their first use and shared by every plant of the
/// same stroke.
/// </summary>
public sealed class PlantLibrary : IDisposable
{
    private static readonly JsonDocumentOptions Options = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    private readonly GraphicsManager _graphics;
    private readonly ResourceManager _resources;
    private readonly LogCategory _log;
    private readonly Dictionary<string, Plant> _plants = new Dictionary<string, Plant>(ResourcePath.Comparer);
    private readonly Dictionary<string, Material> _materials = new Dictionary<string, Material>(ResourcePath.Comparer);
    private readonly Dictionary<int, Texture> _pictures = new Dictionary<int, Texture>();
    private readonly HashSet<string> _told = new HashSet<string>(StringComparer.Ordinal);
    private readonly List<string> _problems = new List<string>();
    private readonly PlantSkeleton _skeleton = new PlantSkeleton();
    private readonly PlantMesh _mesh = new PlantMesh();
    private int _version;

    public PlantLibrary(GraphicsManager graphics, ResourceManager resources, LogCategory log)
    {
        _graphics = graphics;
        _resources = resources;
        _log = log;
        _resources.Changed += HandleChanged;
    }

    /// <summary>Counts the changes to plant files, so what stands by one is stood again.</summary>
    public int Version
    {
        get
        {
            return _version;
        }
    }

    public Plant Find(string path)
    {
        Plant? plant;
        if (!_plants.TryGetValue(path, out plant))
        {
            PlantFile file = Read(path);
            plant = Grow(path, file);
            _plants[path] = plant;
        }

        return plant;
    }

    /// <summary>Grows a plant from its numbers, for whoever holds them without a file.</summary>
    internal Plant Grow(string name, PlantFile file)
    {
        Plant plant = new Plant(name, file);
        PlantLook look = new PlantLook();
        StrokeType stroke = file.Leaves.Stroke;
        int seed = file.Leaves.PaintSeed;
        if (file.IsTuft)
        {
            stroke = file.Tuft.Stroke;
            seed = file.Tuft.PaintSeed;
            look.Blossom = FindPicture(stroke, true, seed).Handle;
        }
        else
        {
            look.Bark = FindBark().Handle;
            look.Blossom = FindPicture(StrokeType.Petal, false, seed).Handle;
            plant.Bark = FindMaterial(file.BarkMaterial);
        }

        look.Leaf = FindPicture(stroke, false, seed).Handle;
        if (file.Leaves.Texture.Length > 0)
        {
            Texture painted = _resources.Load<Texture>(file.Leaves.Texture);
            look.Leaf = painted.Handle;
        }

        for (int variant = 0; variant < file.Variants; variant++)
        {
            string title = name + " " + variant;
            if (file.IsTuft)
            {
                float reach = TuftBuilder.Build(file, variant, in look, _mesh);
                plant.Radius = MathF.Max(plant.Radius, reach);
            }
            else
            {
                PlantGrower.Grow(file, variant, _skeleton);
                PlantMesher.Build(file, _skeleton, in look, _mesh);
                plant.Radius = MathF.Max(plant.Radius, MeasureReach(_mesh));
            }

            plant.Meshes[variant] = _mesh.Upload(_graphics.Meshes, title);
            plant.Materials[variant] = MakeMaterials(file, _mesh);
            if (file.CastsShadows && !file.IsTuft)
            {
                PlantMesher.BuildShadow(file, _skeleton, _mesh);
                plant.Shadows[variant] = _mesh.Upload(_graphics.Meshes, title + " shadow");
            }

            if (file.Stump > 0 && !file.IsTuft)
            {
                PlantMesher.BuildStump(file, _skeleton, in look, _mesh);
                plant.Stumps[variant] = _mesh.Upload(_graphics.Meshes, title + " stump");
            }
        }

        plant.Sway = file.MakeSway(plant.Radius);
        return plant;
    }

    public void Dispose()
    {
        _resources.Changed -= HandleChanged;
        DropPlants();
        foreach (KeyValuePair<int, Texture> picture in _pictures)
        {
            picture.Value.Dispose();
        }

        _pictures.Clear();
    }

    private static float MeasureReach(PlantMesh mesh)
    {
        float reach = 0;
        ReadOnlySpan<Vector3> positions = mesh.Positions;
        for (int i = 0; i < positions.Length; i++)
        {
            reach = MathF.Max(reach, positions[i].X * positions[i].X + positions[i].Z * positions[i].Z);
        }

        return MathF.Sqrt(reach);
    }

    private Material[] MakeMaterials(PlantFile file, PlantMesh mesh)
    {
        ReadOnlySpan<int> looks = mesh.Looks;
        Material[] materials = new Material[looks.Length];
        for (int i = 0; i < looks.Length; i++)
        {
            string path = file.LeafMaterial;
            if (looks[i] == PlantMesh.Bark)
            {
                path = file.BarkMaterial;
            }

            materials[i] = FindMaterial(path);
        }

        return materials;
    }

    private Material FindMaterial(string path)
    {
        Material? material;
        if (!_materials.TryGetValue(path, out material))
        {
            material = _resources.Load<Material>(path);
            _materials[path] = material;
        }

        return material;
    }

    private Texture FindPicture(StrokeType stroke, bool heads, int seed)
    {
        int key = ((int)stroke + 1) * 1024 + seed;
        if (heads)
        {
            key += 16384;
        }

        Texture? picture;
        if (!_pictures.TryGetValue(key, out picture))
        {
            byte[] texels = new byte[PlantPainter.CountBytes(PlantPainter.AtlasSize)];
            PlantPainter.PaintAtlas(stroke, heads, seed, texels);
            picture = Upload("Foliage/" + stroke + " " + key, PlantPainter.AtlasSize, texels);
            _pictures[key] = picture;
        }

        return picture;
    }

    private Texture FindBark()
    {
        Texture? picture;
        if (!_pictures.TryGetValue(0, out picture))
        {
            byte[] texels = new byte[PlantPainter.CountBytes(PlantPainter.BarkSize)];
            PlantPainter.PaintBark(1, texels);
            picture = Upload("Foliage/Bark", PlantPainter.BarkSize, texels);
            _pictures[0] = picture;
        }

        return picture;
    }

    private Texture Upload(string name, int size, byte[] texels)
    {
        TextureDescription description = new TextureDescription(size, size, PixelFormat.Rgba8UNorm, TextureUsage.ShaderRead, TextureDescription.CountMipLevels(size, size));
        description.Name = name;
        GpuTexture contents = _graphics.Device.CreateTexture(in description, texels);
        return _graphics.Textures.Add(name, contents);
    }

    private PlantFile Read(string path)
    {
        if (!_resources.Exists(path))
        {
            Tell(path + " can't be found, so a round tree stands for it.");
            return PlantHabits.Make(PlantHabitType.Round);
        }

        try
        {
            using Stream stream = _resources.Open(path);
            using JsonDocument document = JsonDocument.Parse(stream, Options);
            _problems.Clear();
            PlantFile file = PlantFileReader.Read(document.RootElement, path, _problems);
            for (int i = 0; i < _problems.Count; i++)
            {
                Tell(_problems[i]);
            }

            return file;
        }
        catch (Exception exception) when (exception is JsonException || exception is IOException)
        {
            Tell(path + " can't be read, so a round tree stands for it: " + exception.Message);
            return PlantHabits.Make(PlantHabitType.Round);
        }
    }

    private void Tell(string text)
    {
        if (_told.Add(text))
        {
            _log.Write(LogLevel.Warning, text);
        }
    }

    private void DropPlants()
    {
        foreach (KeyValuePair<string, Plant> plant in _plants)
        {
            plant.Value.Dispose();
        }

        _plants.Clear();
    }

    private void HandleChanged(string path)
    {
        if (!path.EndsWith(PlantFile.Extension, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        DropPlants();
        _told.Clear();
        _version++;
    }
}
