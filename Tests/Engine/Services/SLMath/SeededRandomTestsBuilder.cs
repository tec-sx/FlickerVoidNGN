using Straylight.Engine.Services.SLMath;

namespace Straylight.Engine.Services.Tests.SLMath;

/// <summary>Builds the random source under test from a seed, and rolls it.</summary>
internal sealed class SeededRandomTestsBuilder
{
    private ulong _seed;

    public static int[] Roll(ref SeededRandom random, int count)
    {
        int[] rolls = new int[count];
        for (int index = 0; index < count; index++)
        {
            rolls[index] = random.Next(0, 1000);
        }

        return rolls;
    }

    public SeededRandomTestsBuilder WithSeed(ulong seed)
    {
        _seed = seed;
        return this;
    }

    public SeededRandom Build()
    {
        return new SeededRandom(_seed);
    }
}
