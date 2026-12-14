using System.Text.Json;
using System.Text.Json.Nodes;

using FlickerVoid.EngineLegacy.Animation.Serialization;
using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Serialization;

namespace FlickerVoid.EngineLegacy.Animation.Characters;

/// <summary>
/// Reads character files laid over the files they extend, object by object (a list or a value replaces the one beneath), and finds
/// and resets what a file changes from its parents.
/// </summary>
public sealed class CharacterFiles
{
    private const string ExtendsProperty = "extends";

    private static readonly JsonElement Nothing = JsonElement.Parse("{}");

    private readonly Func<string, JsonObject?> _read;

    /// <param name="read">Reads a character file's own JSON by its content path; null when there is none.</param>
    public CharacterFiles(Func<string, JsonObject?> read)
    {
        _read = read;
    }

    /// <summary>Reads character files from the content folder.</summary>
    public CharacterFiles(IContentManager content)
        : this(path => ReadContent(content, path))
    {
    }

    /// <summary>The character at <paramref name="path"/> with everything it extends beneath it.</summary>
    public CharacterFile Read(string path)
    {
        JsonElement merged = Merge(path);
        CharacterFile? file;
        try
        {
            file = merged.Deserialize(AnimationJsonContext.Default.CharacterFile);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"{path} is not a character: {exception.Message}", exception);
        }

        return file ?? throw new InvalidDataException($"{path} holds no character.");
    }

    /// <summary>The values the file at <paramref name="path"/> sets differently from what it extends, in the file's order; none when it extends nothing.</summary>
    public IReadOnlyList<CharacterChange> FindChanges(string path)
    {
        JsonObject own = ReadOwn(path);
        string? parent = GetExtends(own);
        List<CharacterChange> changes = [];
        if (parent is null)
        {
            return changes;
        }

        JsonElement under = Merge(parent);
        JsonElement over = ToElement(own);
        foreach (JsonProperty property in over.EnumerateObject())
        {
            if (IsFileProperty(property.Name))
            {
                continue;
            }

            if (property.Value.ValueKind == JsonValueKind.Object && !under.TryGetProperty(property.Name, out _))
            {
                // A section the parents leave out: each of its entries is a change of its own, so each can be reset alone.
                foreach (JsonProperty entry in property.Value.EnumerateObject())
                {
                    AddChanges(changes, [property.Name, entry.Name], Nothing, entry);
                }

                continue;
            }

            AddChanges(changes, [property.Name], under, property);
        }

        return changes;
    }

    /// <summary>The own JSON of the file at <paramref name="path"/> without <paramref name="change"/>, so it takes what it extends; objects left empty go too.</summary>
    public JsonObject Reset(string path, CharacterChange change)
    {
        JsonObject own = ReadOwn(path);
        JsonObject reset = own.DeepClone().AsObject();
        RemoveAt(reset, change.Path, 0);
        return reset;
    }

    private static void AddChanges(List<CharacterChange> changes, List<string> path, JsonElement under, JsonProperty property)
    {
        if (under.ValueKind != JsonValueKind.Object || !under.TryGetProperty(property.Name, out JsonElement old))
        {
            changes.Add(new CharacterChange(path));
            return;
        }

        if (old.ValueKind != JsonValueKind.Object || property.Value.ValueKind != JsonValueKind.Object)
        {
            if (!JsonElement.DeepEquals(old, property.Value))
            {
                changes.Add(new CharacterChange(path));
            }

            return;
        }

        foreach (JsonProperty inner in property.Value.EnumerateObject())
        {
            List<string> innerPath = [.. path, inner.Name];
            AddChanges(changes, innerPath, old, inner);
        }
    }

    private static bool RemoveAt(JsonObject json, IReadOnlyList<string> path, int step)
    {
        string name = path[step];
        if (step == path.Count - 1)
        {
            json.Remove(name);
        }
        else if (json[name] is JsonObject inner && RemoveAt(inner, path, step + 1))
        {
            json.Remove(name);
        }

        return json.Count == 0;
    }

    private JsonElement Merge(string path)
    {
        List<JsonObject> chain = [];
        HashSet<string> seen = new(StringComparer.Ordinal);
        string? next = path;
        while (next is not null)
        {
            if (!seen.Add(next))
            {
                throw new InvalidDataException($"The character file {next} extends itself.");
            }

            JsonObject own = ReadOwn(next);
            chain.Add(own);
            next = GetExtends(own);
        }

        JsonElement merged = ToElement(chain[^1]);
        for (int index = chain.Count - 2; index >= 0; index--)
        {
            JsonElement over = ToElement(chain[index]);
            merged = JsonMerge.Merge(merged, over);
        }

        return merged;
    }

    private JsonObject ReadOwn(string path)
    {
        JsonObject own = _read(path) ?? throw new FileNotFoundException($"There is no character file {path}.", path);
        if (own[CharacterFile.FormatProperty] is JsonValue value && value.TryGetValue(out int format) && format > CharacterFile.CurrentFormat)
        {
            throw new InvalidDataException($"{path} was written by a newer engine (format {format}; this one reads up to {CharacterFile.CurrentFormat}).");
        }

        return own;
    }

    private static JsonObject? ReadContent(IContentManager content, string path)
    {
        string fullPath = content.GetFullPath(path);
        if (!File.Exists(fullPath))
        {
            return null;
        }

        string text = File.ReadAllText(fullPath);
        JsonNodeOptions nodes = new();
        JsonDocumentOptions document = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        JsonNode? node = JsonNode.Parse(text, nodes, document);
        return node as JsonObject;
    }

    private static string? GetExtends(JsonObject own)
    {
        if (own[ExtendsProperty] is JsonValue value && value.TryGetValue(out string? extends) && extends.Length > 0)
        {
            return extends;
        }

        return null;
    }

    private static bool IsFileProperty(string name)
    {
        return name is ExtendsProperty or CharacterFile.FormatProperty or JsonSchemas.SchemaProperty;
    }

    private static JsonElement ToElement(JsonObject json)
    {
        string text = json.ToJsonString();
        return JsonElement.Parse(text);
    }
}
