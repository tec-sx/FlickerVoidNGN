using System.Text.Json;
using System.Text.Json.Nodes;

using Straylight.Engine.Services.Resources;

namespace Straylight.Editor.Assets;

/// <summary>
/// A content file being edited as an object: read from the file's current contents, unsaved edits included, into an object nothing
/// else holds and edited in place, then kept unsaved by <see cref="Hold"/> until it is saved or discarded. Each hold is one undo step
/// in the file's history and a change every load of the file sees, as after a change on disk.
/// </summary>
public abstract class ContentDocument<T>
    where T : class
{
    private readonly UnsavedContent _content;
    private readonly Func<JsonObject, T> _read;
    private readonly Func<T, string?, byte[]> _write;
    private readonly string? _schema;

    /// <summary>
    /// Reads the file's JSON into an object with <paramref name="read"/>, and writes the object back with <paramref name="write"/>,
    /// given the schema the file names; throws <see cref="InvalidDataException"/> when the file can't be read.
    /// </summary>
    protected ContentDocument(UnsavedContent content, string path, Func<JsonObject, T> read, Func<T, string?, byte[]> write)
    {
        _content = content;
        _read = read;
        _write = write;
        Path = path;
        byte[] contents = content.Read(path);
        Value = Read(contents, out _schema);
    }

    public string Path { get; }

    /// <summary>The file's contents as edited.</summary>
    protected T Value { get; }

    /// <summary>Keeps the object as the file's unsaved contents.</summary>
    public void Hold()
    {
        byte[] contents = _write(Value, _schema);
        _content.Edit(Path, contents, Rewrite);
    }

    private byte[] Rewrite(byte[] contents)
    {
        string? schema;
        T value = Read(contents, out schema);
        return _write(value, schema);
    }

    private T Read(byte[] contents, out string? schema)
    {
        JsonNode? root;
        try
        {
            root = JsonNode.Parse(contents, null, JsonFiles.DocumentOptions);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException(Path + " is not JSON: " + exception.Message, exception);
        }

        JsonObject? file = root as JsonObject;
        if (file is null)
        {
            throw new InvalidDataException(Path + " holds no object.");
        }

        schema = file["$schema"]?.GetValue<string>();
        return _read(file);
    }
}
