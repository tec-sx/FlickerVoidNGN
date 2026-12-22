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
    private static readonly string[] EaseNames = new string[] { "smooth", "linear", "constant", "free" };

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
    public static void ReadCurves(FieldReader fields, float period, Curve[] curves, float lowest, float highest)
    {
        int width = curves.Length;
        List<CurveKey>[] keys = new List<CurveKey>[width];
        for (int i = 0; i < width; i++)
        {
            keys[i] = new List<CurveKey>();
        }

        JsonElement list;
        if (fields.TryGetList("keys"u8, out list))
        {
            Span<float> numbers = stackalloc float[4];
            Span<float> values = numbers.Slice(0, width);
            foreach (JsonElement item in list.EnumerateArray())
            {
                FieldReader keyFields = fields.Over(item, fields.Where + "'s key");
                float time = keyFields.Number("time"u8, float.NaN);
                if (float.IsNaN(time) || !ReadKeyValue(keyFields, values, lowest, highest))
                {
                    keyFields.TellWhole("has no time or no value of " + width + " numbers, so it is left out.");
                    continue;
                }

                CurveKeyType type = (CurveKeyType)keyFields.Word("ease"u8, EaseNames, (int)CurveKeyType.Smooth);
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

    private static JsonDocumentOptions CreateOptions()
    {
        JsonDocumentOptions options = new JsonDocumentOptions();
        options.CommentHandling = JsonCommentHandling.Skip;
        options.AllowTrailingCommas = true;
        return options;
    }
}
