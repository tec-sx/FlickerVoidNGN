using System;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Scenes;
using Straylight.Framework.Texts;

namespace Straylight.Kits.Interaction;

/// <summary>Reads the small values of the kit's scene kinds.</summary>
internal static class KindReading
{
    public static bool ReadSwitch(JsonElement item, ReadOnlySpan<byte> name, bool fallback)
    {
        JsonElement value;
        if (!item.TryGetProperty(name, out value))
        {
            return fallback;
        }

        if (value.ValueKind == JsonValueKind.True)
        {
            return true;
        }

        if (value.ValueKind == JsonValueKind.False)
        {
            return false;
        }

        return fallback;
    }

    public static float ReadNumber(JsonElement item, ReadOnlySpan<byte> name, float fallback)
    {
        JsonElement value;
        if (item.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.Number)
        {
            return value.GetSingle();
        }

        return fallback;
    }

    public static string? ReadText(JsonElement item, ReadOnlySpan<byte> name)
    {
        JsonElement value;
        if (item.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.String)
        {
            return value.GetString();
        }

        return null;
    }

    /// <summary>The definition named by the item's <c>definition</c> tag, or null with the problem told.</summary>
    public static T? ReadDefinition<T>(JsonElement item, DefinitionLibrary definitions, SceneContext context, int row, string kind) where T : Definition
    {
        string? name = ReadText(item, "definition"u8);
        if (name is null)
        {
            context.Problem(row, "its " + kind + " names no definition.");
            return null;
        }

        Tag id;
        T? definition = null;
        if (!context.Tags.TryGet(name, out id) || !definitions.TryGet<T>(id, out definition))
        {
            context.Problem(row, "its " + kind + "'s definition '" + name + "' is not among the data read.");
            return null;
        }

        return definition;
    }

    /// <summary>The entity named by the id of the item's key, resolved in the scene; none when not written.</summary>
    public static Entity ReadEntity(JsonElement item, ReadOnlySpan<byte> name, SceneContext context, int row)
    {
        string? text = ReadText(item, name);
        EntityId id;
        if (text is null || !EntityId.TryParse(text, out id))
        {
            return Entity.None;
        }

        return context.Resolve(row, id);
    }

    public static void WriteText(Utf8JsonWriter writer, string name, LocalizedText text)
    {
        writer.WriteStartObject(name);
        writer.WriteString("key", text.Key);
        writer.WriteString("text", text.Text);
        if (text.Note is not null)
        {
            writer.WriteString("note", text.Note);
        }

        writer.WriteEndObject();
    }
}
