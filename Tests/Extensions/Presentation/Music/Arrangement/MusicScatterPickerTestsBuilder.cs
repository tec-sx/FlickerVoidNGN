using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Presentation.Music.Arrangement;

namespace Straylight.Extensions.Presentation.Music.Tests.Arrangement;

/// <summary>Builds a picker over a number of scatter sounds in an order, with a seeded random, and takes its picks.</summary>
internal sealed class MusicScatterPickerTestsBuilder
{
    private int _count = 3;
    private ulong _seed = 7;

    public MusicScatterPickerTestsBuilder WithSounds(int count)
    {
        _count = count;
        return this;
    }

    public MusicScatterPickerTestsBuilder WithSeed(ulong seed)
    {
        _seed = seed;
        return this;
    }

    /// <summary>The first picks of a new picker in the order.</summary>
    public int[] Take(MusicScatterOrderType order, int count)
    {
        MusicScatterPicker picker = new MusicScatterPicker(order, _count);
        SeededRandom random = new SeededRandom(_seed);
        int[] picks = new int[count];
        for (int i = 0; i < count; i++)
        {
            picks[i] = picker.Next(ref random);
        }

        return picks;
    }
}
