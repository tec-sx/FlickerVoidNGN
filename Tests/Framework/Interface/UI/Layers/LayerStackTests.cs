using System;
using System.Numerics;
using AwesomeAssertions;
using Straylight.Framework.Interface.UI.Layers;
using Straylight.Framework.Interface.UI.Views;

namespace Straylight.Framework.Interface.UI.Tests.Layers;

/// <summary>Views are laid over each other by their order, and leave as they are removed or disposed.</summary>
public sealed class LayerStackTests
{
    [Fact]
    public void AHigherOrderLiesOverALowerOne()
    {
        using LayerStackTestsBuilder builder = new LayerStackTestsBuilder();
        LayerStack layers = builder.Build();
        View high = builder.Filled("High");
        View low = builder.Filled("Low");

        layers.Add(high, 5);
        layers.Add(low, 1);
        builder.Game.Frame();

        layers[0].Should().BeSameAs(low);
        layers[1].Should().BeSameAs(high);
        Noesis.Visual over = (Noesis.Visual)builder.Game.UI.FindTopElement(new Vector2(600, 300))!;
        ((Noesis.FrameworkElement)over).Name.Should().Be("High");
    }

    [Fact]
    public void OfTwoEqualOrdersTheLaterLiesOver()
    {
        using LayerStackTestsBuilder builder = new LayerStackTestsBuilder();
        LayerStack layers = builder.Build();
        View first = builder.Filled("First");
        View second = builder.Filled("Second");

        layers.Add(first, LayerStack.HudOrder);
        layers.Add(second, LayerStack.HudOrder);

        layers[1].Should().BeSameAs(second);
        layers.GetOrder(second).Should().Be(LayerStack.HudOrder);
    }

    [Fact]
    public void ARemovedViewIsHitNoMore()
    {
        using LayerStackTestsBuilder builder = new LayerStackTestsBuilder();
        LayerStack layers = builder.Build();
        View block = builder.Block();
        layers.Add(block, 0);
        builder.Game.Frame();
        bool before = builder.Game.UI.IsOverView(new Vector2(50, 50));

        bool removed = layers.Remove(block);
        builder.Game.Frame();

        before.Should().BeTrue();
        removed.Should().BeTrue();
        builder.Game.UI.IsOverView(new Vector2(50, 50)).Should().BeFalse();
        layers.Remove(block).Should().BeFalse();
    }

    [Fact]
    public void AViewShowsInOnePlaceAtATime()
    {
        using LayerStackTestsBuilder builder = new LayerStackTestsBuilder();
        LayerStack layers = builder.Build();
        View block = builder.Block();
        layers.Add(block, 0);

        Action again = () => layers.Add(block, 1);

        again.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void ADisposedViewLeavesTheLayers()
    {
        using LayerStackTestsBuilder builder = new LayerStackTestsBuilder();
        LayerStack layers = builder.Build();
        View block = builder.Block();
        layers.Add(block, 0);

        block.Dispose();
        builder.Game.Frame();

        layers.Count.Should().Be(0);
        builder.Game.UI.IsOverView(new Vector2(50, 50)).Should().BeFalse();
    }

    [Fact]
    public void AHiddenViewIsHitByNothing()
    {
        using LayerStackTestsBuilder builder = new LayerStackTestsBuilder();
        LayerStack layers = builder.Build();
        View block = builder.Block();
        layers.Add(block, 0);

        block.IsVisible = false;
        builder.Game.Frame();

        builder.Game.UI.IsOverView(new Vector2(50, 50)).Should().BeFalse();
        layers.Count.Should().Be(1);
    }
}
