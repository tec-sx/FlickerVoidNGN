using System.Text.Json.Nodes;

using Straylight.Editor.Core.Music;
using Straylight.Editor.Music.Files;

namespace Straylight.Editor.Core.Tests.Music;

public sealed class LayerHoursTests
{
    [Fact]
    public void ReadsTheHoursALayerSoundsFromItsTimeConditions()
    {
        LayerHours.GetHours(null).Should().Equal(new HourSpan(0, 24));
        LayerHours.GetHours(Hours("all", ("greaterOrEqual", 18))).Should().Equal(new HourSpan(18, 24));
        LayerHours.GetHours(Hours("all", ("greaterOrEqual", 6), ("less", 19))).Should().Equal(new HourSpan(6, 19));
        LayerHours.GetHours(Hours("any", ("greaterOrEqual", 19), ("less", 6))).Should().Equal(new HourSpan(0, 6), new HourSpan(19, 24));
    }

    [Fact]
    public void WordsTheHoursALayerPlaysIn()
    {
        LayerHours.Describe([new HourSpan(0, 24)]).Should().BeEmpty("all day needs no words");
        LayerHours.Describe([new HourSpan(18, 24)]).Should().Be("From 18:00");
        LayerHours.Describe([new HourSpan(0, 6)]).Should().Be("Until 06:00");
        LayerHours.Describe([new HourSpan(8, 17)]).Should().Be("08:00 to 17:00");
        LayerHours.Describe([new HourSpan(0, 6), new HourSpan(22, 24)]).Should().Be("22:00 to 06:00", "a night goes over midnight");
        LayerHours.Describe([new HourSpan(2, 4), new HourSpan(8, 10)]).Should().Be("Some hours");
        LayerHours.Describe([]).Should().Be("Never");
    }

    private static JsonNode Hours(string mode, params (string Compare, int Hour)[] tests)
    {
        JsonArray conditions = new JsonArray();
        foreach ((string compare, int hour) in tests)
        {
            JsonObject test = new JsonObject();
            test["type"] = "fact";
            test["fact"] = "Time.Hour";
            test["compare"] = compare;
            test["value"] = hour;
            conditions.Add(test);
        }

        JsonObject set = new JsonObject();
        set["mode"] = mode;
        set["conditions"] = conditions;
        return set;
    }
}
