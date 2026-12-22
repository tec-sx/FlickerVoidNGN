using System;
using System.IO;
using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation;

/// <summary>Reading the animation files' JSON by hand: the text of a file and the few fields that say how the rest is read.</summary>
internal static class AnimationJson
{
    public static readonly JsonDocumentOptions Options = CreateOptions();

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

    public static JsonDocument Parse(ReadOnlyMemory<byte> text, string path)
    {
        try
        {
            return JsonDocument.Parse(text, Options);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException(path + " is not valid JSON: " + exception.Message, exception);
        }
    }

    public static int ReadInt(JsonElement data, string name, int fallback)
    {
        JsonElement value;
        if (data.ValueKind == JsonValueKind.Object && data.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.Number)
        {
            return value.GetInt32();
        }

        return fallback;
    }

    public static string ReadString(JsonElement data, string name, string fallback)
    {
        JsonElement value;
        if (data.ValueKind == JsonValueKind.Object && data.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.String)
        {
            return value.GetString()!;
        }

        return fallback;
    }

    public static string? ReadOptionalString(JsonElement data, string name)
    {
        JsonElement value;
        if (data.ValueKind == JsonValueKind.Object && data.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.String)
        {
            return value.GetString();
        }

        return null;
    }

    public static int FindChoice(string text, string[] choices, int fallback)
    {
        for (int i = 0; i < choices.Length; i++)
        {
            if (string.Equals(choices[i], text, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return fallback;
    }

    private static JsonDocumentOptions CreateOptions()
    {
        JsonDocumentOptions options = new JsonDocumentOptions();
        options.CommentHandling = JsonCommentHandling.Skip;
        options.AllowTrailingCommas = true;
        return options;
    }
}
