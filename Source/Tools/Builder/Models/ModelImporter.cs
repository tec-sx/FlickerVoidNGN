using FlickerVoid.Tools.Builder.Importing;
using FlickerVoid.Engine.Animation.Skeletons;
using FlickerVoid.Engine.Rendering.Meshes;

using SharpGLTF.Schema2;

namespace FlickerVoid.Tools.Builder.Models;

/// <summary>
/// Bakes a glTF model (.glb, or .gltf with the buffers and images it names) into <c>Name.fvmodel</c>, which the game loads
/// without parsing glTF or decoding images, and a skinned one's rig and takes into <c>Name.fvrig</c>.
/// </summary>
public sealed class ModelImporter : IAssetImporter
{
    public string Name => "Model";

    public int Version => 4;

    public IReadOnlyList<string> Extensions { get; } = [".glb", ".gltf"];

    public void Import(AssetImportContext context)
    {
        IReadOnlyList<string> files = GltfImporter.FindFiles(context.SourceFullPath);
        foreach (string file in files.Skip(1))
        {
            context.AddDependency(file);
        }

        ModelRoot root = ModelRoot.Load(context.SourceFullPath);
        ModelData model = GltfImporter.Import(root);
        string outputPath = Path.ChangeExtension(context.SourcePath, ".fvmodel");
        string fullOutputPath = context.GetOutputPath(outputPath);
        using (FileStream output = File.Create(fullOutputPath))
        {
            ModelFile.Write(model, output);
        }

        Rig? rig = GltfImporter.ImportRig(root);
        if (rig is null)
        {
            return;
        }

        string rigPath = Rig.GetPath(context.SourcePath);
        string fullRigPath = context.GetOutputPath(rigPath);
        using FileStream rigOutput = File.Create(fullRigPath);
        RigFile.Write(rig, rigOutput);
    }
}
