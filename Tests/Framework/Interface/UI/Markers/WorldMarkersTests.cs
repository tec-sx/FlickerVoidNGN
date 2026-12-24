using System.Numerics;
using Straylight.Framework.Elements;
using Straylight.Framework.UI.Markers;

namespace Straylight.Framework.UI.Tests.Markers;

/// <summary>
/// Markers sit where their thing or point is seen, by their view's align, follow it, hide off the screen unless kept on its edge,
/// and go with their thing.
/// </summary>
public sealed class WorldMarkersTests
{
    [Fact]
    public void AMarkerSitsOverItsThingByItsViewsAlignmentAndFollowsIt()
    {
        using WorldMarkersTestsBuilder builder = new WorldMarkersTestsBuilder();
        WorldMarkers markers = builder.Build();

        MarkerHandle marker = markers.Add(builder.Lantern, 2, new BarkModel());
        builder.Game.Frame();
        markers.TryGetPlace(marker, out MarkerPlace place).Should().BeTrue();

        Close(place.Position, new Vector2(784, 288)).Should().BeTrue("2 m right of the middle and 1 m over it, 72 pixels a metre");
        place.IsSeen.Should().BeTrue();
        place.IsShown.Should().BeTrue();
        builder.IsHit(784, 278).Should().BeTrue("its bottom's middle is on the point");
        builder.IsHit(766, 270).Should().BeTrue();
        builder.IsHit(784, 292).Should().BeFalse();
        builder.IsHit(806, 278).Should().BeFalse();

        builder.MoveLantern(new Vector3(3, 0, 0));
        builder.Game.Frame();

        markers.TryGetPlace(marker, out place);
        Close(place.Position, new Vector2(856, 288)).Should().BeTrue();
        builder.IsHit(856, 278).Should().BeTrue();
    }

    [Fact]
    public void AMarkerAtAPointIsCenteredOnItByDefault()
    {
        using WorldMarkersTestsBuilder builder = new WorldMarkersTestsBuilder();
        WorldMarkers markers = builder.Build();

        MarkerHandle marker = markers.Add(new Vector3(-2, 1, 0), new SpotModel());
        builder.Game.Frame();

        markers.TryGetPlace(marker, out MarkerPlace place);
        Close(place.Position, new Vector2(496, 360)).Should().BeTrue();
        builder.IsHit(478, 352).Should().BeTrue();
        builder.IsHit(474, 360).Should().BeFalse();
    }

    [Fact]
    public void AMarkerOffTheScreenHidesUnlessKeptOnItsEdge()
    {
        using WorldMarkersTestsBuilder builder = new WorldMarkersTestsBuilder();
        WorldMarkers markers = builder.Build();
        MarkerHandle marker = markers.Add(new Vector3(20, 1, 0), new SpotModel());
        builder.Game.Frame();
        markers.TryGetPlace(marker, out MarkerPlace hidden);

        markers.SetKeptOnScreen(marker, true);
        builder.Game.Frame();
        markers.TryGetPlace(marker, out MarkerPlace kept);

        hidden.IsSeen.Should().BeFalse();
        hidden.IsShown.Should().BeFalse();
        kept.IsSeen.Should().BeFalse();
        kept.IsShown.Should().BeTrue();
        Close(kept.Position, new Vector2(1280 - markers.EdgeMargin, 360)).Should().BeTrue();
        Close(kept.Direction, new Vector2(1, 0)).Should().BeTrue();
        builder.IsHit(1280 - markers.EdgeMargin, 360).Should().BeTrue();
    }

    [Fact]
    public void AMarkerBehindTheCameraKeptOnScreenPointsTheWayToTurn()
    {
        using WorldMarkersTestsBuilder builder = new WorldMarkersTestsBuilder();
        WorldMarkers markers = builder.Build();
        MarkerHandle marker = markers.Add(new Vector3(3, 1, 20), new SpotModel());
        markers.SetKeptOnScreen(marker, true);

        builder.Game.Frame();

        markers.TryGetPlace(marker, out MarkerPlace place);
        place.IsSeen.Should().BeFalse();
        place.IsShown.Should().BeTrue();
        Close(place.Direction, new Vector2(1, 0)).Should().BeTrue("it lies to the right, though it would be seen inside the screen turned round");
        Close(place.Position, new Vector2(1280 - markers.EdgeMargin, 360)).Should().BeTrue();
    }

    [Fact]
    public void AMarkerGoesWithItsThing()
    {
        using WorldMarkersTestsBuilder builder = new WorldMarkersTestsBuilder();
        WorldMarkers markers = builder.Build();
        MarkerHandle marker = markers.Add(builder.Lantern, 2, new BarkModel());
        builder.Game.Frame();

        builder.Game.Game.Entities.Destroy(builder.Lantern);
        builder.Game.Frame();

        markers.TryGetPlace(marker, out MarkerPlace _).Should().BeFalse();
        markers.Count.Should().Be(0);
        builder.Game.UI.Screen.Views.Should().BeEmpty();
    }

    [Fact]
    public void ARemovedMarkersHandleStaysGoneWhenItsRoomIsUsedAgain()
    {
        using WorldMarkersTestsBuilder builder = new WorldMarkersTestsBuilder();
        WorldMarkers markers = builder.Build();
        MarkerHandle first = markers.Add(new Vector3(0, 1, 0), new SpotModel());

        bool removed = markers.Remove(first);
        MarkerHandle second = markers.Add(new Vector3(0, 1, 0), new SpotModel());
        builder.Game.Frame();

        removed.Should().BeTrue();
        markers.Contains(first).Should().BeFalse();
        markers.Remove(first).Should().BeFalse();
        markers.Contains(second).Should().BeTrue();
        builder.IsHit(640, 360).Should().BeTrue();
        MarkerHandle.None.IsNone.Should().BeTrue();
    }

    [Fact]
    public void MarkersLieUnderTheHud()
    {
        using WorldMarkersTestsBuilder builder = new WorldMarkersTestsBuilder();
        WorldMarkers markers = builder.Build();

        View panel = builder.Game.Show(new VeilModel());
        markers.Add(new Vector3(0, 1, 0), new SpotModel());
        builder.Game.Frame();

        builder.Game.UI.Screen.Views.Should().HaveCount(2);
        builder.Game.UI.Screen.Views[0].Order.Should().Be(ViewOrders.Markers);
        builder.Game.UI.Screen.Views[1].Should().BeSameAs(panel);
    }

    [Fact]
    public void AStillMarkerIsNotMovedAgain()
    {
        using WorldMarkersTestsBuilder builder = new WorldMarkersTestsBuilder();
        WorldMarkers markers = builder.Build();
        markers.Add(builder.Lantern, 2, new BarkModel());

        builder.Game.Frame();
        int first = builder.Game.UI.Statistics.MarkersMoved;
        builder.Game.Frame();
        int still = builder.Game.UI.Statistics.MarkersMoved;
        builder.MoveLantern(new Vector3(2.5f, 0, 0));
        builder.Game.Frame();

        first.Should().Be(1);
        still.Should().Be(0);
        builder.Game.UI.Statistics.MarkersMoved.Should().Be(1);
        builder.Game.UI.Statistics.Markers.Should().Be(1);
    }

    private static bool Close(Vector2 actual, Vector2 expected)
    {
        return Vector2.Distance(actual, expected) < 0.01f;
    }
}
