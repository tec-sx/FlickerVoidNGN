using System;
using AwesomeAssertions;
using Straylight.Framework.Interface.UI.Hud;
using Straylight.Framework.Interface.UI.Layers;
using Straylight.Framework.Interface.UI.Views;

namespace Straylight.Framework.Interface.UI.Tests.Hud;

/// <summary>Panels sit in the HUD's nine places, one under another by their order; the HUD is a layer only while it holds one.</summary>
public sealed class HudLayerTests
{
    [Fact]
    public void PanelsOfAPlaceSitOneUnderAnotherByTheirOrder()
    {
        using HudLayerTestsBuilder builder = new HudLayerTestsBuilder();
        HudLayer hud = builder.Build();
        View second = builder.Panel("Second", 100, 50);
        View first = builder.Panel("First", 100, 50);

        hud.Place(HudPlaceType.TopLeft, second, 2);
        hud.Place(HudPlaceType.TopLeft, first, 1);
        builder.Game.Frame();

        builder.HitAt(10, 10).Should().Be("First");
        builder.HitAt(10, 60).Should().Be("Second");
        builder.HitAt(10, 110).Should().BeNull();
    }

    [Theory]
    [InlineData(HudPlaceType.TopLeft, 5, 5)]
    [InlineData(HudPlaceType.Top, 640, 5)]
    [InlineData(HudPlaceType.TopRight, 1275, 5)]
    [InlineData(HudPlaceType.Left, 5, 360)]
    [InlineData(HudPlaceType.Center, 640, 360)]
    [InlineData(HudPlaceType.Right, 1275, 360)]
    [InlineData(HudPlaceType.BottomLeft, 5, 715)]
    [InlineData(HudPlaceType.Bottom, 640, 715)]
    [InlineData(HudPlaceType.BottomRight, 1275, 715)]
    public void EachPlaceSitsAtItsSideOfTheScreen(HudPlaceType place, int x, int y)
    {
        using HudLayerTestsBuilder builder = new HudLayerTestsBuilder();
        HudLayer hud = builder.Build();

        hud.Place(place, builder.Panel("Panel", 40, 40), 0);
        builder.Game.Frame();

        builder.HitAt(x, y).Should().Be("Panel");
        hud.GetPlace(hud[0]).Should().Be(place);
    }

    [Fact]
    public void TheHudIsALayerOnlyWhileItHoldsAPanel()
    {
        using HudLayerTestsBuilder builder = new HudLayerTestsBuilder();
        HudLayer hud = builder.Build();
        View panel = builder.Panel("Panel", 40, 40);
        int before = builder.Game.UI.Layers.Count;

        hud.Place(HudPlaceType.Top, panel, 0);
        int placed = builder.Game.UI.Layers.Count;
        int order = builder.Game.UI.Layers.GetOrder(builder.Game.UI.Layers[0]);
        bool removed = hud.Remove(panel);
        bool again = hud.Remove(panel);

        before.Should().Be(0);
        placed.Should().Be(1);
        order.Should().Be(LayerStack.HudOrder);
        removed.Should().BeTrue();
        again.Should().BeFalse();
        builder.Game.UI.Layers.Count.Should().Be(0);
        hud.Count.Should().Be(0);
    }

    [Fact]
    public void AHiddenHudIsNeitherHitNorDrawn()
    {
        using HudLayerTestsBuilder builder = new HudLayerTestsBuilder();
        HudLayer hud = builder.Build();
        hud.Place(HudPlaceType.TopLeft, builder.Panel("Panel", 40, 40), 0);

        hud.IsVisible = false;
        builder.Game.Frame();

        builder.HitAt(5, 5).Should().BeNull();
        builder.Game.UI.HasVisibleLayers.Should().BeFalse();
        hud.IsVisible = true;
        builder.Game.Frame();
        builder.HitAt(5, 5).Should().Be("Panel");
    }

    [Fact]
    public void ADisposedPanelLeavesItsPlace()
    {
        using HudLayerTestsBuilder builder = new HudLayerTestsBuilder();
        HudLayer hud = builder.Build();
        View panel = builder.Panel("Panel", 40, 40);
        hud.Place(HudPlaceType.TopLeft, panel, 0);

        panel.Dispose();
        builder.Game.Frame();

        hud.Contains(panel).Should().BeFalse();
        hud.Count.Should().Be(0);
        builder.Game.UI.Layers.Count.Should().Be(0);
    }

    [Fact]
    public void APanelShownElsewhereIsRefused()
    {
        using HudLayerTestsBuilder builder = new HudLayerTestsBuilder();
        HudLayer hud = builder.Build();
        View panel = builder.Panel("Panel", 40, 40);
        builder.Game.UI.Layers.Add(panel, 3);

        Action place = () => hud.Place(HudPlaceType.Top, panel, 0);

        place.Should().Throw<InvalidOperationException>();
        hud.Count.Should().Be(0);
    }
}
