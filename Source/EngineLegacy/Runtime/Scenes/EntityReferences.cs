using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Runtime.Scenes;

/// <summary>
/// The names a component's JSON holds in its <see cref="EntityReferenceAttribute"/> properties, a name or a list of names each: read
/// for checks, rewritten for renames.
/// </summary>
public static class EntityReferences
{
    /// <summary>Whether any of the type's properties names an entity.</summary>
    public static bool HasAny(JsonTypeInfo typeInfo)
    {
        foreach (JsonPropertyInfo property in typeInfo.Properties)
        {
            if (IsReference(property))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The entity names the component's JSON holds, empty ones left out.</summary>
    public static IReadOnlyList<string> Find(JsonTypeInfo typeInfo, JsonElement data)
    {
        List<string> names = [];
        if (data.ValueKind != JsonValueKind.Object)
        {
            return names;
        }

        foreach (JsonPropertyInfo property in typeInfo.Properties)
        {
            if (!IsReference(property) || !data.TryGetProperty(property.Name, out JsonElement value))
            {
                continue;
            }

            if (value.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in value.EnumerateArray())
                {
                    AddName(item, names);
                }
            }
            else
            {
                AddName(value, names);
            }
        }

        return names;
    }

    /// <summary>The component's JSON with every reference to <paramref name="from"/> naming <paramref name="to"/>; null when none named it.</summary>
    public static JsonElement? Rename(JsonTypeInfo typeInfo, JsonElement data, string from, string to)
    {
        if (data.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        JsonObject? renamed = null;
        foreach (JsonPropertyInfo property in typeInfo.Properties)
        {
            if (!IsReference(property) || !data.TryGetProperty(property.Name, out JsonElement value))
            {
                continue;
            }

            if (value.ValueKind == JsonValueKind.Array)
            {
                JsonArray? list = RenameInList(value, from, to);
                if (list is not null)
                {
                    renamed ??= JsonObject.Create(data);
                    renamed![property.Name] = list;
                }
            }
            else if (value.ValueKind == JsonValueKind.String && value.GetString() == from)
            {
                renamed ??= JsonObject.Create(data);
                renamed![property.Name] = to;
            }
        }

        if (renamed is null)
        {
            return null;
        }

        string text = renamed.ToJsonString();
        using JsonDocument document = JsonDocument.Parse(text);
        return document.RootElement.Clone();
    }

    private static void AddName(JsonElement value, List<string> names)
    {
        if (value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 } name)
        {
            names.Add(name);
        }
    }

    /// <summary>The list with <paramref name="from"/> naming <paramref name="to"/>; null when it doesn't name it.</summary>
    private static JsonArray? RenameInList(JsonElement list, string from, string to)
    {
        bool named = false;
        JsonArray renamed = [];
        foreach (JsonElement item in list.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String && item.GetString() == from)
            {
                named = true;
                JsonNode name = JsonValue.Create(to);
                renamed.Add(name);
            }
            else
            {
                JsonNode? copy = JsonNode.Parse(item.GetRawText());
                renamed.Add(copy);
            }
        }

        if (!named)
        {
            return null;
        }

        return renamed;
    }

    private static bool IsReference(JsonPropertyInfo property)
    {
        bool named = property.PropertyType == typeof(string) || property.PropertyType == typeof(List<string>);
        return named && property.AttributeProvider is { } provider && provider.IsDefined(typeof(EntityReferenceAttribute), inherit: true);
    }
}
