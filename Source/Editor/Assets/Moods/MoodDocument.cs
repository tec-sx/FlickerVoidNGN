using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Straylight.Editor.Assets.Moods;

/// <summary>
/// A lighting mood file being edited: the View tab edits <see cref="Mood"/>, the file's values by name, in place, and
/// <see cref="ContentDocument{T}.Hold"/> keeps them unsaved in the content until they are saved or discarded. It writes only the
/// values the file named and the ones edited since, so what lies under the mood (the environment, the lens) still shows through the rest.
/// </summary>
public sealed class MoodDocument : ContentDocument<JsonObject>
{
    private static readonly JsonWriterOptions WriterOptions = MakeWriterOptions();

    public MoodDocument(UnsavedContent content, string path)
        : base(content, path, Read, Write)
    {
    }

    /// <summary>The file's values by their names, as edited.</summary>
    public JsonObject Mood
    {
        get { return Value; }
    }

    /// <summary>The mood's values written as a mood file.</summary>
    public static byte[] Write(JsonObject mood)
    {
        using MemoryStream stream = new MemoryStream();
        using (Utf8JsonWriter writer = new Utf8JsonWriter(stream, WriterOptions))
        {
            mood.WriteTo(writer);
        }

        return stream.ToArray();
    }

    private static JsonWriterOptions MakeWriterOptions()
    {
        JsonWriterOptions options = new JsonWriterOptions();
        options.Indented = true;
        return options;
    }

    private static JsonObject Read(JsonObject file)
    {
        return file;
    }

    // The file's own object keeps its schema where it was.
    private static byte[] Write(JsonObject mood, string? schema)
    {
        return Write(mood);
    }
}
