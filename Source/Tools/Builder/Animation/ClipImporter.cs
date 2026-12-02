using System.Text.Json;

using FlickerVoid.Engine.Animation.Clips;
using FlickerVoid.Engine.Animation.Compression;
using FlickerVoid.Engine.Animation.Serialization;
using FlickerVoid.Tools.Builder.Importing;
using FlickerVoid.Tools.Builder.Models;

using SharpGLTF.Schema2;

namespace FlickerVoid.Tools.Builder.Animation;

/// <summary>
/// Bakes a clip file (<c>Walk.fvclip</c>) into <c>Walk.fvclip.bin</c>: the take it names, sampled from its model at the rate the
/// take was made at and compressed as the file says. Built again when the model changes.
/// </summary>
public sealed class ClipImporter : IAssetImporter
{
    public string Name => "Clip";

    public int Version => 1;

    public IReadOnlyList<string> Extensions { get; } = [ClipFile.Extension];

    public void Import(AssetImportContext context)
    {
        ClipFile file;
        using (FileStream input = File.OpenRead(context.SourceFullPath))
        {
            file = JsonSerializer.Deserialize(input, AnimationJsonContext.Default.ClipFile)
                ?? throw new InvalidDataException("The clip file is empty.");
        }

        (string model, string? take) = file.SplitSource();
        if (model.Length == 0)
        {
            throw new InvalidDataException("The clip names no source model.");
        }

        string modelPath = context.GetSourceFullPath(model);
        IReadOnlyList<string> files = GltfImporter.FindFiles(modelPath);
        foreach (string source in files)
        {
            context.AddDependency(source);
        }

        ModelRoot root = GltfImporter.Open(modelPath);
        RawClip raw = GltfImporter.ImportTake(root, take);
        ClipOptions options = file.ToOptions();
        Clip clip = ClipCompressor.Compress(raw, options);
        string outputPath = context.SourcePath + ClipBinary.BuiltSuffix;
        string fullOutputPath = context.GetOutputPath(outputPath);
        using FileStream output = File.Create(fullOutputPath);
        ClipBinary.Write(clip, output);
    }
}
