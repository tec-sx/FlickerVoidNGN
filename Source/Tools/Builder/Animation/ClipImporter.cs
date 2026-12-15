using System.Text.Json;

using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Compression;
using FlickerVoid.EngineLegacy.Animation.Serialization;
using FlickerVoid.EngineLegacy.Animation.Skeletons;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.Tools.Builder.Importing;
using FlickerVoid.Tools.Builder.Models;

using SharpGLTF.Schema2;

namespace FlickerVoid.Tools.Builder.Animation;

/// <summary>
/// Bakes a clip file (<c>Walk.slclip</c>) into <c>Walk.slclip.bin</c>: the take it names, sampled from its model at the rate the
/// take was made at, sized as the model's import settings say and compressed as the file says, with the clip file copied beside it
/// for the editor. Built again when the model or its settings change.
/// </summary>
public sealed class ClipImporter : IAssetImporter
{
    public string Name => "Clip";

    /// <summary>The importer's own version, raised when what it bakes changes.</summary>
    public const int OwnVersion = 7;

    /// <summary>Its own version with the built clip's format, so a change to it builds every clip again.</summary>
    public int Version => (OwnVersion * 100) + ClipBinary.Version;

    public IReadOnlyList<string> Extensions { get; } = [ContentFiles.Clip];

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

        string settingsPath = modelPath + ContentFiles.ModelSettings;
        context.AddDependency(settingsPath);
        ModelImportSettings settings = ModelImporter.ReadSettings(settingsPath);
        ModelRoot root = GltfImporter.Open(modelPath);
        RawClip raw = GltfImporter.ImportTake(root, take, settings.Scale);
        CompressionSettings? preset = ReadPreset(context, file, settings.Skeleton);
        ClipOptions options = file.ToOptions(preset);
        Clip clip = ClipCompressor.Compress(raw, options);
        string outputPath = context.SourcePath + ContentFiles.BuiltClipSuffix;
        string fullOutputPath = context.GetOutputPath(outputPath);
        using FileStream output = File.Create(fullOutputPath);
        ClipBinary.Write(clip, output);

        // The clip file itself goes beside it, as the editor reads and edits it there (its explorer lists the clips).
        string filePath = context.GetOutputPath(context.SourcePath);
        File.Copy(context.SourceFullPath, filePath, overwrite: true);
    }

    /// <summary>
    /// The preset file the clip names, or for a clip naming none the first preset file in the content (by path) that applies to
    /// it, with its masks' joints from the skeleton; null for one of the engine's presets.
    /// </summary>
    private static CompressionSettings? ReadPreset(AssetImportContext context, ClipFile file, string skeletonPath)
    {
        string? presetPath = null;
        if (file.Compression.EndsWith(ContentFiles.CompressionPreset, StringComparison.OrdinalIgnoreCase))
        {
            presetPath = file.Compression;
        }
        else if (file.Compression.Length == 0)
        {
            presetPath = FindApplying(context, file);
        }

        if (presetPath is null)
        {
            return null;
        }

        string fullPath = context.GetSourceFullPath(presetPath);
        context.AddDependency(fullPath);
        CompressionPresetFile preset = ReadJson(fullPath, AnimationJsonContext.Default.CompressionPresetFile);
        Skeleton? skeleton = ReadSkeleton(context, skeletonPath);
        string name = Path.GetFileNameWithoutExtension(presetPath);
        return preset.ToSettings(name, mask => skeleton?.FindMaskJoints(mask) ?? []);
    }

    private static string? FindApplying(AssetImportContext context, ClipFile file)
    {
        string root = context.GetSourceFullPath("");
        string[] presets = Directory.GetFiles(root, "*" + ContentFiles.CompressionPreset, SearchOption.AllDirectories);
        Array.Sort(presets, StringComparer.Ordinal);
        context.AddDependencyOnEvery(ContentFiles.CompressionPreset);
        foreach (string fullPath in presets)
        {
            CompressionPresetFile preset = ReadJson(fullPath, AnimationJsonContext.Default.CompressionPresetFile);
            if (preset.AppliesToClip(context.SourcePath, file.Tags))
            {
                string relative = Path.GetRelativePath(root, fullPath);
                return relative.Replace('\\', '/');
            }
        }

        return null;
    }

    private static Skeleton? ReadSkeleton(AssetImportContext context, string path)
    {
        if (path.Length == 0)
        {
            return null;
        }

        string fullPath = context.GetSourceFullPath(path);
        if (!File.Exists(fullPath))
        {
            return null;
        }

        context.AddDependency(fullPath);
        SkeletonFile skeleton = ReadJson(fullPath, AnimationJsonContext.Default.SkeletonFile);
        return Skeleton.FromFile(skeleton);
    }

    private static T ReadJson<T>(string fullPath, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type)
    {
        using FileStream input = File.OpenRead(fullPath);
        return JsonSerializer.Deserialize(input, type) ?? throw new InvalidDataException($"{fullPath} is empty.");
    }
}
