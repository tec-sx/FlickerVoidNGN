using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Curves;
using Straylight.Framework.Presentation.Direction.Moods;

namespace Straylight.Editor.Core.Environments;

/// <summary>
/// An environment file's curves as the Day dock edits them: a number curve or a colour curve for each world light value it draws,
/// by the value's name, over a day of 24 hours. Read from and written as the Environment extension reads a <c>.slenv</c>.
/// </summary>
public sealed class EnvironmentCurves
{
    public const float DayHours = 24;

    private const string ValuesKey = "values";
    private const string KeysKey = "keys";

    public Dictionary<string, Curve> Numbers { get; } = new Dictionary<string, Curve>(StringComparer.Ordinal);

    public Dictionary<string, ColorCurve> Colors { get; } = new Dictionary<string, ColorCurve>(StringComparer.Ordinal);

    /// <summary>The curves of the file's text; values that are not the world's light numbers or colours are left out.</summary>
    public static EnvironmentCurves Read(string text)
    {
        EnvironmentCurves curves = new EnvironmentCurves();
        JsonDocumentOptions options = new JsonDocumentOptions();
        options.CommentHandling = JsonCommentHandling.Skip;
        options.AllowTrailingCommas = true;
        JsonNode? root = JsonNode.Parse(text, null, options);
        JsonObject? file = root as JsonObject;
        if (file is null)
        {
            return curves;
        }

        JsonObject? values = file[ValuesKey] as JsonObject;
        if (values is null)
        {
            return curves;
        }

        foreach (KeyValuePair<string, JsonNode?> property in values)
        {
            MoodValueInfo? info = MoodValueInfo.Find(property.Key);
            JsonObject? curve = property.Value as JsonObject;
            if (info is null || curve is null)
            {
                continue;
            }

            JsonArray? keys = curve[KeysKey] as JsonArray;
            if (keys is null)
            {
                continue;
            }

            if (info.IsColor)
            {
                curves.Colors[info.Name] = ReadColor(keys);
            }
            else
            {
                curves.Numbers[info.Name] = ReadNumber(keys);
            }
        }

        return curves;
    }

    /// <summary>Whether the environment has a curve for the value.</summary>
    public bool Draws(string name)
    {
        return Numbers.ContainsKey(name) || Colors.ContainsKey(name);
    }

    public bool Remove(string name)
    {
        bool number = Numbers.Remove(name);
        bool color = Colors.Remove(name);
        return number || color;
    }

    /// <summary>Writes every curve's value at the hour into the values, leaving the values it draws no curve for alone.</summary>
    public void Apply(float hour, MoodValueSet values)
    {
        foreach (KeyValuePair<string, Curve> number in Numbers)
        {
            float value = number.Value.Evaluate(hour, DayHours);
            values.SetNumber(number.Key, value);
        }

        foreach (KeyValuePair<string, ColorCurve> color in Colors)
        {
            Vector3 value = color.Value.Evaluate(hour, DayHours);
            values.SetColor(color.Key, value);
        }
    }

    /// <summary>The file's text: the values in the order the mood lists them, each key as the extension reads it.</summary>
    public string Write()
    {
        StringBuilder text = new StringBuilder();
        text.Append("{\n  \"values\": {");
        bool first = true;
        for (int index = 0; index < MoodValueInfo.All.Count; index++)
        {
            MoodValueInfo info = MoodValueInfo.All[index];
            Curve? number;
            ColorCurve? color;
            if (Numbers.TryGetValue(info.Name, out number))
            {
                StartValue(text, info.Name, first);
                WriteNumber(text, number);
                first = false;
            }
            else if (Colors.TryGetValue(info.Name, out color))
            {
                StartValue(text, info.Name, first);
                WriteColor(text, color);
                first = false;
            }
        }

        if (!first)
        {
            text.Append("\n  ");
        }

        text.Append("}\n}\n");
        return text.ToString();
    }

    private static Curve ReadNumber(JsonArray keys)
    {
        List<CurveKey> read = new List<CurveKey>();
        for (int index = 0; index < keys.Count; index++)
        {
            JsonObject? item = keys[index] as JsonObject;
            if (item is null)
            {
                continue;
            }

            CurveKey key = new CurveKey();
            key.Time = ReadFloat(item["time"], 0);
            key.Value = ReadFloat(item["value"], 0);
            key.Mode = ReadMode(item["ease"]);
            key.In = ReadFloat(item["in"], 0);
            key.Out = ReadFloat(item["out"], 0);
            read.Add(key);
        }

        return new Curve(read);
    }

    private static ColorCurve ReadColor(JsonArray keys)
    {
        List<ColorKey> read = new List<ColorKey>();
        for (int index = 0; index < keys.Count; index++)
        {
            JsonObject? item = keys[index] as JsonObject;
            if (item is null)
            {
                continue;
            }

            JsonArray? value = item["value"] as JsonArray;
            if (value is null || value.Count < 3)
            {
                continue;
            }

            ColorKey key = new ColorKey();
            key.Time = ReadFloat(item["time"], 0);
            float red = ReadFloat(value[0], 0);
            float green = ReadFloat(value[1], 0);
            float blue = ReadFloat(value[2], 0);
            key.Color = new Vector3(red, green, blue);
            key.Mode = ReadMode(item["ease"]);
            read.Add(key);
        }

        return new ColorCurve(read);
    }

    private static float ReadFloat(JsonNode? node, float fallback)
    {
        JsonValue? value = node as JsonValue;
        double number;
        if (value is not null && value.TryGetValue(out number))
        {
            return (float)number;
        }

        return fallback;
    }

    private static CurveMode ReadMode(JsonNode? node)
    {
        JsonValue? value = node as JsonValue;
        string? name;
        if (value is null || !value.TryGetValue(out name) || name is null)
        {
            return CurveMode.Smooth;
        }

        CurveMode mode;
        if (Enum.TryParse(name, true, out mode))
        {
            return mode;
        }

        return CurveMode.Smooth;
    }

    private static void StartValue(StringBuilder text, string name, bool first)
    {
        if (!first)
        {
            text.Append(',');
        }

        text.Append("\n    \"");
        text.Append(name);
        text.Append("\": { \"keys\": [");
    }

    private static void WriteNumber(StringBuilder text, Curve curve)
    {
        IReadOnlyList<CurveKey> keys = curve.Keys;
        for (int index = 0; index < keys.Count; index++)
        {
            CurveKey key = keys[index];
            StartKey(text, index, key.Time);
            AppendNumber(text, key.Value);
            AppendEase(text, key.Mode);
            if (key.Mode == CurveMode.Free)
            {
                text.Append(", \"in\": ");
                AppendNumber(text, key.In);
                text.Append(", \"out\": ");
                AppendNumber(text, key.Out);
            }

            text.Append(" }");
        }

        text.Append(" ] }");
    }

    private static void WriteColor(StringBuilder text, ColorCurve curve)
    {
        IReadOnlyList<ColorKey> keys = curve.Keys;
        for (int index = 0; index < keys.Count; index++)
        {
            ColorKey key = keys[index];
            StartKey(text, index, key.Time);
            text.Append('[');
            AppendNumber(text, key.Color.X);
            text.Append(", ");
            AppendNumber(text, key.Color.Y);
            text.Append(", ");
            AppendNumber(text, key.Color.Z);
            text.Append(']');
            AppendEase(text, key.Mode);
            text.Append(" }");
        }

        text.Append(" ] }");
    }

    private static void StartKey(StringBuilder text, int index, float time)
    {
        if (index > 0)
        {
            text.Append(',');
        }

        text.Append(" { \"time\": ");
        AppendNumber(text, time);
        text.Append(", \"value\": ");
    }

    private static void AppendEase(StringBuilder text, CurveMode mode)
    {
        if (mode == CurveMode.Smooth)
        {
            return;
        }

        string name = mode.ToString().ToLowerInvariant();
        text.Append(", \"ease\": \"");
        text.Append(name);
        text.Append('"');
    }

    private static void AppendNumber(StringBuilder text, float value)
    {
        double rounded = Math.Round(value, 4);
        string written = rounded.ToString("0.####", CultureInfo.InvariantCulture);
        text.Append(written);
    }
}
