using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Ground;
using Straylight.Framework.Navigation.Movers;

namespace Straylight.Framework.Navigation.Tests.Ground;

/// <summary>Kinds of ground made by what covers it, and the ways that go round them, through them, or never into them.</summary>
public sealed class NavigationAreasTests
{
    [Fact]
    public void GroundIsOfAKindByHowDeepItLiesUnderItsCoverAndPlainAgainOnceTheCoverIsGone()
    {
        using NavigationAreasTestsBuilder builder = new NavigationAreasTestsBuilder();
        builder.Build(6);
        Entity owner = builder.Cover(6);
        builder.World.Frame();

        builder.KindAt(-10, 0, 0).Should().Be(0);
        builder.KindAt(-5.6f, -0.15f, 0).Should().Be(0);
        builder.KindAt(-4.6f, -0.55f, 0).Should().Be(builder.Shallow);
        builder.KindAt(0, -1.5f, 0).Should().Be(builder.Deep);
        builder.Areas.Count.Should().Be(1);

        builder.Areas.Remove(owner);
        builder.World.Frame();

        builder.KindAt(0, -1.5f, 0).Should().Be(0);
        builder.Areas.Count.Should().Be(0);
    }

    [Fact]
    public void AWayGoesRoundWhatCostsMoreToCrossAndThroughWhereTheWayRoundIsLonger()
    {
        using NavigationAreasTestsBuilder builder = new NavigationAreasTestsBuilder();
        builder.Build(6);
        builder.World.Frame();
        Vector3 from = new Vector3(-8, 0, 0);
        Vector3 to = new Vector3(8, 0, 0);
        float plain = PathFinderTestsBuilder.LengthAcross(builder.FindPath(from, to, 0));

        builder.Cover(6);
        builder.World.Frame();
        Vector3[] round = builder.FindPath(from, to, 0);
        builder.Areas.Register(builder.World.Tags.Get("Ground.Deep"), 1.1f);
        builder.Areas.Register(builder.World.Tags.Get("Ground.Shallow"), 1.1f);
        float cheap = PathFinderTestsBuilder.LengthAcross(builder.FindPath(from, to, 0));

        plain.Should().BeApproximately(16, 0.3f);
        PathFinderTestsBuilder.LengthAcross(round).Should().BeGreaterThan(18);
        PathFinderTestsBuilder.KeepsOutOf(round, new Vector2(-4, -5), new Vector2(4, 5), 0).Should().BeTrue();
        cheap.Should().BeApproximately(16, 0.3f);
    }

    [Fact]
    public void OneThatRefusesAKindEndsItsWayBeforeItAndWalksOutOfItWhenItStandsThere()
    {
        using NavigationAreasTestsBuilder builder = new NavigationAreasTestsBuilder();
        builder.Build(19.5f);
        builder.Cover(19.5f);
        builder.World.Frame();
        uint refused = 1u << builder.Deep;

        Vector3[] across = builder.FindPath(new Vector3(-8, 0, 0), new Vector3(8, 0, 0), refused);
        Vector3[] swims = builder.FindPath(new Vector3(-8, 0, 0), new Vector3(8, 0, 0), 0);
        Vector3[] outOf = builder.FindPath(new Vector3(0, -1.5f, 0), new Vector3(8, 0, 0), refused);

        for (int i = 0; i < across.Length; i++)
        {
            across[i].Y.Should().BeGreaterThan(-1.3f);
        }

        swims[^1].X.Should().BeApproximately(8, 0.1f);
        outOf[^1].X.Should().BeApproximately(8, 0.1f);
    }

    [Fact]
    public void ASteeredMoverStopsAtAKindItRefuses()
    {
        using NavigationAreasTestsBuilder builder = new NavigationAreasTestsBuilder();
        NavigationManager navigation = builder.Build(6);
        builder.Cover(6);
        Entity walker = builder.World.Walker(new Vector3(-8, 0, 0), 2);
        navigation.Movers.SetRefusedKinds(walker, 1u << builder.Deep);
        builder.World.Frame();

        navigation.Movers.Steer(walker, new Vector2(1, 0), false);
        builder.World.Run(6);

        builder.World.Transforms.GetWorldPosition(walker).Y.Should().BeInRange(-1.3f, -0.8f);
    }

    [Fact]
    public void SevenKindsAreTakenAndAnEighthIsNone()
    {
        using NavigationAreasTestsBuilder builder = new NavigationAreasTestsBuilder();
        NavigationAreas areas = builder.Build(6).Areas;
        byte last = 0;
        for (int i = 0; i < 5; i++)
        {
            last = areas.Register(builder.World.Tags.Declare("Ground.Kind" + i), 2);
        }

        byte past = areas.Register(builder.World.Tags.Declare("Ground.Past"), 2);

        last.Should().Be(7);
        past.Should().Be(0);
        areas.GetCost(last).Should().Be(2);
        areas.GetCost(0).Should().Be(1);
    }
}
