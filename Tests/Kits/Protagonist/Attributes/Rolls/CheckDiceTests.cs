using Straylight.Engine.Services.Mathematics;
using Straylight.Kits.Attributes.Rolls;

namespace Straylight.Kits.Attributes.Tests.Rolls;

public sealed class CheckDiceTests
{
    [Theory]
    [InlineData(1, 20, false, 0)]
    [InlineData(2, 6, false, 0)]
    [InlineData(2, 6, true, 0)]
    [InlineData(2, 6, true, 1)]
    [InlineData(2, 6, true, -1)]
    [InlineData(3, 6, false, 1)]
    [InlineData(4, 4, true, -1)]
    public void TheChanceIsTheShareOfAllRollsThatPass(int dice, int sides, bool extremes, int advantage)
    {
        for (int needed = dice - 2; needed <= dice * sides + 2; needed++)
        {
            CheckDice.GetChance(dice, sides, needed, extremes, advantage).Should().BeApproximately(Count(dice, sides, needed, extremes, advantage), 0.00001f, "it needs " + needed);
        }
    }

    [Fact]
    public void RollsAreAsLikelyAsTheChanceSays()
    {
        SeededRandom random = new SeededRandom(5);
        int passed = 0;

        for (int i = 0; i < 60000; i++)
        {
            int sum = CheckDice.Roll(ref random, 2, 6, 1);
            sum.Should().BeInRange(2, 12);
            if (CheckDice.Passes(sum, 2, 6, 9, false))
            {
                passed++;
            }
        }

        (passed / 60000f).Should().BeApproximately(CheckDice.GetChance(2, 6, 9, false, 1), 0.01f);
    }

    // Every roll there is, counted one by one.
    private static float Count(int dice, int sides, float needed, bool extremes, int advantage)
    {
        int all = (int)Math.Pow(sides, dice);
        int passed = 0;
        int[] sums = new int[all];
        for (int roll = 0; roll < all; roll++)
        {
            int left = roll;
            for (int die = 0; die < dice; die++)
            {
                sums[roll] += left % sides + 1;
                left /= sides;
            }

            if (CheckDice.Passes(sums[roll], dice, sides, needed, extremes))
            {
                passed++;
            }
        }

        if (advantage == 0)
        {
            return (float)passed / all;
        }

        long pairs = 0;
        for (int first = 0; first < all; first++)
        {
            for (int second = 0; second < all; second++)
            {
                int sum = advantage > 0 ? Math.Max(sums[first], sums[second]) : Math.Min(sums[first], sums[second]);
                if (CheckDice.Passes(sum, dice, sides, needed, extremes))
                {
                    pairs++;
                }
            }
        }

        return (float)((double)pairs / all / all);
    }
}
