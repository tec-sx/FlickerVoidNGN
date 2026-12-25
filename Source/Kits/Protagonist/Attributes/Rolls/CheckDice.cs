using System;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Kits.Attributes.Rolls;

/// <summary>Dice rolled, and the exact chance of what they reach.</summary>
internal static class CheckDice
{
    /// <summary>The sum of a roll; with an advantage it is rolled twice, above 0 the better counts and below 0 the worse.</summary>
    public static int Roll(ref SeededRandom random, int dice, int sides, int advantage)
    {
        int sum = RollOnce(ref random, dice, sides);
        if (advantage == 0)
        {
            return sum;
        }

        int second = RollOnce(ref random, dice, sides);
        if (advantage > 0)
        {
            return Math.Max(sum, second);
        }

        return Math.Min(sum, second);
    }

    /// <summary>Whether a sum passes: it is at least what is needed, but the lowest and the highest have their own way with extremes.</summary>
    public static bool Passes(int sum, int dice, int sides, float needed, bool extremes)
    {
        if (extremes && sum == dice)
        {
            return false;
        }

        if (extremes && sum == dice * sides)
        {
            return true;
        }

        return sum >= needed;
    }

    /// <summary>The share of tries that pass, from 0 to 1, when the dice must bring what is needed; without dice nothing may be lacking.</summary>
    public static float GetOdds(CheckDefinition check, float needed, int advantage)
    {
        if (check.Dice > 0)
        {
            return GetChance(check.Dice, check.Sides, needed, check.Extremes, advantage);
        }

        if (needed <= 0)
        {
            return 1;
        }

        return 0;
    }

    /// <summary>The share of all rolls that pass, from 0 to 1: the ways to each sum are counted die by die.</summary>
    public static float GetChance(int dice, int sides, float needed, bool extremes, int advantage)
    {
        int most = dice * sides;
        Span<double> ways = stackalloc double[CheckDefinition.MostDice * CheckDefinition.MostSides + 1];
        Span<double> next = stackalloc double[CheckDefinition.MostDice * CheckDefinition.MostSides + 1];
        ways.Clear();
        ways[0] = 1;
        for (int die = 0; die < dice; die++)
        {
            next.Clear();
            for (int sum = die; sum <= die * sides; sum++)
            {
                for (int side = 1; side <= sides; side++)
                {
                    next[sum + side] += ways[sum] / sides;
                }
            }

            next.CopyTo(ways);
        }

        double chance = 0;
        for (int sum = dice; sum <= most; sum++)
        {
            if (Passes(sum, dice, sides, needed, extremes))
            {
                chance += ways[sum];
            }
        }

        if (advantage > 0)
        {
            chance = 1 - (1 - chance) * (1 - chance);
        }
        else if (advantage < 0)
        {
            chance *= chance;
        }

        return (float)Math.Clamp(chance, 0, 1);
    }

    private static int RollOnce(ref SeededRandom random, int dice, int sides)
    {
        int sum = 0;
        for (int i = 0; i < dice; i++)
        {
            sum += random.Next(1, sides + 1);
        }

        return sum;
    }
}
