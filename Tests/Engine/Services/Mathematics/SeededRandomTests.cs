using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Services.Tests.Mathematics;

public class SeededRandomTests
{
    private readonly SeededRandomTestsBuilder _builder = new SeededRandomTestsBuilder();

    [Fact]
    public void TheSameSeedRollsTheSameNumbers()
    {
        SeededRandom first = _builder.WithSeed(42).Build();
        SeededRandom second = _builder.WithSeed(42).Build();

        int[] firstRolls = SeededRandomTestsBuilder.Roll(ref first, 8);
        int[] secondRolls = SeededRandomTestsBuilder.Roll(ref second, 8);

        firstRolls.Should().Equal(secondRolls);
        firstRolls.Distinct().Should().HaveCountGreaterThan(1);
    }

    [Fact]
    public void SettingItsStateBackRollsTheSameNumbersAgain()
    {
        SeededRandom random = _builder.WithSeed(7).Build();
        SeededRandomTestsBuilder.Roll(ref random, 3);
        ulong state = random.State;
        int[] rolls = SeededRandomTestsBuilder.Roll(ref random, 5);

        random.State = state;

        SeededRandomTestsBuilder.Roll(ref random, 5).Should().Equal(rolls);
    }

    [Fact]
    public void ASeedAlwaysRollsTheSameNumbers()
    {
        SeededRandom random = _builder.WithSeed(42).Build();

        int[] rolls = SeededRandomTestsBuilder.Roll(ref random, 4);

        rolls.Should().Equal(new int[] { 741, 159, 278, 344 }, "a save rolls on as it would have, whatever version made it");
    }

    [Fact]
    public void RollsEveryNumberOfARangeAndNothingOutsideIt()
    {
        SeededRandom random = _builder.WithSeed(1).Build();
        HashSet<int> faces = new HashSet<int>();
        double lowest = 1;
        double highest = 0;
        float lowestSingle = 1;
        float highestSingle = 0;

        for (int roll = 0; roll < 600; roll++)
        {
            faces.Add(random.Next(1, 7));
            double fraction = random.NextDouble();
            lowest = Math.Min(lowest, fraction);
            highest = Math.Max(highest, fraction);
            float single = random.NextSingle();
            lowestSingle = Math.Min(lowestSingle, single);
            highestSingle = Math.Max(highestSingle, single);
        }

        faces.Should().BeEquivalentTo(new int[] { 1, 2, 3, 4, 5, 6 });
        lowest.Should().BeGreaterThanOrEqualTo(0);
        highest.Should().BeLessThan(1);
        lowestSingle.Should().BeGreaterThanOrEqualTo(0);
        highestSingle.Should().BeLessThan(1);
    }

    [Fact]
    public void AnEmptyRangeRollsItsStart()
    {
        SeededRandom random = _builder.WithSeed(3).Build();

        int roll = random.Next(4, 4);

        roll.Should().Be(4);
    }
}
