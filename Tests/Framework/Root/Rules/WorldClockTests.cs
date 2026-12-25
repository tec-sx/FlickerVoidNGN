using Straylight.Framework.Rules;

namespace Straylight.Framework.Tests.Rules;

public class WorldClockTests
{
    [Fact]
    public void RunsAtItsSpeedInGameHoursForEachRealHour()
    {
        WorldClock clock = new WorldClock();
        clock.Set(0, 18f);
        clock.Speed = 24f;

        clock.Update(150f);

        clock.Hour.Should().BeApproximately(19f, 0.0001f);
        clock.Day.Should().Be(0);
    }

    [Fact]
    public void HeldAtSpeedZero()
    {
        WorldClock clock = new WorldClock();
        clock.Set(2, 6f);

        clock.Update(3600f);

        clock.Hour.Should().Be(6f);
        clock.Day.Should().Be(2);
    }

    [Fact]
    public void PassingMidnightStartsTheNextDay()
    {
        WorldClock clock = new WorldClock();
        clock.Set(0, 23.5f);

        clock.Advance(25f);

        clock.Day.Should().Be(2);
        clock.Hour.Should().BeApproximately(0.5f, 0.0001f);
    }

    [Fact]
    public void SettingPastADayCountsTheDays()
    {
        WorldClock clock = new WorldClock();

        clock.Set(1, 30f);

        clock.Day.Should().Be(2);
        clock.Hour.Should().BeApproximately(6f, 0.0001f);
    }

    [Fact]
    public void NeverRunsBack()
    {
        WorldClock clock = new WorldClock();
        clock.Set(3, 12f);

        clock.Advance(-5f);

        clock.Day.Should().Be(3);
        clock.Hour.Should().Be(12f);
    }

    [Fact]
    public void KeepsSmallStepsOverALongEvening()
    {
        WorldClock clock = new WorldClock();
        clock.Set(0, 18f);
        clock.Speed = 1f;

        for (int frame = 0; frame < 60 * 60 * 60; frame++)
        {
            clock.Update(1f / 60f);
        }

        clock.Hour.Should().BeApproximately(19f, 0.001f);
    }

    [Fact]
    public void ASpeedThatIsNoNumberLeavesTheHour()
    {
        WorldClock clock = new WorldClock();
        clock.Set(1, 6f);
        clock.Speed = float.NaN;
        clock.Update(10f);
        clock.Speed = float.PositiveInfinity;
        clock.Update(10f);

        clock.Hour.Should().Be(6f);
        clock.Day.Should().Be(1);
    }

    [Fact]
    public void StaysWithinADayHoweverFarItIsMovedOn()
    {
        WorldClock clock = new WorldClock();
        clock.Set(1, 6f);

        clock.Advance(1e30f);
        float far = clock.Hour;
        clock.Set(1, 23.9999999f);

        far.Should().BeInRange(0f, 23.999998f);
        clock.Hour.Should().BeLessThan(24f);
        clock.Set(2, 50f);
        clock.Day.Should().Be(4);
        clock.Hour.Should().Be(2f);
    }

    [Fact]
    public void CountsTheHoursOfEveryDay()
    {
        WorldClock clock = new WorldClock();
        clock.Set(2, 6.5f);
        double before = clock.TotalHours;

        clock.Advance(20f);

        before.Should().BeApproximately(54.5, 0.0001);
        clock.TotalHours.Should().BeApproximately(74.5, 0.0001);
    }

    [Fact]
    public void AsksConditionsAgainAsItPassesAWholeHourAndNotWithinOne()
    {
        RuleChanges changes = new RuleChanges();
        WorldClock clock = new WorldClock(changes);
        clock.Set(0, 20.5f);
        long set = changes.Number;

        clock.Advance(0.25f);
        long within = changes.Number;
        clock.Advance(0.5f);
        long passed = changes.Number;
        clock.Advance(24f);

        set.Should().BeGreaterThan(1);
        within.Should().Be(set);
        passed.Should().BeGreaterThan(within);
        changes.Number.Should().BeGreaterThan(passed);
    }
}
