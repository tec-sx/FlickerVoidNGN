using FlickerVoid.EngineLegacy.Audio.Music;

namespace FlickerVoid.EngineLegacy.Audio.Tests.Music;

/// <summary>Builds a picker over a number of scatter sounds in an order, its random seeded.</summary>
internal sealed class MusicScatterPickerTestsBuilder
{
    private int _count = 3;
    private int _seed = 7;

    public MusicScatterPickerTestsBuilder WithSounds(int count)
    {
        _count = count;
        return this;
    }

    public MusicScatterPickerTestsBuilder WithSeed(int seed)
    {
        _seed = seed;
        return this;
    }

    public MusicScatterPicker Build(MusicScatterOrder order)
    {
        Random random = new(_seed);
        return new MusicScatterPicker(order, _count, random);
    }

    /// <summary>The next picks of a picker.</summary>
    public static int[] Take(MusicScatterPicker picker, int count)
    {
        int[] picks = new int[count];
        for (int index = 0; index < count; index++)
        {
            picks[index] = picker.Next();
        }

        return picks;
    }
}
