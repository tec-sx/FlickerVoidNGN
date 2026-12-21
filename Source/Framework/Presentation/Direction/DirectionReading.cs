using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Curves;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;

namespace Straylight.Framework.Presentation.Direction;

/// <summary>What Direction's files and kinds share beyond <see cref="FieldReader"/>: parsing, curves and writing.</summary>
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

    /// <summary>
    /// The curves of <c>{ "keys": [ { "time": 0, "value": 1, "ease": "smooth" } ] }</c>, one for each number a key's value holds
    /// (<paramref name="curves"/> long: a colour's three); a key whose value is not that many numbers is told and left out.
    /// </summary>
    public static void ReadCurves(JsonElement data, float period, Curve[] curves, float lowest, float highest, string where, List<string> problems)
    {
        int width = curves.Length;
        List<CurveKey>[] keys = new List<CurveKey>[width];
        for (int i = 0; i < width; i++)
        {
            keys[i] = new List<CurveKey>();
        }

        FieldReader fields = FieldReader.ForFile(data, where, problems);
        JsonElement list;
        if (fields.TryGetList("keys"u8, out list))
        {
            Span<float> numbers = stackalloc float[4];
            Span<float> values = numbers.Slice(0, width);
            foreach (JsonElement item in list.EnumerateArray())
            {
                FieldReader keyFields = fields.Over(item, where + "'s key");
                float time = keyFields.Number("time"u8, float.NaN);
                if (float.IsNaN(time) || !ReadKeyValue(keyFields, values, lowest, highest))
                {
                    problems.Add(where + ": a key has no time or no value of " + width + " numbers, so it is left out.");
                    continue;
                }

                CurveKeyType type;
                if (!TryReadKeyType(keyFields, out type))
                {
                    problems.Add(where + ": a key's ease is none of smooth, linear, constant and free, so it is smooth.");
                }

                float into = keyFields.Number("in"u8, 0);
                float outOf = keyFields.Number("out"u8, 0);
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

    // A number key's value is held between the least and the most; a colour's three numbers only need to be finite.
    private static bool ReadKeyValue(FieldReader key, Span<float> values, float lowest, float highest)
    {
        JsonElement value;
        if (!key.TryGet("value"u8, out value))
        {
            return false;
        }

        if (values.Length == 1 && value.ValueKind == JsonValueKind.Number)
        {
            values[0] = key.Number("value"u8, float.NaN, lowest, highest);
            return !float.IsNaN(values[0]);
        }

        return FieldReader.TryReadNumbers(value, values);
    }

    private static bool TryReadKeyType(FieldReader key, out CurveKeyType type)
    {
        type = CurveKeyType.Smooth;
        string text = key.Text("ease"u8, "");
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
