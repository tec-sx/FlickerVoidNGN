using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Straylight.Editor.Scenes;

/// <summary>
/// A scene file open in the editor: the file kept whole as JSON, so components the editor knows nothing of are kept as they are, and
/// its entities in file order. Each change raises <see cref="Version"/>, which the viewport follows, and is a step that can be undone:
/// the scene's text before it is kept, and the edits of one source (a field as it is typed in, a drag of a gizmo) make one step.
/// </summary>
public sealed class SceneDocument
{
    public const string EntitiesKey = "entities";

    /// <summary>The scene's path in the content folder, as the game loads it.</summary>
    public readonly string Path;

    /// <summary>The most steps kept to undo; the oldest are forgotten.</summary>
    public const int MostSteps = 200;

    private const int PlaceDecimals = 4;
    private const int TurnDecimals = 6;

    private readonly List<SceneEntity> _entities = new List<SceneEntity>();
    private readonly List<string> _undo = new List<string>();
    private readonly List<string> _redo = new List<string>();
    private JsonObject _root;
    private JsonArray _entries;
    private object? _lastSource;
    private int _version;
    private int _savedVersion;

    private SceneDocument(string path, JsonObject root, JsonArray entries)
    {
        Path = path;
        _root = root;
        _entries = entries;
        ReadEntities();
    }

    public bool CanUndo
    {
        get { return _undo.Count > 0; }
    }

    public bool CanRedo
    {
        get { return _redo.Count > 0; }
    }

    public IReadOnlyList<SceneEntity> Entities
    {
        get { return _entities; }
    }

    /// <summary>Counts the changes since the scene was opened.</summary>
    public int Version
    {
        get { return _version; }
    }

    public bool HasChanges
    {
        get { return _version != _savedVersion; }
    }

    /// <summary>Reads a scene's text; one that is no scene throws <see cref="InvalidDataException"/>.</summary>
    public static SceneDocument Parse(string path, string text)
    {
        JsonObject root = ReadRoot(path, text);
        JsonArray entries = GetEntries(root);
        return new SceneDocument(path, root, entries);
    }

    private static JsonObject ReadRoot(string path, string text)
    {
        JsonNodeOptions nodeOptions = new JsonNodeOptions();
        JsonDocumentOptions documentOptions = new JsonDocumentOptions();
        documentOptions.AllowTrailingCommas = true;
        documentOptions.CommentHandling = JsonCommentHandling.Skip;
        JsonNode? parsed;
        try
        {
            parsed = JsonNode.Parse(text, nodeOptions, documentOptions);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException(path + " is not JSON: " + exception.Message, exception);
        }

        JsonObject? root = parsed as JsonObject;
        if (root is null)
        {
            throw new InvalidDataException(path + " is not a scene: it holds no object.");
        }

        return root;
    }

    private static JsonArray GetEntries(JsonObject root)
    {
        JsonArray? entries = root[EntitiesKey] as JsonArray;
        if (entries is null)
        {
            entries = new JsonArray();
            root[EntitiesKey] = entries;
        }

        return entries;
    }

    public static SceneDocument Open(string contentFolder, string path)
    {
        string fullPath = System.IO.Path.Combine(contentFolder, path);
        string text = File.ReadAllText(fullPath);
        return Parse(path, text);
    }

    public SceneEntity? Find(string id)
    {
        for (int index = 0; index < _entities.Count; index++)
        {
            if (string.Equals(_entities[index].Id, id, StringComparison.Ordinal))
            {
                return _entities[index];
            }
        }

        return null;
    }

    /// <summary>The entities that hang under the one of the id, or the roots for an empty id, in file order.</summary>
    public List<SceneEntity> GetChildren(string parentId)
    {
        List<SceneEntity> children = new List<SceneEntity>();
        for (int index = 0; index < _entities.Count; index++)
        {
            SceneEntity entity = _entities[index];
            string parent = entity.ParentId;
            bool orphan = parent.Length > 0 && Find(parent) is null;
            if (string.Equals(parent, parentId, StringComparison.Ordinal) || (parentId.Length == 0 && orphan))
            {
                children.Add(entity);
            }
        }

        return children;
    }

    /// <summary>
    /// Keeps the scene as it stands, to undo to, before a change; a change from the same source as the last (not null) adds to its
    /// step. What was undone is forgotten.
    /// </summary>
    public void BeginEdit(object? source)
    {
        if (source is not null && ReferenceEquals(source, _lastSource))
        {
            return;
        }

        _lastSource = source;
        if (_undo.Count == MostSteps)
        {
            _undo.RemoveAt(0);
        }

        string text = ToText();
        _undo.Add(text);
        _redo.Clear();
    }

    /// <summary>Ends the step of the last source, so its next change is a step of its own.</summary>
    public void EndEdit()
    {
        _lastSource = null;
    }

    /// <summary>Tells the document one of its entries was changed in place.</summary>
    public void MarkChanged()
    {
        _version++;
    }

    public bool Undo()
    {
        return Step(_undo, _redo);
    }

    public bool Redo()
    {
        return Step(_redo, _undo);
    }

    public void Rename(SceneEntity entity, string name)
    {
        BeginEdit(null);
        entity.Entry[SceneEntity.NameKey] = name;
        MarkChanged();
    }

    /// <summary>A new entity with a local place and nothing else, under the parent (empty for a root), after the scene's last entity.</summary>
    public SceneEntity Add(string name, string parentId, Vector3 position)
    {
        BeginEdit(null);
        JsonObject entry = new JsonObject();
        entry[SceneEntity.IdKey] = MakeId(1);
        entry[SceneEntity.NameKey] = name;
        if (parentId.Length > 0)
        {
            entry[SceneEntity.ParentKey] = parentId;
        }

        JsonObject transform = new JsonObject();
        transform[SceneEntity.PositionKey] = MakeNumbers(position, PlaceDecimals);
        entry[SceneEntity.TransformKey] = transform;
        _entries.Add(entry);
        SceneEntity entity = new SceneEntity(entry);
        _entities.Add(entity);
        MarkChanged();
        return entity;
    }

    /// <summary>Takes the entity out of the scene, with every entity that hangs under it.</summary>
    public void Remove(SceneEntity entity)
    {
        BeginEdit(null);
        List<SceneEntity> gone = new List<SceneEntity>();
        CollectTree(entity, gone);
        for (int index = 0; index < gone.Count; index++)
        {
            SceneEntity one = gone[index];
            _entries.Remove(one.Entry);
            _entities.Remove(one);
        }

        MarkChanged();
    }

    /// <summary>A copy of the entity and of everything under it, under new ids, placed after the original's last entity.</summary>
    public SceneEntity Duplicate(SceneEntity entity)
    {
        BeginEdit(null);
        List<SceneEntity> tree = new List<SceneEntity>();
        CollectTree(entity, tree);
        Dictionary<string, string> ids = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int index = 0; index < tree.Count; index++)
        {
            string id = MakeId(index + 1);
            ids.Add(tree[index].Id, id);
        }

        int after = 0;
        for (int index = 0; index < tree.Count; index++)
        {
            int at = _entities.IndexOf(tree[index]);
            if (at > after)
            {
                after = at;
            }
        }

        SceneEntity? first = null;
        for (int index = 0; index < tree.Count; index++)
        {
            SceneEntity original = tree[index];
            JsonObject entry = (JsonObject)original.Entry.DeepClone();
            entry[SceneEntity.IdKey] = ids[original.Id];
            string newParent;
            if (index > 0 && ids.TryGetValue(original.ParentId, out newParent!))
            {
                entry[SceneEntity.ParentKey] = newParent;
            }

            SceneEntity copy = new SceneEntity(entry);
            int place = after + 1 + index;
            _entities.Insert(place, copy);
            int entryPlace = _entries.IndexOf(_entities[place - 1].Entry) + 1;
            _entries.Insert(entryPlace, entry);
            if (first is null)
            {
                first = copy;
            }
        }

        MarkChanged();
        return first!;
    }

    /// <summary>Hangs the entity under another (empty for a root), its local place kept; false, with nothing changed, for a loop.</summary>
    public bool SetParent(SceneEntity entity, string parentId)
    {
        string current = parentId;
        while (current.Length > 0)
        {
            if (string.Equals(current, entity.Id, StringComparison.Ordinal))
            {
                return false;
            }

            SceneEntity? up = Find(current);
            if (up is null)
            {
                break;
            }

            current = up.ParentId;
        }

        BeginEdit(null);
        if (parentId.Length == 0)
        {
            entity.Entry.Remove(SceneEntity.ParentKey);
        }
        else
        {
            entity.Entry[SceneEntity.ParentKey] = parentId;
        }

        MarkChanged();
        return true;
    }

    public void SetPosition(SceneEntity entity, Vector3 position, object? source)
    {
        BeginEdit(source);
        JsonObject transform = GetTransform(entity);
        transform[SceneEntity.PositionKey] = MakeNumbers(position, PlaceDecimals);
        MarkChanged();
    }

    public void SetRotation(SceneEntity entity, Quaternion rotation, object? source)
    {
        BeginEdit(source);
        JsonObject transform = GetTransform(entity);
        JsonArray numbers = new JsonArray();
        numbers.Add(Round(rotation.X, TurnDecimals));
        numbers.Add(Round(rotation.Y, TurnDecimals));
        numbers.Add(Round(rotation.Z, TurnDecimals));
        numbers.Add(Round(rotation.W, TurnDecimals));
        transform[SceneEntity.RotationKey] = numbers;
        MarkChanged();
    }

    public void SetScale(SceneEntity entity, Vector3 scale, object? source)
    {
        BeginEdit(source);
        JsonObject transform = GetTransform(entity);
        transform[SceneEntity.ScaleKey] = MakeNumbers(scale, PlaceDecimals);
        MarkChanged();
    }

    /// <summary>The scene as JSON text, two spaces a level.</summary>
    public string ToText()
    {
        JsonSerializerOptions options = new JsonSerializerOptions();
        options.WriteIndented = true;
        string text = _root.ToJsonString(options);
        return text + "\n";
    }

    private bool Step(List<string> from, List<string> to)
    {
        if (from.Count == 0)
        {
            return false;
        }

        string now = ToText();
        to.Add(now);
        int last = from.Count - 1;
        string text = from[last];
        from.RemoveAt(last);
        _root = ReadRoot(Path, text);
        _entries = GetEntries(_root);
        ReadEntities();
        _lastSource = null;
        MarkChanged();
        return true;
    }

    private void ReadEntities()
    {
        _entities.Clear();
        for (int index = 0; index < _entries.Count; index++)
        {
            JsonObject? entry = _entries[index] as JsonObject;
            if (entry is not null)
            {
                _entities.Add(new SceneEntity(entry));
            }
        }
    }

    // The entity and everything under it, in file order.
    private void CollectTree(SceneEntity entity, List<SceneEntity> tree)
    {
        tree.Add(entity);
        for (int index = 0; index < _entities.Count; index++)
        {
            SceneEntity other = _entities[index];
            if (entity.Id.Length > 0 && string.Equals(other.ParentId, entity.Id, StringComparison.Ordinal) && !tree.Contains(other))
            {
                CollectTree(other, tree);
            }
        }
    }

    // The id after the scene's highest, moved on by the offset, as 16 hex digits.
    private string MakeId(int offset)
    {
        ulong highest = 0;
        for (int index = 0; index < _entities.Count; index++)
        {
            ulong value;
            if (ulong.TryParse(_entities[index].Id, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value) && value > highest)
            {
                highest = value;
            }
        }

        ulong next = highest + (ulong)offset;
        return next.ToString("x16", CultureInfo.InvariantCulture);
    }

    private static JsonObject GetTransform(SceneEntity entity)
    {
        JsonObject? transform = entity.Entry[SceneEntity.TransformKey] as JsonObject;
        if (transform is null)
        {
            transform = new JsonObject();
            entity.Entry[SceneEntity.TransformKey] = transform;
        }

        return transform;
    }

    private static JsonArray MakeNumbers(Vector3 value, int decimals)
    {
        JsonArray numbers = new JsonArray();
        numbers.Add(Round(value.X, decimals));
        numbers.Add(Round(value.Y, decimals));
        numbers.Add(Round(value.Z, decimals));
        return numbers;
    }

    private static double Round(float value, int decimals)
    {
        double rounded = Math.Round(value, decimals);
        if (rounded == 0)
        {
            return 0;
        }

        return rounded;
    }

    /// <summary>Writes the scene to its file in the content folder.</summary>
    public void Save(string contentFolder)
    {
        string fullPath = System.IO.Path.Combine(contentFolder, Path);
        string text = ToText();
        File.WriteAllText(fullPath, text, new UTF8Encoding(false));
        _savedVersion = _version;
    }
}
