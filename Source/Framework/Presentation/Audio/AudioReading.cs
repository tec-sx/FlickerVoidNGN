using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Straylight.Engine.Managers.Sound;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Presentation.Audio;

/// <summary>
/// Reading audio files' JSON and audio kinds' scene entries by hand, each value with its default when left out: Audio's sound and
/// mix files, and what extensions read the same way, such as the music's arrangements.
/// </summary>
public static class AudioReading
{
    private static readonly JsonDocumentOptions Options = CreateOptions();

    private static readonly string[] BusNames = new string[] { "master", "music", "ambience", "effects", "dialogue", "interface" };

    /// <summary>Parses a whole file, comments and trailing commas allowed; a file that is not JSON throws <see cref="InvalidDataException"/>.</summary>
    public static JsonDocument Parse(Stream file, string path)
    {
        try
        {
            return JsonDocument.Parse(file, Options);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException(path + " is not valid JSON: " + exception.Message, exception);
        }
    }

    public static float ReadNumber(JsonElement data, ReadOnlySpan<byte> name, float fallback)
    {
        JsonElement value;
        if (data.ValueKind == JsonValueKind.Object && data.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.Number)
        {
            return value.GetSingle();
        }

        return fallback;
    }

    public static double ReadDouble(JsonElement data, ReadOnlySpan<byte> name, double fallback)
    {
        JsonElement value;
        if (data.ValueKind == JsonValueKind.Object && data.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.Number)
        {
            return value.GetDouble();
        }

        return fallback;
    }

    public static int ReadInt(JsonElement data, ReadOnlySpan<byte> name, int fallback)
    {
        JsonElement value;
        int read;
        if (data.ValueKind == JsonValueKind.Object && data.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out read))
        {
            return read;
        }

        return fallback;
    }

    public static bool ReadSwitch(JsonElement data, ReadOnlySpan<byte> name, bool fallback)
    {
        JsonElement value;
        if (data.ValueKind == JsonValueKind.Object && data.TryGetProperty(name, out value) && (value.ValueKind == JsonValueKind.True || value.ValueKind == JsonValueKind.False))
        {
            return value.GetBoolean();
        }

        return fallback;
    }

    public static string ReadText(JsonElement data, ReadOnlySpan<byte> name, string fallback)
    {
        JsonElement value;
        if (data.ValueKind == JsonValueKind.Object && data.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.String)
        {
            return value.GetString()!;
        }

        return fallback;
    }

    /// <summary>The texts of an array of strings; others in it are skipped.</summary>
    public static void ReadTexts(JsonElement data, ReadOnlySpan<byte> name, List<string> into)
    {
        JsonElement value;
        if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty(name, out value) || value.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (JsonElement item in value.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String)
            {
                into.Add(item.GetString()!);
            }
        }
    }

    /// <summary>The tag named, declared if it was not; none when the name is left out or empty.</summary>
    public static Tag ReadTag(JsonElement data, ReadOnlySpan<byte> name, TagRegistry tags)
    {
        string text = ReadText(data, name, "");
        if (text.Length == 0)
        {
            return Tag.None;
        }

        return tags.Declare(text);
    }

    public static void ReadTags(JsonElement data, ReadOnlySpan<byte> name, TagRegistry tags, List<Tag> into)
    {
        JsonElement value;
        if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty(name, out value) || value.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (JsonElement item in value.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String && item.GetString()!.Length > 0)
            {
                into.Add(tags.Declare(item.GetString()!));
            }
        }
    }

    /// <summary>A bus by its name (<c>music</c>, <c>ambience</c>, <c>effects</c>, <c>dialogue</c>, <c>interface</c>), the fallback when left out; false for a name that is none of them.</summary>
    public static bool TryReadBus(JsonElement data, ReadOnlySpan<byte> name, AudioBusType fallback, out AudioBusType bus)
    {
        bus = fallback;
        string text = ReadText(data, name, "");
        if (text.Length == 0)
        {
            return true;
        }

        for (int i = 0; i < BusNames.Length; i++)
        {
            if (string.Equals(BusNames[i], text, StringComparison.OrdinalIgnoreCase))
            {
                bus = (AudioBusType)i;
                return true;
            }
        }

        return false;
    }

    public static string GetBusName(AudioBusType bus)
    {
        return BusNames[(int)bus];
    }

    public static bool IsArray(JsonElement data, ReadOnlySpan<byte> name, out JsonElement value)
    {
        if (data.ValueKind == JsonValueKind.Object && data.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.Array)
        {
            return true;
        }

        value = default;
        return false;
    }

    private static JsonDocumentOptions CreateOptions()
    {
        JsonDocumentOptions options = new JsonDocumentOptions();
        options.CommentHandling = JsonCommentHandling.Skip;
        options.AllowTrailingCommas = true;
        return options;
    }
}
