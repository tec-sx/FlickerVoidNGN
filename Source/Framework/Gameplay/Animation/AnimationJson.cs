using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation;

/// <summary>Reading the animation files' JSON by hand: numbers, vectors as arrays, names and switches, each with its default when left out.</summary>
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

    public static float ReadFloat(JsonElement data, string name, float fallback)
    {
        JsonElement value;
        if (data.ValueKind == JsonValueKind.Object && data.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.Number)
        {
            return value.GetSingle();
        }

        return fallback;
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

    public static bool ReadBool(JsonElement data, string name, bool fallback)
    {
        JsonElement value;
        if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty(name, out value))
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

    public static float? ReadOptionalFloat(JsonElement data, string name)
    {
        JsonElement value;
        if (data.ValueKind == JsonValueKind.Object && data.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.Number)
        {
            return value.GetSingle();
        }

        return null;
    }

    public static bool TryGetObject(JsonElement data, string name, out JsonElement value)
    {
        if (data.ValueKind == JsonValueKind.Object && data.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.Object)
        {
            return true;
        }

        value = default;
        return false;
    }

    public static bool TryGetArray(JsonElement data, string name, out JsonElement value)
    {
        if (data.ValueKind == JsonValueKind.Object && data.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.Array)
        {
            return true;
        }

        value = default;
        return false;
    }

    /// <summary>A vector written as an array of three numbers; the fallback when the property is missing or not one.</summary>
    public static Vector3 ReadVector3(JsonElement data, string name, Vector3 fallback)
    {
        JsonElement value;
        if (!TryGetArray(data, name, out value))
        {
            return fallback;
        }

        return ToVector3(value, fallback);
    }

    public static Vector3 ToVector3(JsonElement value, Vector3 fallback)
    {
        Span<float> numbers = stackalloc float[3];
        if (!ReadNumbers(value, numbers))
        {
            return fallback;
        }

        return new Vector3(numbers[0], numbers[1], numbers[2]);
    }

    public static Vector2 ReadVector2(JsonElement data, string name, Vector2 fallback)
    {
        JsonElement value;
        Span<float> numbers = stackalloc float[2];
        if (!TryGetArray(data, name, out value) || !ReadNumbers(value, numbers))
        {
            return fallback;
        }

        return new Vector2(numbers[0], numbers[1]);
    }

    public static Vector4 ReadVector4(JsonElement data, string name, Vector4 fallback)
    {
        JsonElement value;
        Span<float> numbers = stackalloc float[4];
        if (!TryGetArray(data, name, out value) || !ReadNumbers(value, numbers))
        {
            return fallback;
        }

        return new Vector4(numbers[0], numbers[1], numbers[2], numbers[3]);
    }

    /// <summary>A rotation written as an array of x, y, z and w.</summary>
    public static Quaternion ReadQuaternion(JsonElement data, string name, Quaternion fallback)
    {
        JsonElement value;
        Span<float> numbers = stackalloc float[4];
        if (!TryGetArray(data, name, out value) || !ReadNumbers(value, numbers))
        {
            return fallback;
        }

        return new Quaternion(numbers[0], numbers[1], numbers[2], numbers[3]);
    }

    /// <summary>Fills the span from an array of exactly as many numbers.</summary>
    public static bool ReadNumbers(JsonElement value, Span<float> numbers)
    {
        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() != numbers.Length)
        {
            return false;
        }

        int index = 0;
        foreach (JsonElement item in value.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Number)
            {
                return false;
            }

            numbers[index] = item.GetSingle();
            index++;
        }

        return true;
    }

    public static float[] ReadFloatArray(JsonElement data, string name)
    {
        JsonElement value;
        if (!TryGetArray(data, name, out value))
        {
            return Array.Empty<float>();
        }

        float[] numbers = new float[value.GetArrayLength()];
        int index = 0;
        foreach (JsonElement item in value.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.Number)
            {
                numbers[index] = item.GetSingle();
            }

            index++;
        }

        return numbers;
    }

    public static List<string> ReadStrings(JsonElement data, string name)
    {
        List<string> names = new List<string>();
        JsonElement value;
        if (!TryGetArray(data, name, out value))
        {
            return names;
        }

        foreach (JsonElement item in value.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String)
            {
                names.Add(item.GetString()!);
            }
        }

        return names;
    }

    /// <summary>An object of numbers by name, such as a mask's weights.</summary>
    public static Dictionary<string, float> ReadFloatMap(JsonElement data, string name)
    {
        Dictionary<string, float> map = new Dictionary<string, float>(StringComparer.Ordinal);
        JsonElement value;
        if (!TryGetObject(data, name, out value))
        {
            return map;
        }

        foreach (JsonProperty property in value.EnumerateObject())
        {
            if (property.Value.ValueKind == JsonValueKind.Number)
            {
                map[property.Name] = property.Value.GetSingle();
            }
        }

        return map;
    }

    public static Dictionary<string, string> ReadStringMap(JsonElement data, string name)
    {
        Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.Ordinal);
        JsonElement value;
        if (!TryGetObject(data, name, out value))
        {
            return map;
        }

        foreach (JsonProperty property in value.EnumerateObject())
        {
            if (property.Value.ValueKind == JsonValueKind.String)
            {
                map[property.Name] = property.Value.GetString()!;
            }
        }

        return map;
    }

    /// <summary>The index of the name among the choices, ignoring case; the fallback when the property is missing or names none of them.</summary>
    public static int ReadChoice(JsonElement data, string name, string[] choices, int fallback)
    {
        string? text = ReadOptionalString(data, name);
        if (text is null)
        {
            return fallback;
        }

        return FindChoice(text, choices, fallback);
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
