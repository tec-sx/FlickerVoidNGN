using System.Text.Json;

using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Serialization;
using FlickerVoid.EngineLegacy.Animation.Skeletons;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Rendering.Serialization;
using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.Tools.Builder.Models;

using SharpGLTF.Schema2;

namespace FlickerVoid.EditorLegacy.Assets.Clips;

/// <summary>Reads a clip file's source take as the builder does, before compression, sized as its model's import settings say.</summary>
public static class ClipSource
{
    /// <summary>The take, or null when the model or the take can't be read.</summary>
    public static RawClip? Read(IContentManager content, ClipFile file)
    {
        (string model, string? take) = file.SplitSource();
        if (model.Length == 0)
        {
            return null;
        }

        string modelPath = content.GetFullPath(model);
        if (!File.Exists(modelPath))
        {
            return null;
        }

        try
        {
            float scale = ReadScale(ModelImportSettings.GetPath(modelPath));
            ModelRoot root = GltfImporter.Open(modelPath);
            return GltfImporter.ImportTake(root, take, scale);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or JsonException or InvalidOperationException or SharpGLTF.Validation.ModelException)
        {
            return null;
        }
    }

    /// <summary>
    /// The joints each mask names on the skeleton the clip's model is posed on, as the builder gives a preset's masks their joints;
    /// none for every mask when the model names no skeleton or it can't be read.
    /// </summary>
    public static Func<string, IReadOnlyCollection<string>> ReadMasks(IContentManager content, ClipFile file)
    {
        (string model, _) = file.SplitSource();
        Skeleton? skeleton = null;
        if (model.Length > 0)
        {
            string modelPath = content.GetFullPath(model);
            ModelImportSettings? settings = ReadSettings(ModelImportSettings.GetPath(modelPath));
            skeleton = ReadSkeleton(content, settings?.Skeleton ?? "");
        }

        if (skeleton is null)
        {
            return static _ => [];
        }

        return skeleton.FindMaskJoints;
    }

    private static Skeleton? ReadSkeleton(IContentManager content, string path)
    {
        if (path.Length == 0)
        {
            return null;
        }

        string fullPath = content.GetFullPath(path);
        if (!File.Exists(fullPath))
        {
            return null;
        }

        try
        {
            using FileStream stream = File.OpenRead(fullPath);
            SkeletonFile? file = JsonSerializer.Deserialize(stream, AnimationJsonContext.Default.SkeletonFile);
            return file is null ? null : Skeleton.FromFile(file);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or JsonException)
        {
            return null;
        }
    }

    private static float ReadScale(string settingsPath)
    {
        ModelImportSettings? settings = ReadSettings(settingsPath);
        return settings?.Scale ?? 1;
    }

    /// <summary>The model's import settings; null when it has none or they can't be read, so its defaults stand.</summary>
    private static ModelImportSettings? ReadSettings(string settingsPath)
    {
        if (!File.Exists(settingsPath))
        {
            return null;
        }

        try
        {
            using FileStream stream = File.OpenRead(settingsPath);
            return JsonSerializer.Deserialize(stream, RenderingJsonContext.Default.ModelImportSettings);
        }
        catch (Exception exception) when (exception is IOException or JsonException)
        {
            return null;
        }
    }
}
