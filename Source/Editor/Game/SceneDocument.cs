using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Straylight.Engine.Services.Resources;

namespace Straylight.Editor.Game;

/// <summary>
/// A scene file open in the editor: the file kept whole as JSON, so components the editor knows nothing of are kept as they are, and
/// its entities in file order. Each change raises <see cref="Version"/>, which the viewport follows; the editor's scene
/// (<c>EditorScene</c>) makes the changes and keeps their undo steps.
/// </summary>
public sealed class SceneDocument
{
    public const string EntitiesKey = "entities";

    /// <summary>The scene's path in the content folder, as the game loads it.</summary>
    public readonly string Path;

    private readonly JsonObject _root;
    private readonly JsonArray _entries;
    private readonly List<SceneEntity> _entities = new List<SceneEntity>();
    private int _version;
    private int _savedVersion;

    private SceneDocument(string path, JsonObject root, JsonArray entries)
    {
        Path = path;
        _root = root;
        _entries = entries;
        for (int index = 0; index < entries.Count; index++)
        {
            JsonObject? entry = entries[index] as JsonObject;
            if (entry is not null)
            {
                _entities.Add(new SceneEntity(entry));
            }
        }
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

        JsonArray? entries = root[EntitiesKey] as JsonArray;
        if (entries is null)
        {
            entries = new JsonArray();
            root[EntitiesKey] = entries;
        }

        return new SceneDocument(path, root, entries);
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

    public int IndexOf(SceneEntity entity)
    {
        return _entities.IndexOf(entity);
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

    /// <summary>Tells the document one of its entries was changed in place.</summary>
    public void MarkChanged()
    {
        _version++;
    }

    /// <summary>Puts an entity into the file at a place in the entities' order (clamped), without a step to undo.</summary>
    public void Insert(int index, SceneEntity entity)
    {
        int place = Math.Clamp(index, 0, _entities.Count);
        int entryPlace = _entries.Count;
        if (place < _entities.Count)
        {
            entryPlace = _entries.IndexOf(_entities[place].Entry);
        }

        _entities.Insert(place, entity);
        _entries.Insert(entryPlace, entity.Entry);
        MarkChanged();
    }

    /// <summary>Takes one entity's entry out of the file, without a step to undo; what hangs under it stays.</summary>
    public void Remove(SceneEntity entity)
    {
        _entries.Remove(entity.Entry);
        _entities.Remove(entity);
        MarkChanged();
    }

    /// <summary>An id after the scene's highest, moved on by the offset, as 16 hex digits.</summary>
    public string MakeId(int offset)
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

    /// <summary>The scene as JSON text, two spaces a level.</summary>
    public string ToText()
    {
        JsonSerializerOptions options = new JsonSerializerOptions();
        options.WriteIndented = true;
        string text = _root.ToJsonString(options);
        return text + "\n";
    }

    /// <summary>The scene as the game should show it: the entities left out, with what hangs under them, are not in it.</summary>
    public string ToText(HashSet<SceneEntity> leftOut)
    {
        if (leftOut.Count == 0)
        {
            return ToText();
        }

        JsonObject copy = (JsonObject)_root.DeepClone();
        JsonArray entries = new JsonArray();
        for (int index = 0; index < _entities.Count; index++)
        {
            SceneEntity entity = _entities[index];
            if (!IsLeftOut(entity, leftOut))
            {
                entries.Add(entity.Entry.DeepClone());
            }
        }

        copy[EntitiesKey] = entries;
        JsonSerializerOptions options = new JsonSerializerOptions();
        options.WriteIndented = false;
        return copy.ToJsonString(options);
    }

    private bool IsLeftOut(SceneEntity entity, HashSet<SceneEntity> leftOut)
    {
        SceneEntity? current = entity;
        int guard = 0;
        while (current is not null && guard < 4096)
        {
            if (leftOut.Contains(current))
            {
                return true;
            }

            string parent = current.ParentId;
            if (parent.Length == 0)
            {
                return false;
            }

            current = Find(parent);
            guard++;
        }

        return false;
    }

    /// <summary>Writes the scene to its file in the content folder.</summary>
    public void Save(string contentFolder)
    {
        string fullPath = System.IO.Path.Combine(contentFolder, Path);
        string text = ToText();
        SafeFile.WriteText(fullPath, text);
        _savedVersion = _version;
    }
}
