using System.Text.Json;
using System.Text.Json.Nodes;

using FlickerVoid.EditorLegacy.Core.Undo;
using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Serialization;

namespace FlickerVoid.EditorLegacy.Assets.Clips;

/// <summary>A clip file being edited: each edit changes its JSON and is kept unsaved as one undo step of the file.</summary>
public sealed class ClipDocument
{
    private static readonly JsonDocumentOptions ReadOptions = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    private readonly UnsavedContent _content;
    private bool _read;

    /// <summary>Throws <see cref="InvalidDataException"/> when the file can't be read.</summary>
    public ClipDocument(UnsavedContent content, string path)
    {
        _content = content;
        Path = path;
        File = null!;
        Reload();
    }

    public string Path { get; }

    /// <summary>The file's undo history, which groups a drag's edits into one step.</summary>
    public UndoHistory History => _content.GetHistory(Path);

    public ClipFile File { get; private set; }

    /// <summary>The clip as the builder baked it, or null before it is built.</summary>
    public Clip? Built { get; private set; }

    /// <summary>Raised after each edit and reload.</summary>
    public event Action? Changed;

    /// <summary>Changes the file's JSON and keeps it unsaved, one undo step.</summary>
    public void Edit(Action<JsonObject> change)
    {
        JsonObject json = ReadJson();
        change(json);
        string text = json.ToJsonString(WriteOptions);
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(text);
        _content.Edit(Path, bytes);
        File = ReadFile(json);
        Changed?.Invoke();
    }

    /// <summary>
    /// Reads the file and the built clip again, after an undo, a discard, a build or a change on disk; a file that can't be read
    /// any more keeps what was read before, and throws only on the first read.
    /// </summary>
    public void Reload()
    {
        try
        {
            JsonObject json = ReadJson();
            File = ReadFile(json);
        }
        catch (InvalidDataException) when (_read)
        {
        }

        _read = true;

        Built = ReadBuilt();
        Changed?.Invoke();
    }

    private ClipFile ReadFile(JsonObject json)
    {
        try
        {
            return json.Deserialize(AnimationJsonContext.Default.ClipFile) ?? new ClipFile();
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"{Path} is not a clip: {exception.Message}", exception);
        }
    }

    private JsonObject ReadJson()
    {
        byte[] bytes = _content.Read(Path);
        try
        {
            return JsonNode.Parse(bytes, documentOptions: ReadOptions)?.AsObject() ?? [];
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"{Path} is not valid JSON: {exception.Message}", exception);
        }
    }

    private Clip? ReadBuilt()
    {
        string built = _content.GetFullPath(Path + ".bin");
        if (!System.IO.File.Exists(built))
        {
            return null;
        }

        try
        {
            using FileStream stream = System.IO.File.OpenRead(built);
            return ClipBinary.Read(stream);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or EndOfStreamException)
        {
            return null;
        }
    }
}
