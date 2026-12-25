using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using Straylight.Editor.Core.Undo;
using Straylight.Editor.Persistence.Json;

namespace Straylight.Editor.Assets;

/// <summary>
/// The editor's content: the files on disk, with the material, mood, data asset and table files edited but not saved held in memory, so the
/// scene shows the edits at once and the file changes only when they are saved.
/// </summary>
public sealed class UnsavedContent : IContentManager
{
    private static readonly string[] TrackedExtensions = [".slmat", ".slmood", ".slenv", ".sllens", ".sltexture", ".sldata", ".slmusic", ".slsound", ".slmix", ".slflow", ".slfoliage", ".slvehicle", ".slprop", ".slact", ".slcharacter", ".slanim", ".slmotions", ".slclip", ".slblend", ".slcompression", ".slimport", ".slactor", ".slskeleton", ".slstates", ".slsequence", ".sltags"];

    private readonly IContentManager _disk;
    private readonly Dictionary<string, byte[]> _unsaved = new(ContentManager.PathComparer);
    private readonly Dictionary<string, object> _loaded = new(ContentManager.PathComparer);
    private readonly Dictionary<string, byte[]> _saved = new(ContentManager.PathComparer);
    private string? _saving;
    private List<string>? _diskChanges;
    private readonly Dictionary<string, UndoHistory> _histories = new(ContentManager.PathComparer);

    public UnsavedContent(IContentManager disk)
    {
        _disk = disk;
        _disk.Changed += HandleDiskChanged;
    }

    public event Action<string>? Changed;

    /// <summary>The old full path of a file or folder successfully moved or deleted.</summary>
    public event Action<string>? Removed;

    /// <summary>Raised when a file gets unsaved edits or loses them, by saving or discarding.</summary>
    public event Action? UnsavedChanged;

    /// <summary>Raised with a file's full path when it changed on disk while it has unsaved edits, which are kept.</summary>
    public event Action<string>? ChangedOnDisk;

    /// <summary>
    /// Raised after undo, redo or discard replaced the contents of an open file.
    /// </summary>
    public event Action<string>? Restored;

    public string RootDirectory => _disk.RootDirectory;

    /// <summary>The file's undo and redo steps, one per <see cref="Edit"/>; kept through saves, cleared by a discard or a change on disk.</summary>
    public UndoHistory GetHistory(string path)
    {
        string fullPath = GetFullPath(path);
        if (!_histories.TryGetValue(fullPath, out UndoHistory? history))
        {
            history = new UndoHistory();
            _histories.Add(fullPath, history);
        }

        return history;
    }

    public bool HasUnsaved => _unsaved.Count > 0;

    /// <summary>The files with unsaved edits, as content paths, sorted.</summary>
    public IReadOnlyList<string> UnsavedPaths
    {
        get
        {
            List<string> paths = [];
            foreach (string fullPath in _unsaved.Keys)
            {
                string path = Path.GetRelativePath(RootDirectory, fullPath);
                string slashed = path.Replace('\\', '/');
                paths.Add(slashed);
            }

            paths.Sort(StringComparer.OrdinalIgnoreCase);
            return paths;
        }
    }

    /// <summary>Whether the file at the content path holds edits that are not saved.</summary>
    public bool IsUnsaved(string path)
    {
        string fullPath = GetFullPath(path);
        return _unsaved.ContainsKey(fullPath);
    }

    internal bool HasEditsAt(string path)
    {
        string root = GetFullPath(path);
        foreach (string edited in _unsaved.Keys)
        {
            if (ContentManager.ContainsPath(root, edited) || IsSidecar(root, edited))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsSidecar(string root, string path)
    {
        if (!AssetTypes.IsSettings(path))
        {
            return false;
        }

        string? owner = Path.ChangeExtension(path, null);
        return ContentManager.PathComparer.Equals(owner, root);
    }

    /// <summary>The file's contents: its unsaved edits, or the file on disk.</summary>
    public byte[] Read(string path)
    {
        string fullPath = GetFullPath(path);
        if (_unsaved.TryGetValue(fullPath, out byte[]? contents))
        {
            return contents;
        }

        return File.ReadAllBytes(fullPath);
    }

    /// <summary>
    /// Holds new contents for a file the editor edits, such as a material, without saving them, and reports the file changed. They are
    /// written over the text on disk, whose comments and layout stay; <paramref name="rewrite"/> as in <see cref="JsonText.Update"/>.
    /// </summary>
    public void Edit(string path, byte[] contents, Func<byte[], byte[]>? rewrite = null)
    {
        string fullPath = GetFullPath(path);
        bool tracked = TrackedExtensions.Any(extension => fullPath.EndsWith(extension, StringComparison.OrdinalIgnoreCase));
        if (!tracked)
        {
            throw new ArgumentException($"{path} is not a file whose edits are kept unsaved.", nameof(path));
        }

        byte[]? onDisk = ReadDisk(fullPath);
        byte[] text = onDisk is null ? contents : JsonText.Update(onDisk, contents, rewrite);
        UndoHistory history = GetHistory(path);
        if (!history.IsApplying)
        {
            byte[]? before = _unsaved.GetValueOrDefault(fullPath) ?? onDisk;
            ContentStep step = new(this, path, before, text);
            history.Record(step);
        }

        Hold(fullPath, text);
    }

    /// <summary>
    /// Holds new contents as <see cref="Edit"/> does, whose undo another history keeps, as a ground's tiles, whose strokes are the scene's
    /// steps; contents the disk has already leave nothing unsaved.
    /// </summary>
    public void Keep(string path, byte[] contents)
    {
        string fullPath = GetFullPath(path);
        byte[]? onDisk = ReadDisk(fullPath);
        byte[] text = onDisk is null ? contents : JsonText.Update(onDisk, contents);
        if (onDisk is null || !onDisk.AsSpan().SequenceEqual(text))
        {
            Hold(fullPath, text);
        }
        else
        {
            Release(path);
        }
    }

    /// <summary>Holds a file's unsaved contents no longer, as nothing uses them; who kept them gives them to <see cref="Keep"/> again when something does.</summary>
    public void Release(string path)
    {
        string fullPath = GetFullPath(path);
        if (_unsaved.Remove(fullPath))
        {
            _loaded.Remove(fullPath);
            Changed?.Invoke(fullPath);
            UnsavedChanged?.Invoke();
        }
    }

    /// <summary>Puts contents an undo or redo brings back in the file: unsaved edits, or none when they are what the disk holds.</summary>
    internal void Restore(string path, byte[]? contents)
    {
        string fullPath = GetFullPath(path);
        if (contents is null || HoldsOnDisk(fullPath, contents))
        {
            bool removed = _unsaved.Remove(fullPath);
            _loaded.Remove(fullPath);
            _disk.Unload(path);
            Changed?.Invoke(fullPath);
            if (removed)
            {
                UnsavedChanged?.Invoke();
            }
        }
        else
        {
            Hold(fullPath, contents);
        }

        Restored?.Invoke(fullPath);
    }

    private void Hold(string fullPath, byte[] contents)
    {
        bool added = _unsaved.TryAdd(fullPath, contents);
        if (!added)
        {
            _unsaved[fullPath] = contents;
        }

        _loaded.Remove(fullPath);
        Changed?.Invoke(fullPath);
        if (added)
        {
            UnsavedChanged?.Invoke();
        }
    }

    private void ForgetHistory(string fullPath)
    {
        if (_histories.TryGetValue(fullPath, out UndoHistory? history))
        {
            history.Clear();
        }
    }

    /// <summary>Writes the file's unsaved edits to disk; the change the write causes is not reported again.</summary>
    public void Save(string path)
    {
        string fullPath = GetFullPath(path);
        if (!_unsaved.TryGetValue(fullPath, out byte[]? contents))
        {
            return;
        }

        _saving = fullPath;
        try
        {
            _disk.Write(path, contents);
        }
        finally
        {
            _saving = null;
        }

        _saved[fullPath] = contents;
        _loaded.Remove(fullPath);
        _unsaved.Remove(fullPath);
        UnsavedChanged?.Invoke();
    }

    public void SaveAll()
    {
        foreach (string path in UnsavedPaths)
        {
            Save(path);
        }
    }

    /// <summary>Forgets the file's unsaved edits, going back to the file on disk, and reports the file changed.</summary>
    public void Discard(string path)
    {
        string fullPath = GetFullPath(path);
        if (_unsaved.ContainsKey(fullPath))
        {
            ForgetHistory(fullPath);
            Restore(path, null);
        }
    }

    public void DiscardAll()
    {
        foreach (string path in UnsavedPaths)
        {
            Discard(path);
        }
    }

    public T Load<T>(string path, JsonTypeInfo<T> typeInfo)
        where T : class
    {
        string fullPath = GetFullPath(path);
        if (!_unsaved.TryGetValue(fullPath, out byte[]? contents))
        {
            return _disk.Load(path, typeInfo);
        }

        if (_loaded.TryGetValue(fullPath, out object? loaded))
        {
            if (loaded is T existing)
            {
                return existing;
            }

            throw new InvalidOperationException($"{path} is already loaded as {loaded.GetType().Name}, not {typeof(T).Name}.");
        }

        T content = Deserialize(path, contents, typeInfo);
        _loaded.Add(fullPath, content);
        return content;
    }

    public bool Unload(string path)
    {
        string fullPath = GetFullPath(path);
        bool forgotten = _loaded.Remove(fullPath);
        bool unloaded = _disk.Unload(path);
        return forgotten || unloaded;
    }

    public void NotifyChanged(string path) => _disk.NotifyChanged(path);

    /// <summary>Saves the file at once, in place of any unsaved edits.</summary>
    public void Write(string path, byte[] contents)
    {
        Replace(path, contents, null);
    }

    public string GetSourcePath(string path) => _disk.GetSourcePath(path);

    public bool IsProjectFile(string path) => _disk.IsProjectFile(path);

    public void CreateFolder(string path) => _disk.CreateFolder(path);

    public void Delete(string path)
    {
        Replace(path, null, null);
    }

    public void Move(string path, string newPath)
    {
        Replace(path, null, newPath);
    }

    private void Replace(string path, byte[]? contents, string? newPath)
    {
        string fullPath = GetFullPath(path);
        // The disk reports changes synchronously. Publish them only after the operation commits.
        List<string> changes = new List<string>();
        _diskChanges = changes;
        try
        {
            if (contents is not null)
            {
                _disk.Write(path, contents);
            }
            else if (newPath is not null)
            {
                _disk.Move(path, newPath);
            }
            else
            {
                _disk.Delete(path);
            }
        }
        finally
        {
            _diskChanges = null;
        }

        bool dropped = _unsaved.Remove(fullPath);
        _saved.Remove(fullPath);
        _loaded.Remove(fullPath);
        if (contents is null)
        {
            dropped |= DropUnsaved(fullPath);
            Removed?.Invoke(fullPath);
        }

        foreach (string changed in changes)
        {
            HandleDiskChanged(changed);
        }

        if (dropped)
        {
            UnsavedChanged?.Invoke();
        }
    }

    public string GetFullPath(string path) => _disk.GetFullPath(path);

    private static T Deserialize<T>(string path, byte[] contents, JsonTypeInfo<T> typeInfo)
        where T : class
    {
        T? content;
        try
        {
            content = JsonSerializer.Deserialize(contents, typeInfo);
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            throw new InvalidDataException($"{path}: {exception.Message}", exception);
        }

        if (content is null)
        {
            throw new InvalidDataException($"{path} holds null instead of a {typeof(T).Name}.");
        }

        return content;
    }

    private static bool HoldsOnDisk(string fullPath, byte[] contents)
    {
        byte[]? onDisk = ReadDisk(fullPath);
        return onDisk is not null && onDisk.AsSpan().SequenceEqual(contents);
    }

    /// <summary>The file's contents on disk; null without one that can be read.</summary>
    private static byte[]? ReadDisk(string fullPath)
    {
        if (!File.Exists(fullPath))
        {
            return null;
        }

        try
        {
            return File.ReadAllBytes(fullPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Forgets the unsaved edits of the file at the full path, or of every file in the folder there.</summary>
    private bool DropUnsaved(string fullPath)
    {
        bool dropped = false;
        foreach (string history in _histories.Keys.ToArray())
        {
            // A sidecar that was never saved is not in the browser's group.
            if (ContentManager.ContainsPath(fullPath, history) || (IsSidecar(fullPath, history) && !File.Exists(history)))
            {
                dropped |= _unsaved.Remove(history);
                _loaded.Remove(history);
                _saved.Remove(history);
                if (_histories.Remove(history, out UndoHistory? previous))
                {
                    previous.Clear();
                }
            }
        }

        return dropped;
    }

    private void HandleDiskChanged(string fullPath)
    {
        if (_diskChanges is not null)
        {
            _diskChanges.Add(fullPath);
            return;
        }

        if (ContentManager.PathComparer.Equals(_saving, fullPath))
        {
            return;
        }

        if (_saved.TryGetValue(fullPath, out byte[]? saved))
        {
            if (HoldsOnDisk(fullPath, saved))
            {
                return;
            }

            _saved.Remove(fullPath);
        }

        if (_unsaved.ContainsKey(fullPath))
        {
            ChangedOnDisk?.Invoke(fullPath);
            return;
        }

        ForgetHistory(fullPath);
        _loaded.Remove(fullPath);
        Changed?.Invoke(fullPath);
    }
}
