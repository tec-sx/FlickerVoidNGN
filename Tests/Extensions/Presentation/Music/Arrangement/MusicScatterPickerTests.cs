using System.Collections.Generic;
using AwesomeAssertions;
using Straylight.Extensions.Presentation.Music.Arrangement;
using Xunit;

namespace Straylight.Extensions.Presentation.Music.Tests.Arrangement;

public sealed class MusicScatterPickerTests
{
    private readonly MusicScatterPickerTestsBuilder _builder = new MusicScatterPickerTestsBuilder();

    [Fact]
    public void PlaysTheSoundsForwardBackwardOrThereAndBackAgain()
    {
        _builder.Take(MusicScatterOrderType.Forward, 4).Should().Equal(0, 1, 2, 0);
        _builder.Take(MusicScatterOrderType.Backward, 4).Should().Equal(2, 1, 0, 2);
        _builder.Take(MusicScatterOrderType.PingPong, 7).Should().Equal(0, 1, 2, 1, 0, 1, 2);
    }

    [Fact]
    public void PicksAtRandomNeverTheSameTwiceInARowAndAlikeForTheSameSeed()
    {
        int[] first = _builder.Take(MusicScatterOrderType.Random, 40);
        int[] again = _builder.Take(MusicScatterOrderType.Random, 40);
        int[] other = _builder.WithSeed(8).Take(MusicScatterOrderType.Random, 40);

        first.Should().Equal(again);
        first.Should().NotEqual(other);
        HashSet<int> seen = new HashSet<int>();
        for (int i = 0; i < first.Length; i++)
        {
            first[i].Should().BeInRange(0, 2);
            seen.Add(first[i]);
            if (i > 0)
            {
                first[i].Should().NotBe(first[i - 1]);
            }
        }

        seen.Should().HaveCount(3);
    }

    [Fact]
    public void AlwaysPicksTheOnlySound()
    {
        _builder.WithSounds(1);

        _builder.Take(MusicScatterOrderType.Random, 3).Should().Equal(0, 0, 0);
        _builder.Take(MusicScatterOrderType.Forward, 3).Should().Equal(0, 0, 0);
        _builder.Take(MusicScatterOrderType.Backward, 3).Should().Equal(0, 0, 0);
        _builder.Take(MusicScatterOrderType.PingPong, 3).Should().Equal(0, 0, 0);
    }
}
