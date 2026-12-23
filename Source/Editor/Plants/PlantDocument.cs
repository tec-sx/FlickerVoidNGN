using System.Text.Json.Nodes;

using Straylight.Editor.Assets;
using Straylight.Editor.Assets.Moods;

namespace Straylight.Editor.Plants;

/// <summary>A plant's file being edited: it keeps only the numbers the file names, so the rest stay its habit's.</summary>
public sealed class PlantDocument : ContentDocument<JsonObject>
{
    public PlantDocument(UnsavedContent content, string path)
        : base(content, path, Read, Write)
    {
    }

    /// <summary>The file's fields, as edited.</summary>
    public JsonObject Plant
    {
        get { return Value; }
    }

    private static JsonObject Read(JsonObject file)
    {
        return file;
    }

    private static byte[] Write(JsonObject plant, string? schema)
    {
        return MoodDocument.Write(plant);
    }
}
