using System.Text.Json;

using FlickerVoid.Engine.Animation.Clips;
using FlickerVoid.Engine.Rendering.Meshes;
using FlickerVoid.Engine.Rendering.Serialization;
using FlickerVoid.Engine.Runtime.Content;
using FlickerVoid.Tools.Builder.Models;

using SharpGLTF.Schema2;

namespace FlickerVoid.Editor.Assets.Clips;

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
        catch (Exception exception) when (exception is IOException or InvalidDataException or JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    private static float ReadScale(string settingsPath)
    {
        if (!File.Exists(settingsPath))
        {
            return 1;
        }

        using FileStream stream = File.OpenRead(settingsPath);
        ModelImportSettings? settings = JsonSerializer.Deserialize(stream, RenderingJsonContext.Default.ModelImportSettings);
        return settings?.Scale ?? 1;
    }
}
