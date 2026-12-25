using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Tests.Rules;

public class RandomStreamsTests
{
    [Fact]
    public void AStreamRollsTheSameHoweverTheTagsWereNumbered()
    {
        TagRegistry first = new TagRegistry();
        Tag loot = first.Declare("Random.Loot");
        TagRegistry second = new TagRegistry();
        second.Declare("Random.Weather");
        second.Declare("Kind.Door");
        Tag lootAgain = second.Declare("Random.Loot");
        RandomStreams one = new RandomStreams(first, 42);
        RandomStreams two = new RandomStreams(second, 42);

        ulong[] a = Roll(ref one.Get(loot), 4);
        ulong[] b = Roll(ref two.Get(lootAgain), 4);

        loot.Should().NotBe(lootAgain);
        a.Should().Equal(b);
    }

    [Fact]
    public void AnOccasionRollsTheSameWhateverWasRolledBefore()
    {
        TagRegistry tags = new TagRegistry();
        Tag check = tags.Declare("Check.Lockpick");
        RandomStreams streams = new RandomStreams(tags, 42);
        RandomStreams other = new RandomStreams(tags, 43);

        SeededRandom first = streams.Make(check, 7);
        streams.Get(check).NextUInt64();
        SeededRandom again = streams.Make(check, 7);

        again.State.Should().Be(first.State);
        streams.Make(check, 8).State.Should().NotBe(first.State);
        other.Make(check, 7).State.Should().NotBe(first.State);
    }

    [Fact]
    public void EachStreamMovesOnByItself()
    {
        TagRegistry tags = new TagRegistry();
        Tag loot = tags.Declare("Random.Loot");
        Tag weather = tags.Declare("Random.Weather");
        RandomStreams streams = new RandomStreams(tags, 42);
        RandomStreams fresh = new RandomStreams(tags, 42);

        ulong firstLoot = streams.Get(loot).NextUInt64();
        streams.Get(weather).NextUInt64();
        ulong secondLoot = streams.Get(loot).NextUInt64();
        ulong[] expected = Roll(ref fresh.Get(loot), 2);

        firstLoot.Should().Be(expected[0]);
        secondLoot.Should().Be(expected[1]);
        firstLoot.Should().NotBe(streams.Get(weather).State);
    }

    [Fact]
    public void ANewSeedStartsEveryStreamAgain()
    {
        TagRegistry tags = new TagRegistry();
        Tag loot = tags.Declare("Random.Loot");
        RandomStreams streams = new RandomStreams(tags, 42);
        RandomStreams other = new RandomStreams(tags, 7);
        ulong[] withFortyTwo = Roll(ref streams.Get(loot), 3);

        streams.Reseed(7);
        ulong[] withSeven = Roll(ref streams.Get(loot), 3);

        streams.Seed.Should().Be(7UL);
        withSeven.Should().Equal(Roll(ref other.Get(loot), 3));
        withSeven.Should().NotEqual(withFortyTwo);
    }

    private static ulong[] Roll(ref SeededRandom random, int count)
    {
        ulong[] rolls = new ulong[count];
        for (int i = 0; i < count; i++)
        {
            rolls[i] = random.NextUInt64();
        }

        return rolls;
    }

    [Fact]
    public void AStreamHeldWhileOthersAreAddedStillMovesOn()
    {
        TagRegistry tags = new TagRegistry();
        Tag loot = tags.Declare("Random.Loot");
        RandomStreams streams = new RandomStreams(tags, 42);
        ref SeededRandom held = ref streams.Get(loot);
        for (int i = 0; i < 40; i++)
        {
            streams.Get(tags.Declare("Random.Other" + i));
        }

        held.NextUInt64();

        streams.Get(loot).State.Should().Be(held.State);
    }
}
