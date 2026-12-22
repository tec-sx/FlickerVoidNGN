using System.Collections.Generic;
using System.Text.Json;
using Straylight.Framework.Curves;
using Straylight.Framework.Presentation.Direction.Moods;
using Straylight.Framework.Reading;

namespace Straylight.Extensions.Presentation.Environment;

/// <summary>
/// A place's light over the 24 hours of its day, read from a <c>.slenv</c> file: <c>{ "values": { "sunIntensity": { "keys": [ {
/// "time": 6, "value": 0 }, { "time": 12, "value": 3 } ] }, "fogColor": { "keys": [ { "time": 18, "value": [0.9, 0.6, 0.4] } ] } }
/// }</c>, each a curve over the hours, wrapping round from the last key to the first (a colour three curves). Only the world's light
/// is the environment's: a value of the lens, a direction (the sun's path turns them) or a choice is told and left out. Pattern:
/// Flyweight.
/// </summary>
public sealed class EnvironmentFile
{
    public const string Extension = ".slenv";

    /// <summary>The curves' period: a day.</summary>
    public const float Hours = 24;

    public readonly string Path;

    private readonly int[] _values;
    private readonly int[] _offsets;
    private readonly Curve[] _curves;

    private EnvironmentFile(string path, int[] values, int[] offsets, Curve[] curves)
    {
        Path = path;
        _values = values;
        _offsets = offsets;
        _curves = curves;
    }

    /// <summary>How many mood values it names.</summary>
    public int Count
    {
        get
        {
            return _values.Length;
        }
    }

    public int GetValue(int index)
    {
        return _values[index];
    }

    /// <summary>Sets the values it names on the row to their curves' at the hour.</summary>
    public void Sample(float hour, float[] numbers)
    {
        for (int i = 0; i < _curves.Length; i++)
        {
            numbers[_offsets[i]] = _curves[i].Evaluate(hour);
        }
    }

    public static EnvironmentFile Read(JsonElement root, string path, List<string> problems)
    {
        List<int> values = new List<int>();
        List<int> offsets = new List<int>();
        List<Curve> curves = new List<Curve>();
        FieldReader fields = FieldReader.ForFile(root, path, problems);
        FieldReader all = fields.Inside("values"u8);
        if (all.IsObject)
        {
            foreach (JsonProperty property in all.Data.EnumerateObject())
            {
                string name = property.Name;
                int value = MoodValues.Find(name);
                string where = path + ": " + name;
                if (value < 0)
                {
                    problems.Add(where + " is no value of the mood, so it is left out.");
                    continue;
                }

                if (MoodValues.GetOwner(value) != MoodOwnerType.World)
                {
                    problems.Add(where + " is the lens's, not the world's light, so it is left out.");
                    continue;
                }

                MoodValueKindType kind = MoodValues.GetKind(value);
                if (kind != MoodValueKindType.Number && kind != MoodValueKindType.Color)
                {
                    problems.Add(where + " is neither a number nor a colour, so it is left out.");
                    continue;
                }

                int width = MoodValues.GetWidth(value);
                Curve[] read = new Curve[width];
                FieldReader curve = all.Over(property.Value, where);
                MoodCurves.Read(curve, value, Hours, read);
                int offset = MoodValues.GetOffset(value);
                values.Add(value);
                for (int i = 0; i < width; i++)
                {
                    offsets.Add(offset + i);
                    curves.Add(read[i]);
                }
            }
        }
        else
        {
            problems.Add(path + " has no values.");
        }

        fields.TellUnread();

        return new EnvironmentFile(path, values.ToArray(), offsets.ToArray(), curves.ToArray());
    }
}
