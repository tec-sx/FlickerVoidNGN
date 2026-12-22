using System.Collections.Generic;
using AwesomeAssertions;
using Xunit;

namespace Straylight.Engine.Services.Common.Tests;

public sealed class PairKeyTests
{
    [Fact]
    public void NeighboursAllHaveTheirOwnKeyAndMostTheirOwnHash()
    {
        HashSet<long> keys = new HashSet<long>();
        HashSet<int> hashes = new HashSet<int>();
        for (int first = -50; first < 50; first++)
        {
            for (int second = -50; second < 50; second++)
            {
                long key = PairKey.Of(first, second);
                keys.Add(key);
                hashes.Add(key.GetHashCode());
            }
        }

        keys.Count.Should().Be(10_000);
        hashes.Count.Should().BeGreaterThan(8_000, "packed as they are the pairs would share 128 hashes");
    }

    [Fact]
    public void APairTheOtherWayRoundIsAnother()
    {
        PairKey.Of(3, 7).Should().NotBe(PairKey.Of(7, 3));
        PairKey.Of(3, 7).Should().Be(PairKey.Of(3, 7));
    }
}
