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
    public void RollsTheSameNumbersAsTheGamesRandomBefore()
    {
        SeededRandom random = _builder.WithSeed(42).Build();

        int[] rolls = SeededRandomTestsBuilder.Roll(ref random, 4);

        rolls.Should().Equal(LegacyRolls(42, 4), "saves made with the old engine roll on as they would have");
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

    /// <summary>The old engine's GameRandom (SplitMix64 with Lemire's unbiased range), written out here as the record of what it rolled.</summary>
    private static int[] LegacyRolls(ulong seed, int count)
    {
        ulong state = seed;
        int[] rolls = new int[count];
        for (int index = 0; index < count; index++)
        {
            ulong range = 1000;
            ulong next = Mix(ref state);
            ulong high = Math.BigMul(next, range, out ulong low);
            if (low < range)
            {
                ulong threshold = (0 - range) % range;
                while (low < threshold)
                {
                    next = Mix(ref state);
                    high = Math.BigMul(next, range, out low);
                }
            }

            rolls[index] = (int)high;
        }

        return rolls;
    }

    private static ulong Mix(ref ulong state)
    {
        state += 0x9E3779B97F4A7C15;
        ulong value = state;
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EB;
        return value ^ (value >> 31);
    }
}
