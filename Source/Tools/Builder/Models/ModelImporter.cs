using System.Text.Json;

using FlickerVoid.Tools.Builder.Importing;
using FlickerVoid.Engine.Animation.Skeletons;
using FlickerVoid.Engine.Rendering.Meshes;
using FlickerVoid.Engine.Rendering.Serialization;

using SharpGLTF.Schema2;

namespace FlickerVoid.Tools.Builder.Models;

/// <summary>
/// Bakes a glTF model (.glb, or .gltf with the buffers and images it names) into <c>Name.fvmodel</c>, which the game loads
/// without parsing glTF or decoding images, and a skinned one's rig, its skin's reach and takes into <c>Name.fvrig</c>, as its
/// <c>Name.glb.fvimport</c> settings say when it has them, with simplified levels of detail when they ask for them.
/// </summary>
public sealed class ModelImporter : IAssetImporter
{
    public string Name => "Model";

    public int Version => 10;

    public IReadOnlyList<string> Extensions { get; } = [".glb", ".gltf"];

    public void Import(AssetImportContext context)
    {
        IReadOnlyList<string> files = GltfImporter.FindFiles(context.SourceFullPath);
        foreach (string file in files.Skip(1))
        {
            context.AddDependency(file);
        }

        string settingsPath = ModelImportSettings.GetPath(context.SourceFullPath);
        context.AddDependency(settingsPath);
        ModelImportSettings settings = ReadSettings(settingsPath);
        ModelRoot root = GltfImporter.Open(context.SourceFullPath);
        ModelData baked = GltfImporter.Import(root, settings, context.Textures);
        ModelData model = AddSimplifiedLevels(baked, settings.Lods);
        string outputPath = Path.ChangeExtension(context.SourcePath, ".fvmodel");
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
        string rigPath = Rig.GetPath(context.SourcePath);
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

        HashSet<string> authored = [];
        foreach (MeshPart part in model.Parts)
        {
            if (MeshLods.ReadLevel(part.Nodes, out string name) > 0)
            {
                authored.Add(name);
            }
        }

        List<MeshPart> parts = [.. model.Parts];
        for (int level = 1; level <= lods.Count; level++)
        {
            foreach (MeshPart part in model.Parts)
            {
                int partLevel = MeshLods.ReadLevel(part.Nodes, out string name);
                if (partLevel == 0 && !authored.Contains(name))
                {
                    MeshPart simplified = MeshSimplifier.Simplify(part, lods[level - 1], level);
                    parts.Add(simplified);
                }
            }
        }

        return model with { Parts = parts };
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
