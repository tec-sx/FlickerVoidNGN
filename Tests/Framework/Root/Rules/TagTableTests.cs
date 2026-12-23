using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Tests.Rules;

public class TagTableTests
{
    [Fact]
    public void AGivenTagIsCarriedWithEveryTagAboveIt()
    {
        TagTableTestsBuilder builder = new TagTableTestsBuilder();
        TagTable table = builder.Build();
        Entity innkeeper = builder.Entities.Create();
        Tag tag = builder.Tags.Declare("Kind.Resident.Innkeeper");

        table.Grant(innkeeper, tag);

        table.Has(innkeeper, tag).Should().BeTrue();
        table.Has(innkeeper, builder.Tags.Get("Kind.Resident")).Should().BeTrue();
        table.Has(innkeeper, builder.Tags.Get("Kind")).Should().BeTrue();
        table.HasExact(innkeeper, builder.Tags.Get("Kind")).Should().BeFalse();
        table.HasExact(innkeeper, tag).Should().BeTrue();
        table.Get(innkeeper).ToArray().Should().Equal(tag);
        table.ColumnCount.Should().Be(3);
    }

    [Fact]
    public void ATagNobodyCarriesIsNotHad()
    {
        TagTableTestsBuilder builder = new TagTableTestsBuilder();
        TagTable table = builder.Build();
        Entity door = builder.Entities.Create();
        table.Grant(door, builder.Tags.Declare("Kind.Door"));
        Tag drunk = builder.Tags.Declare("Status.Drunk");

        table.Has(door, drunk).Should().BeFalse();
        table.Has(builder.Entities.Create(), drunk).Should().BeFalse();
        table.Get(builder.Entities.Create()).Length.Should().Be(0);
    }

    [Fact]
    public void EachGrantIsTakenBackOnItsOwn()
    {
        TagTableTestsBuilder builder = new TagTableTestsBuilder();
        TagTable table = builder.Build();
        Entity fox = builder.Entities.Create();
        Tag drunk = builder.Tags.Declare("Status.Drunk");

        table.Grant(fox, drunk);
        table.Grant(fox, drunk);
        table.Revoke(fox, drunk);

        table.Has(fox, drunk).Should().BeTrue();

        table.Revoke(fox, drunk);

        table.Has(fox, drunk).Should().BeFalse();
        table.Has(fox, builder.Tags.Get("Status")).Should().BeFalse();
        table.Count.Should().Be(0);
    }

    [Fact]
    public void AHeldTagIsTakenBackOnlyByWhatHeldIt()
    {
        TagTableTestsBuilder builder = new TagTableTestsBuilder();
        TagTable table = builder.Build();
        Entity fox = builder.Entities.Create();
        Tag drunk = builder.Tags.Declare("Status.Drunk");

        table.Hold(fox, drunk);
        table.Revoke(fox, drunk);
        bool stillHeld = table.Has(fox, drunk);
        table.Grant(fox, drunk);
        int kept = table.CountKept(fox, drunk);
        table.LetGo(fox, drunk);
        table.LetGo(fox, drunk);

        stillHeld.Should().BeTrue();
        kept.Should().Be(1);
        table.CountGrants(fox, drunk).Should().Be(1);
        table.Revoke(fox, drunk);
        table.Has(fox, drunk).Should().BeFalse();
    }

    [Fact]
    public void LosingOneTagKeepsTheAncestorsOthersShare()
    {
        TagTableTestsBuilder builder = new TagTableTestsBuilder();
        TagTable table = builder.Build();
        Entity fox = builder.Entities.Create();
        Tag drunk = builder.Tags.Declare("Status.Drunk");
        Tag tired = builder.Tags.Declare("Status.Tired");
        table.Grant(fox, drunk);
        table.Grant(fox, tired);

        table.Revoke(fox, drunk);

        table.Has(fox, drunk).Should().BeFalse();
        table.Has(fox, builder.Tags.Get("Status")).Should().BeTrue();
        table.Has(fox, tired).Should().BeTrue();
    }

    [Fact]
    public void AQueryAsksAllAnyAndNoneAtOnce()
    {
        TagTableTestsBuilder builder = new TagTableTestsBuilder();
        TagTable table = builder.Build();
        Tag resident = builder.Tags.Declare("Kind.Resident");
        Tag awake = builder.Tags.Declare("State.Awake");
        Tag drunk = builder.Tags.Declare("Status.Drunk");
        Tag tired = builder.Tags.Declare("Status.Tired");
        Entity sober = builder.Entities.Create();
        Entity tipsy = builder.Entities.Create();
        Entity asleep = builder.Entities.Create();
        table.Grant(sober, resident);
        table.Grant(sober, awake);
        table.Grant(sober, tired);
        table.Grant(tipsy, resident);
        table.Grant(tipsy, awake);
        table.Grant(tipsy, drunk);
        table.Grant(asleep, resident);
        table.Grant(asleep, tired);
        TagQuery query = new TagQuery(new Tag[] { builder.Tags.Get("Kind"), awake }, new Tag[] { tired, drunk }, new Tag[] { drunk });

        table.Matches(sober, query).Should().BeTrue();
        table.Matches(tipsy, query).Should().BeFalse();
        table.Matches(asleep, query).Should().BeFalse();
    }

    [Fact]
    public void AQueryWantingATagNobodyEverCarriedMatchesNothing()
    {
        TagTableTestsBuilder builder = new TagTableTestsBuilder();
        TagTable table = builder.Build();
        Entity door = builder.Entities.Create();
        table.Grant(door, builder.Tags.Declare("Kind.Door"));
        Tag locked = builder.Tags.Declare("State.Locked");
        TagQuery wantsLocked = new TagQuery(new Tag[] { locked }, ReadOnlySpan<Tag>.Empty, ReadOnlySpan<Tag>.Empty);
        TagQuery refusesLocked = new TagQuery(ReadOnlySpan<Tag>.Empty, ReadOnlySpan<Tag>.Empty, new Tag[] { locked });

        table.Matches(door, wantsLocked).Should().BeFalse();
        table.Matches(door, refusesLocked).Should().BeTrue();
        table.Matches(builder.Entities.Create(), refusesLocked).Should().BeTrue();
    }

    [Fact]
    public void AQueryMadeBeforeATagWasFirstGivenSeesIt()
    {
        TagTableTestsBuilder builder = new TagTableTestsBuilder();
        TagTable table = builder.Build();
        Entity door = builder.Entities.Create();
        Tag locked = builder.Tags.Declare("State.Locked");
        TagQuery query = new TagQuery(new Tag[] { locked }, ReadOnlySpan<Tag>.Empty, ReadOnlySpan<Tag>.Empty);
        table.Matches(door, query).Should().BeFalse();

        table.Grant(door, locked);

        table.Matches(door, query).Should().BeTrue();
    }

    [Fact]
    public void RowsGrowPast512TagsInUse()
    {
        TagTableTestsBuilder builder = new TagTableTestsBuilder();
        TagTable table = builder.Build();
        Entity first = builder.Entities.Create();
        Entity many = builder.Entities.Create();
        Tag early = builder.Tags.Declare("Early");
        table.Grant(first, early);
        for (int i = 0; i < 600; i++)
        {
            table.Grant(many, builder.Tags.Declare("Item.Number" + i));
        }

        Tag last = builder.Tags.Get("Item.Number599");
        TagQuery query = new TagQuery(new Tag[] { last, builder.Tags.Get("Item.Number3") }, ReadOnlySpan<Tag>.Empty, new Tag[] { early });

        table.ColumnCount.Should().Be(602);
        table.Has(first, early).Should().BeTrue();
        table.Has(many, last).Should().BeTrue();
        table.Has(first, last).Should().BeFalse();
        table.Matches(many, query).Should().BeTrue();
        table.Matches(first, query).Should().BeFalse();
    }

    [Fact]
    public void FiltersManyEntitiesWithOneQuery()
    {
        TagTableTestsBuilder builder = new TagTableTestsBuilder();
        TagTable table = builder.Build();
        Tag door = builder.Tags.Declare("Kind.Door");
        Entity[] entities = new Entity[10];
        builder.Entities.Create(entities);
        for (int i = 0; i < entities.Length; i += 3)
        {
            table.Grant(entities[i], door);
        }

        TagQuery query = new TagQuery(new Tag[] { door }, ReadOnlySpan<Tag>.Empty, ReadOnlySpan<Tag>.Empty);
        Entity[] matching = new Entity[10];

        int count = table.Filter(entities, query, matching);

        count.Should().Be(4);
        matching.Take(count).Should().Equal(entities[0], entities[3], entities[6], entities[9]);
    }

    [Fact]
    public void AWatchedBranchKeepsItsCarriers()
    {
        TagTableTestsBuilder builder = new TagTableTestsBuilder();
        TagTable table = builder.Build();
        Tag branch = builder.Tags.Declare("Interactable");
        Tag door = builder.Tags.Declare("Interactable.Door");
        Tag talk = builder.Tags.Declare("Interactable.Talk");
        Entity early = builder.Entities.Create();
        Entity late = builder.Entities.Create();
        Entity other = builder.Entities.Create();
        table.Grant(early, door);
        table.Grant(other, builder.Tags.Declare("Kind.Bench"));

        table.Watch(branch);
        table.Grant(late, talk);

        table.GetCarriers(branch).ToArray().Should().BeEquivalentTo(new Entity[] { early, late });

        table.Revoke(early, door);
        table.Remove(late);

        table.GetCarriers(branch).Length.Should().Be(0);
    }

    [Fact]
    public void AskingForTheCarriersOfAnUnwatchedBranchThrows()
    {
        TagTableTestsBuilder builder = new TagTableTestsBuilder();
        TagTable table = builder.Build();

        Action carriers = () => table.GetCarriers(builder.Tags.Declare("Kind"));

        carriers.Should().Throw<InvalidOperationException>().WithMessage("*Kind*");
    }

    [Fact]
    public void ListsGainsAndLossesUntilTheNextTurn()
    {
        TagTableTestsBuilder builder = new TagTableTestsBuilder();
        TagTable table = builder.Build();
        Entity fox = builder.Entities.Create();
        Tag drunk = builder.Tags.Declare("Status.Drunk");

        table.Grant(fox, drunk);
        table.Grant(fox, drunk);
        table.Changes.Length.Should().Be(0);
        table.Update();

        table.Changes.Length.Should().Be(1);
        table.Changes[0].Granted.Should().BeTrue();
        table.Changes[0].Tag.Should().Be(drunk);

        table.Revoke(fox, drunk);
        table.Revoke(fox, drunk);
        table.Update();

        table.Changes.Length.Should().Be(1);
        table.Changes[0].Granted.Should().BeFalse();
        table.Update();
        table.Changes.Length.Should().Be(0);
    }

    [Fact]
    public void RemovingTheDestroyedKeepsTheOthersRows()
    {
        TagTableTestsBuilder builder = new TagTableTestsBuilder();
        TagTable table = builder.Build();
        Entity gone = builder.Entities.Create();
        Entity kept = builder.Entities.Create();
        Tag door = builder.Tags.Declare("Kind.Door");
        Tag bench = builder.Tags.Declare("Kind.Bench");
        table.Grant(gone, door);
        table.Grant(kept, bench);

        table.RemoveDestroyed(new Entity[] { gone });

        table.Has(gone, door).Should().BeFalse();
        table.Has(kept, bench).Should().BeTrue();
        table.Has(kept, door).Should().BeFalse();
        table.Get(kept).ToArray().Should().Equal(bench);
    }

    [Fact]
    public void AnEntityMayBeGivenMoreThanEightTags()
    {
        TagTableTestsBuilder builder = new TagTableTestsBuilder();
        TagTable table = builder.Build();
        Entity other = builder.Entities.Create();
        Entity fox = builder.Entities.Create();
        Tag[] given = new Tag[20];
        for (int i = 0; i < given.Length; i++)
        {
            given[i] = builder.Tags.Declare("Status.S" + i);
        }

        table.Grant(other, given[0]);
        for (int i = 0; i < given.Length; i++)
        {
            table.Grant(fox, given[i]);
        }

        table.Revoke(fox, given[3]);

        table.Get(fox).Length.Should().Be(19);
        table.HasExact(fox, given[3]).Should().BeFalse();
        table.HasExact(fox, given[19]).Should().BeTrue();
        table.HasExact(fox, given[8]).Should().BeTrue();
        table.Has(fox, builder.Tags.Get("Status")).Should().BeTrue();
        table.Get(other).ToArray().Should().Equal(given[0]);
    }

    [Fact]
    public void AnExactTagIsOneOfThoseGivenNotOneAboveThem()
    {
        TagTableTestsBuilder builder = new TagTableTestsBuilder();
        TagTable table = builder.Build();
        Entity fox = builder.Entities.Create();
        Tag tipsy = builder.Tags.Declare("Status.Drunk.Tipsy");
        Tag sleepy = builder.Tags.Declare("Status.Sleepy");
        Tag drunk = builder.Tags.Get("Status.Drunk");
        table.Grant(fox, sleepy);
        table.Grant(fox, tipsy);

        table.Revoke(fox, sleepy);

        table.HasExact(fox, tipsy).Should().BeTrue();
        table.HasExact(fox, drunk).Should().BeFalse();
        table.HasExact(fox, sleepy).Should().BeFalse();
        table.Has(fox, sleepy).Should().BeFalse();
        table.Has(fox, drunk).Should().BeTrue();
    }

    [Fact]
    public void ManyCarriersKeepTheirOwnRowsAsTheTableGrows()
    {
        TagTableTestsBuilder builder = new TagTableTestsBuilder();
        TagTable table = builder.Build();
        Tag even = builder.Tags.Declare("Parity.Even");
        Tag odd = builder.Tags.Declare("Parity.Odd");
        Entity[] entities = new Entity[1000];
        for (int i = 0; i < entities.Length; i++)
        {
            entities[i] = builder.Entities.Create();
            Tag parity = odd;
            if (i % 2 == 0)
            {
                parity = even;
            }

            table.Grant(entities[i], parity);
        }

        for (int i = 0; i < entities.Length; i++)
        {
            table.Has(entities[i], even).Should().Be(i % 2 == 0);
            table.Has(entities[i], odd).Should().Be(i % 2 == 1);
        }

        table.Count.Should().Be(1000);
    }
}
