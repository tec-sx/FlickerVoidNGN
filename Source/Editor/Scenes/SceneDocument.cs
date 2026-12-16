using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Straylight.Editor.Scenes;

/// <summary>
/// A scene file open in the editor: the file kept whole as JSON, so components the editor knows nothing of are kept as they are, and
/// its entities in file order. Each change raises <see cref="Version"/>, which the viewport follows.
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

    public void Rename(SceneEntity entity, string name)
    {
        entity.Entry[SceneEntity.NameKey] = name;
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

    /// <summary>Writes the scene to its file in the content folder.</summary>
    public void Save(string contentFolder)
    {
        string fullPath = System.IO.Path.Combine(contentFolder, Path);
        string text = ToText();
        File.WriteAllText(fullPath, text, new UTF8Encoding(false));
        _savedVersion = _version;
    }
}
