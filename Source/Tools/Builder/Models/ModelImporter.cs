using System.Text.Json;

using FlickerVoid.Tools.Builder.Importing;
using FlickerVoid.EngineLegacy.Animation.Skeletons;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Rendering.Serialization;

using SharpGLTF.Schema2;

namespace FlickerVoid.Tools.Builder.Models;

/// <summary>
/// Bakes a glTF model (.glb, or .gltf with the buffers and images it names) into <c>Name.slmodel</c>, which the game loads
/// without parsing glTF or decoding images, and a skinned one's rig, its skin's reach and takes into <c>Name.slrig</c>, as its
/// <c>Name.glb.slimport</c> settings say when it has them, with simplified levels of detail when they ask for them.
/// </summary>
public sealed class ModelImporter : IAssetImporter
{
    public string Name => "Model";

    /// <summary>The importer's own version, raised when what it bakes changes.</summary>
    public const int OwnVersion = 11;

    /// <summary>Its own version with the model's and rig's formats, so a change to either builds every model again.</summary>
    public int Version => (OwnVersion * 10000) + (ModelFile.Version * 100) + RigFile.Version;

    public IReadOnlyList<string> Extensions { get; } = [".glb", ".gltf"];

    public void Import(AssetImportContext context)
    {
        IReadOnlyList<string> files = GltfImporter.FindFiles(context.SourceFullPath);
        foreach (string file in files.Skip(1))
        {
            context.AddDependency(file);
        }

        string settingsPath = context.SourceFullPath + ContentFiles.ModelSettings;
        context.AddDependency(settingsPath);
        ModelImportSettings settings = ReadSettings(settingsPath);
        ModelRoot root = GltfImporter.Open(context.SourceFullPath);
        ModelData baked = GltfImporter.Import(root, settings, context.Textures);
        ModelData model = AddSimplifiedLevels(baked, settings.Lods);
        string outputPath = Path.ChangeExtension(context.SourcePath, ContentFiles.Model);
        string fullOutputPath = context.GetOutputPath(outputPath);
        using (FileStream output = File.Create(fullOutputPath))
        {
            ModelFile.Write(model, output);
        }

        Rig? imported = GltfImporter.ImportRig(root, settings: settings);
        if (imported is null)
        {
            return;
        }

        float[] radii = RigRadii.Measure(imported, model);
        Rig rig = imported.WithRadii(radii);
        string rigPath = Path.ChangeExtension(context.SourcePath, ContentFiles.Rig);
        string fullRigPath = context.GetOutputPath(rigPath);
        using FileStream rigOutput = File.Create(fullRigPath);
        RigFile.Write(rig, rigOutput);
    }

    /// <summary>A simplified copy of each part without levels of its own for each share kept, after the parts.</summary>
    internal static ModelData AddSimplifiedLevels(ModelData model, IReadOnlyList<float> lods)
    {
        if (lods.Count == 0)
        {
            return model;
        }

        List<MeshPart> sources = NameUnnamed(model.Parts);
        HashSet<string> authored = [];
        foreach (MeshPart part in sources)
        {
            if (MeshLods.ReadLevel(part.Nodes, out string name) > 0)
            {
                authored.Add(name);
            }
        }

        List<MeshPart> parts = [.. sources];
        for (int level = 1; level <= lods.Count; level++)
        {
            foreach (MeshPart part in sources)
            {
                int partLevel = MeshLods.ReadLevel(part.Nodes, out string name);
                if (partLevel == 0 && !authored.Contains(name))
                {
                    MeshPart simplified = Simplify(part, lods[level - 1], level);
                    parts.Add(simplified);
                }
            }
        }

        return model with { Parts = parts };
    }

    /// <summary>The part simplified, or a build failure that says how to build meshoptimizer when its library is missing.</summary>
    private static MeshPart Simplify(MeshPart part, float keep, int level)
    {
        try
        {
            return MeshSimplifier.Simplify(part, keep, level);
        }
        catch (DllNotFoundException exception)
        {
            throw new InvalidDataException("The model's levels of detail need meshoptimizer, which isn't built: run Source/Native/MeshOptimizer/build.ps1 or build.sh in the engine.", exception);
        }
    }

    /// <summary>The parts, each whose node has no name named <c>Part</c> and its place, so its simplified levels take its place and no other's.</summary>
    private static List<MeshPart> NameUnnamed(IReadOnlyList<MeshPart> parts)
    {
        List<MeshPart> named = new(parts.Count);
        for (int index = 0; index < parts.Count; index++)
        {
            MeshPart part = parts[index];
            if (part.Nodes.Count == 0 || part.Nodes[0].Length == 0)
            {
                List<string> nodes = [.. part.Nodes];
                string name = $"Part{index}";
                if (nodes.Count == 0)
                {
                    nodes.Add(name);
                }
                else
                {
                    nodes[0] = name;
                }

                part = part with { Nodes = nodes };
            }

            named.Add(part);
        }

        return named;
    }

    /// <summary>
    /// The import settings in the file, the defaults when there is none; importers record the file as a dependency whether or not
    /// it exists, so adding it builds them again.
    /// </summary>
    internal static ModelImportSettings ReadSettings(string fullPath)
    {
        if (!File.Exists(fullPath))
        {
            return new ModelImportSettings();
        }

        using FileStream stream = File.OpenRead(fullPath);
        ModelImportSettings? settings = JsonSerializer.Deserialize(stream, RenderingJsonContext.Default.ModelImportSettings);
        return settings ?? new ModelImportSettings();
    }
}
