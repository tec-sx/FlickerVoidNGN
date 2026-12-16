using System.Text.Json.Nodes;

namespace Straylight.Editor.Core.Music;

/// <summary>The hours of the day a layer keeps, read from its <c>Time.Hour</c> conditions, and how the editor words them.</summary>
public static class LayerHours
{
    public const double DayHours = 24;

    /// <summary>The fact the day's hour is told to, by the Environment extension.</summary>
    public const string HourFact = "Time.Hour";

    /// <summary>The spans of whole hours the conditions hold through; the whole day when they don't read the hour.</summary>
    public static IReadOnlyList<HourSpan> GetHours(JsonNode? when)
    {
        int hours = (int)DayHours;
        JsonArray? conditions = when as JsonArray;
        bool all = true;
        if (when is JsonObject set)
        {
            all = !string.Equals(ReadText(set["mode"]), "any", StringComparison.OrdinalIgnoreCase);
            conditions = set["conditions"] as JsonArray;
        }

        bool[] held = new bool[hours];
        Array.Fill(held, all);
        bool read = false;
        foreach (JsonNode? test in conditions ?? [])
        {
            if (test is not JsonObject fact || ReadText(fact["type"]) != "fact" || ReadText(fact["fact"]) != HourFact)
            {
                continue;
            }

            string compare = ReadText(fact["compare"]) ?? "equal";
            double value = ReadNumber(fact["value"]);
            read = true;
            for (int hour = 0; hour < hours; hour++)
            {
                bool passes = Test(compare, hour, value);
                held[hour] = all ? held[hour] && passes : held[hour] || passes;
            }
        }

        if (!read)
        {
            Array.Fill(held, true);
        }

        List<HourSpan> spans = [];
        for (int hour = 0; hour < hours; hour++)
        {
            if (!held[hour])
            {
                continue;
            }

            int end = hour;
            while (end < hours && held[end])
            {
                end++;
            }

            spans.Add(new HourSpan(hour, end));
            hour = end;
        }

        return spans;
    }

    /// <summary>The hours in words: empty for the whole day, "From 18:00", "Until 06:00", "08:00 to 17:00", a night over midnight, or "Some hours".</summary>
    public static string Describe(IReadOnlyList<HourSpan> spans)
    {
        if (spans.Count == 0)
        {
            return "Never";
        }

        if (spans.Count == 1)
        {
            HourSpan span = spans[0];
            if (span.On <= 0 && span.Off >= DayHours)
            {
                return string.Empty;
            }

            if (span.Off >= DayHours)
            {
                return $"From {WordHour(span.On)}";
            }

            if (span.On <= 0)
            {
                return $"Until {WordHour(span.Off)}";
            }

            return $"{WordHour(span.On)} to {WordHour(span.Off)}";
        }

        if (spans.Count == 2 && spans[0].On <= 0 && spans[1].Off >= DayHours)
        {
            return $"{WordHour(spans[1].On)} to {WordHour(spans[0].Off)}";
        }

        return "Some hours";
    }

    private static double ReadNumber(JsonNode? node)
    {
        if (node is not JsonValue value)
        {
            return 0;
        }

        if (value.TryGetValue(out double number))
        {
            return number;
        }

        if (value.TryGetValue(out int whole))
        {
            return whole;
        }

        return 0;
    }

    private static string? ReadText(JsonNode? node)
    {
        if (node is JsonValue value && value.TryGetValue(out string? text))
        {
            return text;
        }

        return null;
    }

    private static bool Test(string compare, double hour, double value)
    {
        return compare switch
        {
            "notEqual" => hour != value,
            "less" => hour < value,
            "lessOrEqual" => hour <= value,
            "greater" => hour > value,
            "greaterOrEqual" => hour >= value,
            _ => hour == value,
        };
    }

    private static string WordHour(double hour) => $"{(int)hour:00}:00";
}
