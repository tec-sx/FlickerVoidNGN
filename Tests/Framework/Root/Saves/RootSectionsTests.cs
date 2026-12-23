using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;

namespace Straylight.Framework.Tests.Saves;

public class RootSectionsTests
{
    [Fact]
    public void FactsAreKeptByNameAndFactsAboutEntitiesByTheirIds()
    {
        TagRegistry tags = new TagRegistry();
        Tag found = tags.Declare("Found.CellarKey");
        Tag gold = tags.Declare("Money.Gold");
        Tag mood = tags.Declare("Mood.Innkeeper");
        Tag friendly = tags.Declare("Mood.Friendly");
        FactDatabase facts = new FactDatabase(tags, new RuleChanges());
        facts.Declare(gold, FactValue.From(10));
        facts.Set(found, FactValue.From(true));
        facts.Set(gold, FactValue.From(25));
        facts.Set(mood, new EntityId(0xa2), FactValue.From(friendly));
        FactSection section = new FactSection(facts);
        SaveWriter writer = new SaveWriter(tags);
        section.Write(writer);
        facts.Set(found, FactValue.From(false));
        facts.Set(gold, FactValue.From(3));
        facts.Set(mood, new EntityId(0xa2), FactValue.None);
        facts.Set(mood, new EntityId(0xa3), FactValue.From(1));

        SaveReader reader = new SaveReader(writer.Written, tags);
        section.Read(ref reader, section.Version);

        facts.GetBool(found).Should().BeTrue();
        facts.GetInt(gold).Should().Be(25);
        facts.Get(mood, new EntityId(0xa2)).AsTag.Should().Be(friendly);
        facts.Get(mood, new EntityId(0xa3)).Kind.Should().Be(FactKindType.None);
    }

    [Fact]
    public void ANewGameSetsEveryFactBackToItsStart()
    {
        TagRegistry tags = new TagRegistry();
        Tag gold = tags.Declare("Money.Gold");
        Tag mood = tags.Declare("Mood.Innkeeper");
        FactDatabase facts = new FactDatabase(tags, new RuleChanges());
        facts.Declare(gold, FactValue.From(10));
        facts.Set(gold, FactValue.From(25));
        facts.Set(mood, new EntityId(1), FactValue.From(2));

        new FactSection(facts).Reset();

        facts.GetInt(gold).Should().Be(10);
        facts.Get(mood, new EntityId(1)).Kind.Should().Be(FactKindType.None);
    }

    [Fact]
    public void TheClockGoesOnFromTheSavedTime()
    {
        TagRegistry tags = new TagRegistry();
        WorldClock clock = new WorldClock();
        clock.Set(3, 18.5f);
        clock.Speed = 0;
        ClockSection section = new ClockSection(clock);
        SaveWriter writer = new SaveWriter(tags);
        section.Write(writer);
        clock.Set(5, 6);
        clock.Speed = 60;

        SaveReader reader = new SaveReader(writer.Written, tags);
        section.Read(ref reader, section.Version);

        clock.Day.Should().Be(3);
        clock.Hour.Should().Be(18.5f);
        clock.Speed.Should().Be(0);
    }

    [Fact]
    public void EveryRandomStreamGoesOnWithTheNumbersItWouldHaveGiven()
    {
        TagRegistry tags = new TagRegistry();
        Tag loot = tags.Declare("Random.Loot");
        Tag weather = tags.Declare("Random.Weather");
        RandomStreams streams = new RandomStreams(tags, 1234);
        streams.Get(loot).NextUInt64();
        streams.Get(weather).NextUInt64();
        RandomSection section = new RandomSection(streams);
        SaveWriter writer = new SaveWriter(tags);
        section.Write(writer);
        ulong nextLoot = streams.Get(loot).NextUInt64();
        ulong nextWeather = streams.Get(weather).NextUInt64();
        streams.Reseed(99);
        streams.Get(loot).NextUInt64();

        SaveReader reader = new SaveReader(writer.Written, tags);
        section.Read(ref reader, section.Version);

        streams.Seed.Should().Be(1234);
        streams.Get(loot).NextUInt64().Should().Be(nextLoot);
        streams.Get(weather).NextUInt64().Should().Be(nextWeather);
    }

    [Fact]
    public void ANewGameRollsOtherwiseThanTheOneBeforeIt()
    {
        TagRegistry tags = new TagRegistry();
        RandomStreams streams = new RandomStreams(tags, 1234);
        RandomSection section = new RandomSection(streams);

        section.Reset();

        streams.Seed.Should().NotBe(1234);
    }
}
