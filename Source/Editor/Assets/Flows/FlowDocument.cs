using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Straylight.Editor.Assets.Flows;

/// <summary>
/// A flow graph file being edited: the graph editor edits <see cref="File"/> in place, and <see cref="Hold"/> keeps it unsaved in the
/// content, one undo step in the file's history each time, until it is saved or discarded. Throws <see cref="InvalidDataException"/>
/// when the file isn't a JSON object.
/// </summary>
public sealed class FlowDocument
{
    private readonly UnsavedContent _content;

    public FlowDocument(UnsavedContent content, string path)
    {
        _content = content;
        Path = path;
        byte[] contents = content.Read(path);
        File = Read(contents, path);
    }

    public string Path { get; }

    /// <summary>The whole file as JSON: its <c>nodes</c>, <c>links</c> and anything else it holds.</summary>
    public JsonObject File { get; }

    /// <summary>The file's JSON object, comments and trailing commas allowed as the game's reader allows them.</summary>
    public static JsonObject Read(byte[] contents, string path)
    {
        JsonDocumentOptions options = new JsonDocumentOptions();
        options.CommentHandling = JsonCommentHandling.Skip;
        options.AllowTrailingCommas = true;
        JsonNode? root;
        try
        {
            root = JsonNode.Parse(contents, null, options);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException(path + " is not JSON: " + exception.Message, exception);
        }

        JsonObject? file = root as JsonObject;
        if (file is null)
        {
            throw new InvalidDataException(path + " holds no flow graph object.");
        }

        return file;
    }

    /// <summary>The file's text as written: indented JSON.</summary>
    public static string Write(JsonObject file)
    {
        JsonWriterOptions options = new JsonWriterOptions();
        options.Indented = true;
        using MemoryStream stream = new MemoryStream();
        using (Utf8JsonWriter writer = new Utf8JsonWriter(stream, options))
        {
            file.WriteTo(writer);
        }

        byte[] written = stream.ToArray();
        return Encoding.UTF8.GetString(written);
    }

    /// <summary>Keeps the graph as the file's unsaved contents.</summary>
    public void Hold()
    {
        string text = Write(File);
        byte[] contents = Encoding.UTF8.GetBytes(text);
        _content.Edit(Path, contents);
    }
}
