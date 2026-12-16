using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace Straylight.Editor.Scenes;

/// <summary>One entity of a scene file as the editor edits it: its entry in the file, read and written in place.</summary>
public sealed class SceneEntity
{
    public const string IdKey = "id";
    public const string NameKey = "name";
    public const string ParentKey = "parent";

    public readonly JsonObject Entry;

    public SceneEntity(JsonObject entry)
    {
        Entry = entry;
    }

    public string Id
    {
        get { return ReadText(IdKey); }
    }

    /// <summary>The entity's name, or its id when it has none.</summary>
    public string Name
    {
        get
        {
            string name = ReadText(NameKey);
            if (name.Length == 0)
            {
                return Id;
            }

            return name;
        }
    }

    /// <summary>The id of the entity it hangs under, empty for a root.</summary>
    public string ParentId
    {
        get { return ReadText(ParentKey); }
    }

    /// <summary>The names of its components, as they stand in the file.</summary>
    public List<string> GetComponents()
    {
        List<string> components = new List<string>();
        foreach (KeyValuePair<string, JsonNode?> property in Entry)
        {
            if (IsComponent(property.Key))
            {
                components.Add(property.Key);
            }
        }

        return components;
    }

    public static bool IsComponent(string key)
    {
        return !string.Equals(key, IdKey, StringComparison.Ordinal)
            && !string.Equals(key, NameKey, StringComparison.Ordinal)
            && !string.Equals(key, ParentKey, StringComparison.Ordinal);
    }

    private string ReadText(string key)
    {
        JsonNode? node = Entry[key];
        if (node is null)
        {
            return string.Empty;
        }

        JsonValue? value = node as JsonValue;
        string? text;
        if (value is null || !value.TryGetValue(out text) || text is null)
        {
            return string.Empty;
        }

        return text;
    }
}
