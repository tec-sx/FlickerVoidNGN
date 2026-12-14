using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Gameplay.Facts;
using FlickerVoid.EngineLegacy.Runtime.Loop;

namespace FlickerVoid.EditorLegacy.Core.Music;

/// <summary>The hours of the day a layer keeps, read from its <c>Time.Hour</c> conditions, and how the editor words them.</summary>
public static class LayerHours
{
    public const double DayHours = WorldClock.DayHours;

    /// <summary>The spans of whole hours the conditions hold through; the whole day when they don't read the hour.</summary>
    public static IReadOnlyList<HourSpan> GetHours(ConditionSet when)
    {
        int hours = (int)DayHours;
        bool all = when.Mode == ConditionMode.All;
        bool[] held = new bool[hours];
        Array.Fill(held, all);
        bool read = false;
        foreach (FactCondition test in when.Conditions.OfType<FactCondition>().Where(test => test.Fact.ToString() == WorldClock.HourFact.ToString() && !test.Invert))
        {
            read = true;
            for (int hour = 0; hour < hours; hour++)
            {
                bool passes = test.Compare.Test(hour, test.Value);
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

    private static string WordHour(double hour) => $"{(int)hour:00}:00";
}
