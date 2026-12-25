using System;
using System.Collections.Generic;
using System.Globalization;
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
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Foliage.Plants;

/// <summary>
/// Reads each <c>.slfoliage</c> once and grows its individuals; one that can't be read is told once and is a round tree. A changed file is
/// let go and grown again when it is next asked for. The painted pictures are made at their first use and shared by every plant of the
/// same stroke.
/// </summary>
public sealed class PlantLibrary : IDisposable
{
    /// <summary>The finest level of a plant that many copies are drawn of has no more triangles.</summary>
    private const int MostTriangles = 6000;

    /// <summary>The Leaf master's number for how much of the leaves the season drops.</summary>
    private const string FallsParameter = "falls";

    private static readonly string[] StrokeNames = Enum.GetNames<StrokeType>();

    private readonly GraphicsManager? _graphics;
    private readonly TagRegistry _tags;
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
    private int _grown;

    /// <summary>Without graphics its plants have numbers and no meshes.</summary>
    public PlantLibrary(GraphicsManager? graphics, ResourceManager resources, TagRegistry tags, LogCategory log)
    {
        _graphics = graphics;
        _resources = resources;
        _tags = tags;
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
            _grown++;
            plant.Number = _grown;
            _plants[path] = plant;
        }

        return plant;
    }

    /// <summary>Grows a plant from a file's text that is in no library, for an editor of it, which disposes of it; what is wrong in the text is told.</summary>
    public Plant Grow(string name, string text, List<string> problems)
    {
        using JsonDocument document = JsonDocument.Parse(text, JsonFiles.DocumentOptions);
        PlantFile file = PlantFileReader.Read(document.RootElement, name, problems);

        // Several editors may show a plant of one name at once, and a mesh's name is its own.
        _grown++;
        string numbered = name + " " + _grown.ToString(CultureInfo.InvariantCulture);
        return Grow(numbered, file);
    }

    /// <summary>Grows a plant from its numbers, for whoever holds them without a file.</summary>
    internal Plant Grow(string name, PlantFile file)
    {
        Plant plant = new Plant(name, file);
        if (_graphics is not null && file.CastsShadows && file.Leaves.Clumps > 0)
        {
            plant.Falls = _graphics.Materials.GetNumber(FindMaterial(file.LeafMaterial, PlantHabits.LeafMaterial), FallsParameter);
        }

        if (file.Species.Length > 0)
        {
            plant.Species = _tags.Declare(file.Species);
        }

        PlantLook look = new PlantLook();
        if (_graphics is not null)
        {
            look = MakeLook(plant);
        }

        for (int variant = 0; variant < file.Variants; variant++)
        {
            string title = name + " " + variant.ToString(CultureInfo.InvariantCulture);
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

            if (_graphics is null)
            {
                continue;
            }

            plant.Meshes[variant] = _mesh.Upload(_graphics.Meshes, title);
            plant.Materials[variant] = MakeMaterials(file, _mesh);
            if (file.CastsShadows && !file.IsTuft)
            {
                AddShadows(plant, variant, title);
            }

            if (file.Stump > 0 && !file.IsTuft)
            {
                PlantMesher.BuildStump(file, _skeleton, in look, _mesh);
                plant.Stumps[variant] = _mesh.Upload(_graphics.Meshes, title + " stump");
            }
        }

        plant.Sway = file.MakeSway();
        return plant;
    }

    /// <summary>Tells what is wrong in a plant's file, and what it names that is not there.</summary>
    internal static void Check(ResourceManager resources, string path, List<string> problems)
    {
        PlantFile file;
        try
        {
            file = Parse(resources, path, problems);
        }
        catch (Exception exception) when (exception is JsonException || exception is IOException)
        {
            problems.Add(path + " can't be read: " + exception.Message);
            return;
        }

        CheckNamed(resources, path, file.LeafMaterial, problems);
        if (!file.IsTuft)
        {
            CheckNamed(resources, path, file.BarkMaterial, problems);
            PlantSkeleton skeleton = new PlantSkeleton();
            PlantMesh mesh = new PlantMesh();
            PlantGrower.Grow(file, 0, skeleton);
            PlantMesher.Build(file, skeleton, default, mesh);
            int triangles = mesh.CountTriangles(0);
            if (triangles > MostTriangles)
            {
                problems.Add(path + " grows " + triangles.ToString(CultureInfo.InvariantCulture) + " triangles, too fine for many copies: lower its sections, sides or clumps.");
            }
        }

        if (file.Leaves.Texture.Length > 0)
        {
            CheckNamed(resources, path, file.Leaves.Texture, problems);
        }
    }

    // One mesh for a plant that keeps its leaves, else one for each step they fall in.
    private void AddShadows(Plant plant, int variant, string title)
    {
        int steps = 1;
        if (plant.Falls > 0)
        {
            steps = PlantMesher.ShadowSteps;
        }

        for (int step = 0; step < steps; step++)
        {
            PlantMesher.BuildShadow(plant.File, _skeleton, step, _mesh);
            plant.Shadows[variant * PlantMesher.ShadowSteps + step] = _mesh.Upload(_graphics!.Meshes, title + " shadow " + step.ToString(CultureInfo.InvariantCulture));
        }
    }

    private static void CheckNamed(ResourceManager resources, string path, string named, List<string> problems)
    {
        if (!resources.Exists(named))
        {
            problems.Add(path + " names " + named + ", which can't be found.");
        }
    }

    private PlantLook MakeLook(Plant plant)
    {
        PlantFile file = plant.File;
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
            plant.StumpMaterials = new Material[] { FindMaterial(file.BarkMaterial, PlantHabits.BarkMaterial) };
        }

        look.Leaf = FindPicture(stroke, false, seed).Handle;
        string leaves = file.Leaves.Texture;
        if (leaves.Length > 0 && _resources.Exists(leaves))
        {
            Texture painted = _resources.Load<Texture>(leaves);
            look.Leaf = painted.Handle;
        }
        else if (leaves.Length > 0)
        {
            Tell(leaves + ", the picture of a plant's leaves, can't be found, so painted strokes stand for it.");
        }

        return look;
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
            if (looks[i] == PlantMesh.Bark)
            {
                materials[i] = FindMaterial(file.BarkMaterial, PlantHabits.BarkMaterial);
            }
            else
            {
                materials[i] = FindMaterial(file.LeafMaterial, PlantHabits.LeafMaterial);
            }
        }

        return materials;
    }

    // A plant whose own material is gone, such as one renamed, still stands, with the extension's own on it.
    private Material FindMaterial(string path, string fallback)
    {
        Material? material;
        if (_materials.TryGetValue(path, out material))
        {
            return material;
        }

        if (_resources.Exists(path))
        {
            material = _resources.Load<Material>(path);
            _materials[path] = material;
            return material;
        }

        Tell(path + ", a plant's material, can't be found, so " + fallback + " stands for it.");
        return _resources.Load<Material>(fallback);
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
            picture = Upload("Foliage/" + StrokeNames[(int)stroke] + " " + key.ToString(CultureInfo.InvariantCulture), PlantPainter.AtlasSize, texels);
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
        GpuTexture contents = _graphics!.Device.CreateTexture(in description, texels);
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
            _problems.Clear();
            PlantFile file = Parse(_resources, path, _problems);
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

    private static PlantFile Parse(ResourceManager resources, string path, List<string> problems)
    {
        using Stream stream = resources.Open(path);
        using JsonDocument document = JsonDocument.Parse(stream, JsonFiles.DocumentOptions);
        return PlantFileReader.Read(document.RootElement, path, problems);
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

        Plant? plant;
        if (_plants.Remove(path, out plant))
        {
            plant.Dispose();
        }

        _told.Clear();
        _version++;
    }
}
