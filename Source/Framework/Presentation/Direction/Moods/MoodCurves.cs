using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Straylight.Framework.Curves;

namespace Straylight.Framework.Presentation.Direction.Moods;

/// <summary>Reading mood values drawn over time, for whoever lays them in a layer: a file's JSON and a value's curves.</summary>
public static class MoodCurves
{
    /// <summary>The file's JSON, comments and trailing commas allowed; not JSON is an <see cref="InvalidDataException"/>.</summary>
    public static JsonDocument Parse(Stream file, string path)
    {
        return DirectionReading.Parse(file, path);
    }

    /// <summary>
    /// The curves of the mood value's <c>{ "keys": [ { "time": 0, "value": 1, "ease": "smooth" } ] }</c> over the period, one for
    /// each number a key's value holds (<paramref name="curves"/> long: a colour's three); a key that can't be read is told and left
    /// out, and a number key outside the value's range is told and held inside it.
    /// </summary>
    public static void Read(JsonElement data, int value, float period, Curve[] curves, string where, List<string> problems)
    {
        float lowest = MoodValues.GetLowest(value);
        float highest = MoodValues.GetHighest(value);
        DirectionReading.ReadCurves(data, period, curves, lowest, highest, where, problems);
    }
}
