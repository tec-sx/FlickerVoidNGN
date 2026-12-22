using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Scenes;

/// <summary>
/// A scene as read from its file, before any entity exists: one entry per entity, with its id, its name for tools, its parent's
/// id, the template it was placed from, and each kind's rows grouped by kind. The Scene Manager lets go of it once its entities are made.
/// </summary>
public sealed class SceneFile
{
    /// <summary>The key of the transform's rows; the transform holds the entity's place under its parent.</summary>
    public const string TransformKey = "transform";

    private static readonly JsonDocumentOptions DocumentOptions = CreateDocumentOptions();

    private readonly EntityId[] _ids;
    private readonly EntityId[] _parents;
    private readonly string?[] _names;
    private readonly string?[] _templates;
    private readonly SceneKindData[] _kinds;
    private readonly int[][] _kindsOf;
    private readonly int[][] _rowsOf;

    private SceneFile(string path, string? schema, EntityId[] ids, EntityId[] parents, string?[] names, string?[] templates, SceneKindData[] kinds)
    {
        Path = path;
        Schema = schema;
        _ids = ids;
        _parents = parents;
        _names = names;
        _templates = templates;
        _kinds = kinds;
        _kindsOf = new int[ids.Length][];
        _rowsOf = new int[ids.Length][];
        IndexKinds();
    }

    public string Path { get; }

    /// <summary>The file's <c>$schema</c>, written back as it was.</summary>
    public string? Schema { get; }

    public int Count
    {
        get
        {
            return _ids.Length;
        }
    }

    public ReadOnlySpan<EntityId> Ids
    {
        get
        {
            return _ids;
        }
    }

    /// <summary>Each entry's parent by id, <see cref="EntityId.None"/> at the top; the parent may be an entry of this file or a part of a template placed in it.</summary>
    public ReadOnlySpan<EntityId> Parents
    {
        get
        {
            return _parents;
        }
    }

    public ReadOnlySpan<string?> Names
    {
        get
        {
            return _names;
        }
    }

    /// <summary>The template each entry was placed from, or null.</summary>
    public ReadOnlySpan<string?> Templates
    {
        get
        {
            return _templates;
        }
    }

    /// <summary>Each kind in the file, in the order it first appears.</summary>
    public ReadOnlySpan<SceneKindData> Kinds
    {
        get
        {
            return _kinds;
        }
    }

    /// <summary>The kinds an entry carries, as places in <see cref="Kinds"/>, with <see cref="GetRows"/> beside them.</summary>
    public ReadOnlySpan<int> GetKinds(int entry)
    {
        return _kindsOf[entry];
    }

    /// <summary>For each kind of <see cref="GetKinds"/>, the entry's row's place in that kind's data.</summary>
    public ReadOnlySpan<int> GetRows(int entry)
    {
        return _rowsOf[entry];
    }

    /// <summary>The entry's row of the kind, or an undefined element when it has none.</summary>
    public JsonElement GetRow(int entry, string kind)
    {
        ReadOnlySpan<int> kinds = _kindsOf[entry];
        ReadOnlySpan<int> rows = _rowsOf[entry];
        for (int i = 0; i < kinds.Length; i++)
        {
            SceneKindData data = _kinds[kinds[i]];
            if (string.Equals(data.Kind, kind, StringComparison.Ordinal))
            {
                return data.Data[rows[i]];
            }
        }

        return default;
    }

    /// <summary>-1 when no entry has the id.</summary>
    public int Find(EntityId id)
    {
        for (int i = 0; i < _ids.Length; i++)
        {
            if (_ids[i] == id)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    /// Reads a scene file's text, with comments and trailing commas allowed; a broken one throws <see cref="InvalidDataException"/>.
    /// The rows are read from the text where it lies, so the text must not change while the file is kept.
    /// </summary>
    public static SceneFile Read(ReadOnlyMemory<byte> json, string path)
    {
        JsonElement root;
        try
        {
            JsonDocument document = JsonDocument.Parse(json, DocumentOptions);
            root = document.RootElement;
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException(exception.Message, exception);
        }

        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("A scene is an object with a list of entities.");
        }

        string? schema = null;
        JsonElement schemaElement;
        if (root.TryGetProperty("$schema", out schemaElement) && schemaElement.ValueKind == JsonValueKind.String)
        {
            schema = schemaElement.GetString();
        }

        JsonElement list;
        if (!root.TryGetProperty("entities", out list) || list.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidDataException("A scene has a list of entities.");
        }

        int count = list.GetArrayLength();
        EntityId[] ids = new EntityId[count];
        EntityId[] parents = new EntityId[count];
        string?[] names = new string?[count];
        string?[] templates = new string?[count];
        List<string> kindNames = new List<string>();
        List<List<int>> kindEntries = new List<List<int>>();
        List<List<JsonElement>> kindRows = new List<List<JsonElement>>();
        List<byte[]> kindKeys = new List<byte[]>();
        Dictionary<string, int> kindPlaces = new Dictionary<string, int>(StringComparer.Ordinal);
        HashSet<EntityId> seen = new HashSet<EntityId>();
        int entry = 0;
        foreach (JsonElement element in list.EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException("Entity " + entry + " is not an object.");
            }

            // One pass over the entry's keys: the entry's own and the kinds already met are matched without making their names.
            foreach (JsonProperty property in element.EnumerateObject())
            {
                JsonElement value = property.Value;
                if (property.NameEquals("id"u8))
                {
                    ids[entry] = ReadId(value, "id", entry);
                    continue;
                }

                if (property.NameEquals("parent"u8))
                {
                    parents[entry] = ReadId(value, "parent", entry);
                    continue;
                }

                if (property.NameEquals("name"u8))
                {
                    names[entry] = ReadText(value, "name", entry);
                    continue;
                }

                if (property.NameEquals("template"u8))
                {
                    templates[entry] = ReadText(value, "template", entry);
                    continue;
                }

                int place = FindKind(property, kindKeys);
                if (place < 0)
                {
                    ReadOnlySpan<byte> rawName = JsonMarshal.GetRawUtf8PropertyName(property);
                    if (rawName.Length > 0 && rawName[0] == (byte)'$')
                    {
                        continue;
                    }

                    string key = property.Name;
                    if (key.Length > 0 && key[0] == '$')
                    {
                        continue;
                    }

                    if (!kindPlaces.TryGetValue(key, out place))
                    {
                        place = kindNames.Count;
                        kindPlaces.Add(key, place);
                        kindNames.Add(key);
                        kindKeys.Add(Encoding.UTF8.GetBytes(key));
                        kindEntries.Add(new List<int>());
                        kindRows.Add(new List<JsonElement>());
                    }
                }

                kindEntries[place].Add(entry);
                kindRows[place].Add(value);
            }

            if (ids[entry].IsNone)
            {
                throw new InvalidDataException("Entity " + entry + " has no id.");
            }

            if (!seen.Add(ids[entry]))
            {
                throw new InvalidDataException("Two entities have the id " + ids[entry].ToString() + ".");
            }

            entry++;
        }

        SceneKindData[] kinds = new SceneKindData[kindNames.Count];
        for (int i = 0; i < kinds.Length; i++)
        {
            int[] entries = kindEntries[i].ToArray();
            JsonElement[] rows = kindRows[i].ToArray();
            kinds[i] = new SceneKindData(kindNames[i], entries, rows);
        }

        return new SceneFile(path, schema, ids, parents, names, templates, kinds);
    }

    private static int FindKind(JsonProperty property, List<byte[]> kindKeys)
    {
        for (int k = 0; k < kindKeys.Count; k++)
        {
            if (property.NameEquals(kindKeys[k]))
            {
                return k;
            }
        }

        return -1;
    }

    private static EntityId ReadId(JsonElement value, string key, int entry)
    {
        if (value.ValueKind == JsonValueKind.Null)
        {
            return EntityId.None;
        }

        EntityId id;
        ReadOnlySpan<byte> utf8;
        if (SceneText.TryGetPlainString(value, out utf8))
        {
            if (EntityId.TryParse(utf8, out id))
            {
                return id;
            }
        }
        else if (value.ValueKind == JsonValueKind.String && EntityId.TryParse(value.GetString(), out id))
        {
            return id;
        }

        throw new InvalidDataException("Entity " + entry + "'s " + key + " is not an entity id (sixteen hex digits).");
    }

    private static string? ReadText(JsonElement value, string key, int entry)
    {
        if (value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            throw new InvalidDataException("Entity " + entry + "'s " + key + " is not text.");
        }

        return value.GetString();
    }

    private static JsonDocumentOptions CreateDocumentOptions()
    {
        JsonDocumentOptions options = new JsonDocumentOptions();
        options.CommentHandling = JsonCommentHandling.Skip;
        options.AllowTrailingCommas = true;
        return options;
    }

    private void IndexKinds()
    {
        int[] counts = new int[_ids.Length];
        for (int k = 0; k < _kinds.Length; k++)
        {
            int[] entries = _kinds[k].Entities;
            for (int i = 0; i < entries.Length; i++)
            {
                counts[entries[i]]++;
            }
        }

        for (int i = 0; i < _ids.Length; i++)
        {
            _kindsOf[i] = new int[counts[i]];
            _rowsOf[i] = new int[counts[i]];
            counts[i] = 0;
        }

        for (int k = 0; k < _kinds.Length; k++)
        {
            int[] entries = _kinds[k].Entities;
            for (int i = 0; i < entries.Length; i++)
            {
                int owner = entries[i];
                int slot = counts[owner];
                _kindsOf[owner][slot] = k;
                _rowsOf[owner][slot] = i;
                counts[owner] = slot + 1;
            }
        }
    }
}
