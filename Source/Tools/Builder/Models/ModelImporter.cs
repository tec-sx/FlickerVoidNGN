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
/// <c>Name.glb.fvimport</c> settings say when it has them.
/// </summary>
public sealed class ModelImporter : IAssetImporter
{
    public string Name => "Model";

    public int Version => 7;

    public IReadOnlyList<string> Extensions { get; } = [".glb", ".gltf"];

    public void Import(AssetImportContext context)
    {
        IReadOnlyList<string> files = GltfImporter.FindFiles(context.SourceFullPath);
        foreach (string file in files.Skip(1))
        {
            context.AddDependency(file);
        }

        ModelImportSettings settings = ReadSettings(context);
        ModelRoot root = GltfImporter.Open(context.SourceFullPath);
        ModelData model = GltfImporter.Import(root, settings);
        string outputPath = Path.ChangeExtension(context.SourcePath, ".fvmodel");
        string fullOutputPath = context.GetOutputPath(outputPath);
        using (FileStream output = File.Create(fullOutputPath))
        {
            ModelFile.Write(model, output);
        }

        Rig? imported = GltfImporter.ImportRig(root);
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

    /// <summary>The model's import settings, recorded as a dependency whether or not they exist, so adding them builds it again.</summary>
    private static ModelImportSettings ReadSettings(AssetImportContext context)
    {
        string fullPath = ModelImportSettings.GetPath(context.SourceFullPath);
        context.AddDependency(fullPath);
        if (!File.Exists(fullPath))
        {
            return new ModelImportSettings();
        }

        using FileStream stream = File.OpenRead(fullPath);
        ModelImportSettings? settings = JsonSerializer.Deserialize(stream, RenderingJsonContext.Default.ModelImportSettings);
        return settings ?? new ModelImportSettings();
    }
}
