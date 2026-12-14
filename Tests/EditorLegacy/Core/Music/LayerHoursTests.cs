using FlickerVoid.EditorLegacy.Core.Music;
using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Gameplay.Facts;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EditorLegacy.Core.Tests.Music;

public sealed class LayerHoursTests
{
    [Fact]
    public void ReadsTheHoursALayerSoundsFromItsTimeConditions()
    {
        LayerHours.GetHours(new ConditionSet()).Should().Equal(new HourSpan(0, 24));
        LayerHours.GetHours(Hours(ConditionMode.All, (FactCompare.GreaterOrEqual, 18))).Should().Equal(new HourSpan(18, 24));
        LayerHours.GetHours(Hours(ConditionMode.All, (FactCompare.GreaterOrEqual, 6), (FactCompare.Less, 19))).Should().Equal(new HourSpan(6, 19));
        LayerHours.GetHours(Hours(ConditionMode.Any, (FactCompare.GreaterOrEqual, 19), (FactCompare.Less, 6))).Should().Equal(new HourSpan(0, 6), new HourSpan(19, 24));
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

    private static ConditionSet Hours(ConditionMode mode, params (FactCompare Compare, int Hour)[] tests)
    {
        ConditionSet set = new() { Mode = mode };
        foreach ((FactCompare compare, int hour) in tests)
        {
            set.Conditions.Add(new FactCondition { Fact = new Tag("Time.Hour"), Compare = compare, Value = hour });
        }

        return set;
    }
}
