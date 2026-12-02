using FlickerVoid.Engine.Animation.Clips;
using FlickerVoid.Tools.Builder.Animation;
using FlickerVoid.Tools.Builder.Tests.Models;

using SharpGLTF.Schema2;

namespace FlickerVoid.Tools.Builder.Tests.Animation;

/// <summary>
/// Builds an asset builder with the clip importer under test, over new temporary source and output folders that are deleted
/// when disposed, with models made by <see cref="GltfImporterTestsBuilder"/> and clip files in the source folder.
/// </summary>
internal sealed class ClipImporterTestsBuilder : IDisposable
{
    private readonly AssetBuilderTestsBuilder _files = new();

    /// <summary>Writes a binary .glb.</summary>
    public ClipImporterTestsBuilder WithModel(string path, Action<GltfImporterTestsBuilder> build)
    {
        GltfImporterTestsBuilder model = new();
        build(model);
        ModelRoot root = model.BuildModel();
        string fullPath = Path.Combine(_files.SourceDirectory, path);
        root.SaveGLB(fullPath);
        return this;
    }

    public ClipImporterTestsBuilder WithClip(string path, string json)
    {
        _files.WriteSource(path, json);
        return this;
    }

    public AssetBuilder Build() => new([new ClipImporter()]);

    public BuildReport BuildAll(AssetBuilder builder) => _files.BuildAll(builder);

    /// <summary>Reads the clip built from the clip file at <paramref name="path"/>.</summary>
    public Clip ReadClip(string path)
    {
        string builtPath = path + ClipBinary.BuiltSuffix;
        string fullPath = Path.Combine(_files.OutputDirectory, builtPath);
        using FileStream stream = File.OpenRead(fullPath);
        return ClipBinary.Read(stream);
    }

    public void Dispose()
    {
        _files.Dispose();
    }
}
