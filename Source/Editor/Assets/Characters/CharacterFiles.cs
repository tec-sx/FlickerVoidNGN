using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

using Straylight.Editor.Assets.Characters.Prototypes;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Gameplay.Character;
using Straylight.Framework.Gameplay.Animation;
using Straylight.Framework.Gameplay.Animation.Actors;

namespace Straylight.Editor.Assets.Characters;

/// <summary>
/// Reads character files laid over the files they extend, object by object (a list or a value replaces the one beneath), as the
/// Framework's actor files do, and finds and resets what a file changes from its parents.
/// </summary>
public sealed class CharacterFiles
{
    private const string ExtendsProperty = "extends";

    private static readonly JsonElement Nothing = JsonElement.Parse("{}");

    private static readonly AnimationTypes Types = new AnimationTypes();

    private readonly Func<string, JsonObject?> _read;

    /// <param name="read">Reads a character file's own JSON by its content path; null when there is none.</param>
    public CharacterFiles(Func<string, JsonObject?> read)
    {
        _read = read;
    }

    /// <summary>The character at <paramref name="path"/> with everything it extends beneath it.</summary>
    public CharacterFile Read(string path)
    {
        JsonElement merged = Merge(path);
        if (merged.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException(path + " holds no character.");
        }

        AnimationReader reader = new AnimationReader(path, null, null, Types);
        ActorFile actor = new ActorFile();
        actor.Read(merged, reader);
        CharacterBlocks blocks = new CharacterBlocks();
        blocks.Read(merged, reader);
        if (reader.Problems.Count > 0)
        {
            throw new InvalidDataException(path + ": " + reader.Problems[0]);
        }

        CharacterPrototype? prototype = null;
        JsonElement settings;
        if (merged.TryGetProperty("prototype", out settings) && settings.ValueKind == JsonValueKind.Object)
        {
            try
            {
                prototype = settings.Deserialize(PrototypeJsonContext.Default.CharacterPrototype);
            }
            catch (JsonException)
            {
                prototype = null;
            }
        }

        return CharacterFile.From(actor, blocks, prototype);
    }

    /// <summary>The values the file at <paramref name="path"/> sets differently from what it extends, in the file's order; none when it extends nothing.</summary>
    public IReadOnlyList<CharacterChange> FindChanges(string path)
    {
        JsonObject own = ReadOwn(path);
        string? parent = GetExtends(own);
        List<CharacterChange> changes = new List<CharacterChange>();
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

            JsonElement found;
            if (property.Value.ValueKind == JsonValueKind.Object && !under.TryGetProperty(property.Name, out found))
            {
                // A section the parents leave out: each of its entries is a change of its own, so each can be reset alone.
                foreach (JsonProperty entry in property.Value.EnumerateObject())
                {
                    List<string> entryPath = new List<string>();
                    entryPath.Add(property.Name);
                    entryPath.Add(entry.Name);
                    AddChanges(changes, entryPath, Nothing, entry);
                }

                continue;
            }

            List<string> top = new List<string>();
            top.Add(property.Name);
            AddChanges(changes, top, under, property);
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
        JsonElement old;
        if (under.ValueKind != JsonValueKind.Object || !under.TryGetProperty(property.Name, out old))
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
            List<string> innerPath = new List<string>(path);
            innerPath.Add(inner.Name);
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
        else
        {
            JsonObject? inner = json[name] as JsonObject;
            if (inner is not null && RemoveAt(inner, path, step + 1))
            {
                json.Remove(name);
            }
        }

        return json.Count == 0;
    }

    private JsonElement Merge(string path)
    {
        List<JsonObject> chain = new List<JsonObject>();
        HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
        string? next = path;
        while (next is not null)
        {
            if (!seen.Add(next))
            {
                throw new InvalidDataException("The character file " + next + " extends itself.");
            }

            JsonObject own = ReadOwn(next);
            chain.Add(own);
            next = GetExtends(own);
        }

        JsonElement merged = ToElement(chain[chain.Count - 1]);
        for (int index = chain.Count - 2; index >= 0; index--)
        {
            JsonElement over = ToElement(chain[index]);
            merged = JsonFiles.Merge(merged, over);
        }

        return merged;
    }

    private JsonObject ReadOwn(string path)
    {
        JsonObject? own = _read(path);
        if (own is null)
        {
            throw new FileNotFoundException("There is no character file " + path + ".", path);
        }

        JsonValue? value = own[ActorFile.FormatProperty] as JsonValue;
        int format;
        if (value is not null && value.TryGetValue(out format) && format > ActorFile.CurrentFormat)
        {
            throw new InvalidDataException(path + " is of format " + format + "; this editor reads up to " + ActorFile.CurrentFormat + ".");
        }

        return own;
    }

    private static string? GetExtends(JsonObject own)
    {
        JsonValue? value = own[ExtendsProperty] as JsonValue;
        string? extends;
        if (value is not null && value.TryGetValue(out extends) && extends.Length > 0)
        {
            return extends;
        }

        return null;
    }

    private static bool IsFileProperty(string name)
    {
        return name == ExtendsProperty || name == ActorFile.FormatProperty || name == "$schema";
    }

    private static JsonElement ToElement(JsonObject json)
    {
        string text = json.ToJsonString();
        return JsonElement.Parse(text);
    }
}
