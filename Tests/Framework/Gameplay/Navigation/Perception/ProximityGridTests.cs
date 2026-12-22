using System.Numerics;
using AwesomeAssertions;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Navigation.Perception;
using Straylight.Framework.Rules;
using Xunit;

namespace Straylight.Framework.Gameplay.Navigation.Tests.Perception;

/// <summary>What is near a point, by kind, from the grid's cells.</summary>
public sealed class ProximityGridTests
{
    [Fact]
    public void TheEntitiesWithinTheRadiusAreFoundAndTheRestAreNot()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        ProximityGrid grid = builder.Build().Proximity;
        Entity near = builder.Place(new Vector3(3, 0, 0));
        Entity edge = builder.Place(new Vector3(0, 5, -4.9f));
        Entity far = builder.Place(new Vector3(-6, 0, 0));
        grid.Track(near, builder.Person);
        grid.Track(edge, builder.Person);
        grid.Track(far, builder.Person);

        Entity[] found = new Entity[8];
        int count = grid.FindNear(Vector3.Zero, 5, Tag.None, found);

        found.AsSpan(0, count).ToArray().Should().BeEquivalentTo(new[] { near, edge });
    }

    [Fact]
    public void AKindFindsItselfAndWhatIsUnderIt()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        Tag root = builder.Tags.Get("Perceivable");
        ProximityGrid grid = builder.Build().Proximity;
        Entity person = builder.Place(new Vector3(1, 0, 0));
        Entity thing = builder.Place(new Vector3(2, 0, 0));
        grid.Track(person, builder.Person);
        grid.Track(thing, builder.Thing);

        Entity[] found = new Entity[8];
        int people = grid.FindNear(Vector3.Zero, 5, builder.Person, found);
        Entity onlyPerson = found[0];
        int all = grid.FindNear(Vector3.Zero, 5, root, found);

        people.Should().Be(1);
        onlyPerson.Should().Be(person);
        all.Should().Be(2);
        grid.FindNearest(Vector3.Zero, 5, builder.Thing).Should().Be(thing);
        grid.FindNearest(new Vector3(1.9f, 0, 0), 5, Tag.None).Should().Be(thing);
        grid.FindNearest(new Vector3(20, 0, 0), 5, Tag.None).Should().Be(Entity.None);
    }

    [Fact]
    public void AnEntityThatMovesIsFoundWhereItWentAfterTheUpdate()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        ProximityGrid grid = builder.Build().Proximity;
        Entity walker = builder.Place(new Vector3(0, 0, 0));
        grid.Track(walker, builder.Person);

        builder.Transforms.SetWorld(walker, new Vector3(41, 0, -17), Quaternion.Identity);
        Entity before = grid.FindNearest(new Vector3(41, 0, -17), 1, Tag.None);
        builder.Navigation.Update(0.1f);

        before.Should().Be(Entity.None);
        grid.FindNearest(new Vector3(41, 0, -17), 1, Tag.None).Should().Be(walker);
        grid.FindNearest(Vector3.Zero, 1, Tag.None).Should().Be(Entity.None);
    }

    [Fact]
    public void UntrackingOrDestroyingLeavesTheOthersWhereTheyAre()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        NavigationManager navigation = builder.Build();
        ProximityGrid grid = navigation.Proximity;
        Entity[] all = new Entity[50];
        for (int i = 0; i < all.Length; i++)
        {
            all[i] = builder.Place(new Vector3(i % 7, 0, i / 7));
            grid.Track(all[i], builder.Person);
        }

        grid.Untrack(all[3]).Should().BeTrue();
        Entity[] destroyed = { all[10], all[49] };
        navigation.RemoveDestroyed(destroyed);
        Entity[] found = new Entity[64];
        int count = grid.FindNear(new Vector3(3, 0, 3), 20, Tag.None, found);

        count.Should().Be(47);
        found.AsSpan(0, count).ToArray().Should().NotContain(new[] { all[3], all[10], all[49] });
        grid.FindNearest(new Vector3(6, 0, 6), 0.5f, Tag.None).Should().Be(all[48]);
    }

    [Fact]
    public void AWideSearchFindsWhatANarrowOneDoes()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        ProximityGrid grid = builder.Build().Proximity;
        Entity near = builder.Place(new Vector3(3, 0, 0));
        Entity far = builder.Place(new Vector3(900, 0, 0));
        Entity thing = builder.Place(new Vector3(1, 0, 0));
        grid.Track(near, builder.Person);
        grid.Track(far, builder.Person);
        grid.Track(thing, builder.Thing);
        Entity[] found = new Entity[4];

        grid.FindNear(Vector3.Zero, 1000, builder.Person, found).Should().Be(2);
        grid.FindNear(Vector3.Zero, 1e30f, Tag.None, found).Should().Be(3);
        grid.FindNear(Vector3.Zero, 1e30f, Tag.None, found.AsSpan(0, 1)).Should().Be(1);
        grid.FindNear(new Vector3(float.NaN), 10, Tag.None, found).Should().Be(0);
        grid.FindNearest(Vector3.Zero, 1e30f, builder.Person).Should().Be(near);
        grid.FindNearest(new Vector3(899, 0, 0), 5, builder.Person).Should().Be(far);
    }
}
