using System.Text.Json;
using System.Text.Json.Nodes;

using FlickerVoid.EngineLegacy.Animation.Characters;

namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>
/// A character file being edited: shown with everything it extends beneath it, edited in its own JSON alone, so what it extends
/// stays shared; each edit is kept unsaved as one undo step of the file, and what it changes from its parents can be reset.
/// </summary>
public sealed class CharacterDocument
{
    private static readonly JsonDocumentOptions ReadOptions = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    private readonly UnsavedContent _content;
    private readonly CharacterFiles _files;
    private JsonObject? _own;

    /// <summary>Throws <see cref="InvalidDataException"/> when the file or one it extends can't be read.</summary>
    public CharacterDocument(UnsavedContent content, string path)
    {
        _content = content;
        _files = new CharacterFiles(ReadOwn);
        Path = path;
        File = null!;
        Changes = [];
        Reload();
    }

    public string Path { get; }

    /// <summary>The character as it plays: the file over everything it extends.</summary>
    public CharacterFile File { get; private set; }

    /// <summary>The file this one extends, or null.</summary>
    public string? Extends { get; private set; }

    /// <summary>What the file sets differently from what it extends, in its order.</summary>
    public IReadOnlyList<CharacterChange> Changes { get; private set; }

    /// <summary>Raised after each edit, reset and reload.</summary>
    public event Action? Changed;

    /// <summary>Changes the file's own JSON and keeps it unsaved, one undo step; a change that leaves it as it was writes nothing.</summary>
    public void Edit(Action<JsonObject> change)
    {
        JsonObject? found = ReadOwn(Path);
        JsonObject own = found ?? new JsonObject();
        string before = own.ToJsonString(WriteOptions);
        change(own);
        string after = own.ToJsonString(WriteOptions);
        if (found is not null && after == before)
        {
            return;
        }

        Write(own);
    }

    /// <summary>
    /// Changes another JSON file the character's edits reach, such as a model's import settings, and keeps it unsaved; a change
    /// that leaves it as it was writes nothing.
    /// </summary>
    public void EditBeside(string path, Action<JsonObject> change)
    {
        JsonObject? found = ReadOwn(path);
        JsonObject own = found ?? new JsonObject();
        string before = own.ToJsonString(WriteOptions);
        change(own);
        string text = own.ToJsonString(WriteOptions);
        if (found is not null && text == before)
        {
            return;
        }

        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(text);
        _content.Edit(path, bytes);
    }

    /// <summary>
    /// Whether what the file extends has an entry of the name in the list: a part, socket, impulse or jiggle chain (<c>parts</c>,
    /// <c>sockets</c>, <c>impulses</c>, <c>jiggle</c>), or a limb or an animation-driven target (<c>limbs</c>, <c>animationDriven</c>).
    /// </summary>
    public bool Inherits(string list, string name)
    {
        if (Extends is not { Length: > 0 } parent)
        {
            return false;
        }

        CharacterFile under = _files.Read(parent);
        return list switch
        {
            "parts" => under.Parts.ContainsKey(name),
            "sockets" => under.Sockets.ContainsKey(name),
            "impulses" => under.Impulses.ContainsKey(name),
            "jiggle" => under.Jiggle.ContainsKey(name),
            "limbs" => under.Ik.Limbs.ContainsKey(name),
            "animationDriven" => under.Ik.AnimationDriven.ContainsKey(name),
            _ => false,
        };
    }

    /// <summary>
    /// Whether the file sets the value at the path of property names differently from what it extends, itself or as part of an
    /// entry it adds (rule R22's mark); false for a value the file leaves to what it extends, and for a file that extends nothing.
    /// </summary>
    public bool IsChanged(params string[] path)
    {
        JsonNode? set = _own;
        foreach (string name in path)
        {
            set = set is JsonObject json ? json[name] : null;
        }

        if (set is null)
        {
            return false;
        }

        foreach (CharacterChange change in Changes)
        {
            if (change.Path.Count <= path.Length && change.Path.SequenceEqual(path.Take(change.Path.Count)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Takes the change out of the file, so it has what it extends there again.</summary>
    public void Reset(CharacterChange change)
    {
        JsonObject own = _files.Reset(Path, change);
        Write(own);
    }

    /// <summary>Reads the file again, after an undo, a discard or a change on disk.</summary>
    public void Reload()
    {
        File = _files.Read(Path);
        JsonObject? own = ReadOwn(Path);
        _own = own;
        Extends = own?["extends"] is JsonValue value && value.TryGetValue(out string? extends) ? extends : null;
        Changes = _files.FindChanges(Path);
        Changed?.Invoke();
    }

    private void Write(JsonObject own)
    {
        string text = own.ToJsonString(WriteOptions);
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(text);
        _content.Edit(Path, bytes);
        Reload();
    }

    private JsonObject? ReadOwn(string path)
    {
        byte[] bytes;
        try
        {
            bytes = _content.Read(path);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }

        try
        {
            JsonNode? node = JsonNode.Parse(bytes, documentOptions: ReadOptions);
            if (node is not null and not JsonObject)
            {
                throw new InvalidDataException($"{path} is not a JSON object.");
            }

            return node as JsonObject;
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"{path} is not valid JSON: {exception.Message}", exception);
        }
    }
}
