using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Curves;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Presentation.Direction;

/// <summary>Reading Direction's files and its kinds' scene entries by hand, each value with its default when left out.</summary>
internal static class DirectionReading
{
    private static readonly JsonDocumentOptions Options = CreateOptions();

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

    /// <summary>A number held between the least and the most; the fallback when left out.</summary>
    public static float ReadNumber(JsonElement data, ReadOnlySpan<byte> name, float fallback, float least, float most)
    {
        float value = ReadNumber(data, name, fallback);
        return Math.Clamp(value, least, most);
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

    /// <summary>An entity's id written as its sixteen hex digits; none when left out or not an id.</summary>
    public static EntityId ReadId(JsonElement data, ReadOnlySpan<byte> name)
    {
        string text = ReadText(data, name, "");
        EntityId id;
        if (text.Length > 0 && EntityId.TryParse(text, out id))
        {
            return id;
        }

        return EntityId.None;
    }

    public static Vector3 ReadVector(JsonElement data, ReadOnlySpan<byte> name, Vector3 fallback)
    {
        JsonElement value;
        Vector3 read;
        if (data.ValueKind == JsonValueKind.Object && data.TryGetProperty(name, out value) && TryReadVector(value, out read))
        {
            return read;
        }

        return fallback;
    }

    public static bool TryReadVector(JsonElement value, out Vector3 vector)
    {
        Span<float> numbers = stackalloc float[3];
        vector = Vector3.Zero;
        if (!ReadNumbers(value, numbers))
        {
            return false;
        }

        vector = new Vector3(numbers[0], numbers[1], numbers[2]);
        return true;
    }

    /// <summary>A rotation as four numbers, x, y, z and w, made a unit long; the fallback when left out or not four numbers.</summary>
    public static Quaternion ReadRotation(JsonElement data, ReadOnlySpan<byte> name, Quaternion fallback)
    {
        JsonElement value;
        Span<float> numbers = stackalloc float[4];
        if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty(name, out value) || !ReadNumbers(value, numbers))
        {
            return fallback;
        }

        Quaternion rotation = new Quaternion(numbers[0], numbers[1], numbers[2], numbers[3]);
        if (rotation.LengthSquared() < 1e-12f)
        {
            return fallback;
        }

        return Quaternion.Normalize(rotation);
    }

    /// <summary>Numbers of an array of exactly as many as asked for; false for anything else.</summary>
    public static bool ReadNumbers(JsonElement array, Span<float> numbers)
    {
        if (array.ValueKind != JsonValueKind.Array || array.GetArrayLength() != numbers.Length)
        {
            return false;
        }

        int i = 0;
        foreach (JsonElement number in array.EnumerateArray())
        {
            if (number.ValueKind != JsonValueKind.Number)
            {
                return false;
            }

            numbers[i] = number.GetSingle();
            i++;
        }

        return true;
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

    public static bool IsObject(JsonElement data, ReadOnlySpan<byte> name, out JsonElement value)
    {
        if (data.ValueKind == JsonValueKind.Object && data.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.Object)
        {
            return true;
        }

        value = default;
        return false;
    }

    /// <summary>
    /// The curves of <c>{ "keys": [ { "time": 0, "value": 1, "ease": "smooth" } ] }</c>, one for each number a key's value holds
    /// (<paramref name="curves"/> long: a colour's three); a key whose value is not that many numbers is told and left out.
    /// </summary>
    public static void ReadCurves(JsonElement data, float period, Curve[] curves, string where, List<string> problems)
    {
        int width = curves.Length;
        List<CurveKey>[] keys = new List<CurveKey>[width];
        for (int i = 0; i < width; i++)
        {
            keys[i] = new List<CurveKey>();
        }

        JsonElement list;
        if (IsArray(data, "keys"u8, out list))
        {
            Span<float> numbers = stackalloc float[4];
            Span<float> values = numbers.Slice(0, width);
            foreach (JsonElement item in list.EnumerateArray())
            {
                float time = ReadNumber(item, "time"u8, float.NaN);
                if (float.IsNaN(time) || !ReadKeyValue(item, values))
                {
                    problems.Add(where + ": a key has no time or no value of " + width + " numbers, so it is left out.");
                    continue;
                }

                CurveKeyType type;
                if (!TryReadKeyType(item, out type))
                {
                    problems.Add(where + ": a key's ease is none of smooth, linear, constant and free, so it is smooth.");
                }

                float into = ReadNumber(item, "in"u8, 0);
                float outOf = ReadNumber(item, "out"u8, 0);
                for (int i = 0; i < width; i++)
                {
                    CurveKey key = new CurveKey(time, values[i], type);
                    key.In = into;
                    key.Out = outOf;
                    keys[i].Add(key);
                }
            }
        }

        for (int i = 0; i < width; i++)
        {
            curves[i] = new Curve(keys[i].ToArray(), period);
        }
    }

    public static void WriteVector(Utf8JsonWriter writer, string name, Vector3 vector)
    {
        writer.WriteStartArray(name);
        writer.WriteNumberValue(vector.X);
        writer.WriteNumberValue(vector.Y);
        writer.WriteNumberValue(vector.Z);
        writer.WriteEndArray();
    }

    /// <summary>The entity a reference names, none when left out; a reference to nothing loaded is told and gives none.</summary>
    public static Entity ReadEntity(JsonElement data, ReadOnlySpan<byte> name, SceneContext context, int row, string kind, out bool missing)
    {
        missing = false;
        EntityId id = ReadId(data, name);
        if (id.IsNone)
        {
            return Entity.None;
        }

        Entity found = context.Resolve(row, id);
        if (found.IsNone)
        {
            missing = true;
            context.Problem(row, "its " + kind + " names " + id.ToString() + ", which is not loaded.");
        }

        return found;
    }

    /// <summary>The id an entity is written with; none for none.</summary>
    public static void WriteEntity(Utf8JsonWriter writer, string name, Entity entity, EntityNames names)
    {
        if (entity.IsNone)
        {
            return;
        }

        EntityId id = names.GetId(entity);
        if (id.IsNone)
        {
            return;
        }

        writer.WriteString(name, id.ToString());
    }

    private static bool ReadKeyValue(JsonElement item, Span<float> values)
    {
        JsonElement value;
        if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("value"u8, out value))
        {
            return false;
        }

        if (values.Length == 1 && value.ValueKind == JsonValueKind.Number)
        {
            values[0] = value.GetSingle();
            return true;
        }

        return ReadNumbers(value, values);
    }

    private static bool TryReadKeyType(JsonElement item, out CurveKeyType type)
    {
        type = CurveKeyType.Smooth;
        string text = ReadText(item, "ease"u8, "");
        if (text.Length == 0 || string.Equals(text, "smooth", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (string.Equals(text, "linear", StringComparison.OrdinalIgnoreCase))
        {
            type = CurveKeyType.Linear;
            return true;
        }

        if (string.Equals(text, "constant", StringComparison.OrdinalIgnoreCase))
        {
            type = CurveKeyType.Constant;
            return true;
        }

        if (string.Equals(text, "free", StringComparison.OrdinalIgnoreCase))
        {
            type = CurveKeyType.Free;
            return true;
        }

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
