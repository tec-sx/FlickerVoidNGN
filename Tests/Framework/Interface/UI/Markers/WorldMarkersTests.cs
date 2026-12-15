using System.Numerics;
using AwesomeAssertions;
using Straylight.Framework.Interface.UI.Hud;
using Straylight.Framework.Interface.UI.Layers;
using Straylight.Framework.Interface.UI.Markers;
using Straylight.Framework.Interface.UI.Views;

namespace Straylight.Framework.Interface.UI.Tests.Markers;

/// <summary>
/// Markers sit where their thing or point is seen, by their view's alignment, follow it, hide off the screen unless kept on its edge,
/// and go with their thing.
/// </summary>
public sealed class WorldMarkersTests
{
    [Fact]
    public void AMarkerSitsOverItsThingByItsViewsAlignmentAndFollowsIt()
    {
        using WorldMarkersTestsBuilder builder = new WorldMarkersTestsBuilder();
        WorldMarkers markers = builder.Build();

        MarkerHandle marker = markers.Add(builder.Lantern, 2, builder.Block("Bark", "Center", "Bottom"));
        builder.Game.Frame();
        markers.TryGetPlace(marker, out MarkerPlace place).Should().BeTrue();

        Close(place.Position, new Vector2(784, 288)).Should().BeTrue("2 m right of the middle and 1 m over it, 72 pixels a metre");
        place.IsSeen.Should().BeTrue();
        place.IsShown.Should().BeTrue();
        builder.HitAt(784, 278).Should().Be("Bark", "its bottom's middle is on the point");
        builder.HitAt(766, 270).Should().Be("Bark");
        builder.HitAt(784, 292).Should().BeNull();
        builder.HitAt(806, 278).Should().BeNull();

        builder.MoveLantern(new Vector3(3, 0, 0));
        builder.Game.Frame();

        markers.TryGetPlace(marker, out place);
        Close(place.Position, new Vector2(856, 288)).Should().BeTrue();
        builder.HitAt(856, 278).Should().Be("Bark");
    }

    [Fact]
    public void AMarkerAtAPointIsCenteredOnItByDefault()
    {
        using WorldMarkersTestsBuilder builder = new WorldMarkersTestsBuilder();
        WorldMarkers markers = builder.Build();

        MarkerHandle marker = markers.Add(new Vector3(-2, 1, 0), builder.Block("Spot", "Stretch", "Stretch"));
        builder.Game.Frame();

        markers.TryGetPlace(marker, out MarkerPlace place);
        Close(place.Position, new Vector2(496, 360)).Should().BeTrue();
        builder.HitAt(478, 352).Should().Be("Spot");
        builder.HitAt(474, 360).Should().BeNull();
    }

    [Fact]
    public void AMarkerOffTheScreenHidesUnlessKeptOnItsEdge()
    {
        using WorldMarkersTestsBuilder builder = new WorldMarkersTestsBuilder();
        WorldMarkers markers = builder.Build();
        MarkerHandle marker = markers.Add(new Vector3(20, 1, 0), builder.Block("Arrow", "Center", "Center"));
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
        builder.HitAt(1280 - markers.EdgeMargin, 360).Should().Be("Arrow");
    }

    [Fact]
    public void AMarkerBehindTheCameraKeptOnScreenPointsTheWayToTurn()
    {
        using WorldMarkersTestsBuilder builder = new WorldMarkersTestsBuilder();
        WorldMarkers markers = builder.Build();
        MarkerHandle marker = markers.Add(new Vector3(3, 1, 20), builder.Block("Arrow", "Center", "Center"));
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
        View bark = builder.Block("Bark", "Center", "Bottom");
        MarkerHandle marker = markers.Add(builder.Lantern, 2, bark);
        builder.Game.Frame();

        builder.Game.Game.Entities.Destroy(builder.Lantern);
        builder.Game.Frame();

        markers.TryGetPlace(marker, out MarkerPlace _).Should().BeFalse();
        markers.Count.Should().Be(0);
        builder.Game.UI.Layers.Count.Should().Be(0, "the markers are a layer only while there are some");
        bark.IsDisposed.Should().BeFalse("the view is the kit's");
        builder.Game.UI.Layers.Add(bark, 0);
    }

    [Fact]
    public void ARemovedMarkersHandleStaysGoneWhenItsRoomIsUsedAgain()
    {
        using WorldMarkersTestsBuilder builder = new WorldMarkersTestsBuilder();
        WorldMarkers markers = builder.Build();
        MarkerHandle first = markers.Add(new Vector3(0, 1, 0), builder.Block("First", "Center", "Center"));

        bool removed = markers.Remove(first);
        MarkerHandle second = markers.Add(new Vector3(0, 1, 0), builder.Block("Second", "Center", "Center"));
        builder.Game.Frame();

        removed.Should().BeTrue();
        markers.Contains(first).Should().BeFalse();
        markers.Remove(first).Should().BeFalse();
        markers.Contains(second).Should().BeTrue();
        builder.HitAt(640, 360).Should().Be("Second");
        MarkerHandle.None.IsNone.Should().BeTrue();
    }

    [Fact]
    public void MarkersLieUnderTheHud()
    {
        using WorldMarkersTestsBuilder builder = new WorldMarkersTestsBuilder();
        WorldMarkers markers = builder.Build();

        builder.Game.UI.Hud.Place(HudPlaceType.Center, builder.Block("Panel", "Center", "Center"), 0);
        markers.Add(new Vector3(0, 1, 0), builder.Block("Spot", "Center", "Center"));
        builder.Game.Frame();

        builder.Game.UI.Layers.Count.Should().Be(2);
        builder.Game.UI.Layers.GetOrder(builder.Game.UI.Layers[0]).Should().Be(LayerStack.MarkerOrder);
        builder.HitAt(640, 360).Should().Be("Panel");
    }

    [Fact]
    public void AStillMarkerIsNotMovedAgain()
    {
        using WorldMarkersTestsBuilder builder = new WorldMarkersTestsBuilder();
        WorldMarkers markers = builder.Build();
        markers.Add(builder.Lantern, 2, builder.Block("Bark", "Center", "Bottom"));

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
