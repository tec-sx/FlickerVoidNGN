using FlickerVoid.EngineLegacy.Audio.Music;

namespace FlickerVoid.EngineLegacy.Audio.Tests.Music;

public sealed class MusicScatterPickerTests
{
    private readonly MusicScatterPickerTestsBuilder _builder = new();

    [Fact]
    public void PlaysTheSoundsForwardBackwardOrThereAndBackAgain()
    {
        int[] forward = MusicScatterPickerTestsBuilder.Take(_builder.Build(MusicScatterOrder.Forward), 4);
        int[] backward = MusicScatterPickerTestsBuilder.Take(_builder.Build(MusicScatterOrder.Backward), 4);
        int[] pingPong = MusicScatterPickerTestsBuilder.Take(_builder.Build(MusicScatterOrder.PingPong), 7);

        forward.Should().Equal(0, 1, 2, 0);
        backward.Should().Equal(2, 1, 0, 2);
        pingPong.Should().Equal(0, 1, 2, 1, 0, 1, 2);
    }

    [Fact]
    public void PicksAtRandomNeverTheSameTwiceInARowAndAlikeForTheSameSeed()
    {
        int[] first = MusicScatterPickerTestsBuilder.Take(_builder.Build(MusicScatterOrder.Random), 40);
        int[] again = MusicScatterPickerTestsBuilder.Take(_builder.Build(MusicScatterOrder.Random), 40);
        int[] other = MusicScatterPickerTestsBuilder.Take(_builder.WithSeed(8).Build(MusicScatterOrder.Random), 40);

        first.Should().Equal(again);
        first.Should().NotEqual(other);
        first.Should().OnlyContain(pick => pick >= 0 && pick < 3);
        first.Zip(first.Skip(1)).Should().OnlyContain(pair => pair.First != pair.Second);
        first.Distinct().Should().HaveCount(3);
    }

    [Fact]
    public void AlwaysPicksTheOnlySound()
    {
        _builder.WithSounds(1);

        foreach (MusicScatterOrder order in Enum.GetValues<MusicScatterOrder>())
        {
            MusicScatterPickerTestsBuilder.Take(_builder.Build(order), 3).Should().Equal(0, 0, 0);
        }
    }
}
