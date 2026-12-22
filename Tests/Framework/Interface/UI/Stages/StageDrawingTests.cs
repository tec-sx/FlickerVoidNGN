using System;
using AwesomeAssertions;
using Straylight.Framework.Entities;
using Straylight.Framework.Interface.UI.Stages;
using Straylight.Framework.Presentation.Graphics.Views;

namespace Straylight.Framework.Interface.UI.Tests.Stages;

/// <summary>A shown stage is drawn by a view of its own at its view's place over the interface, clear where it holds nothing.</summary>
public sealed class StageDrawingTests : IDisposable
{
    private readonly StageDrawingTestsBuilder _builder = new StageDrawingTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void AShownStageIsDrawnOverTheInterfaceAtItsPlace()
    {
        Stage stage = _builder.Build();

        _builder.Drawing.Run(3);

        Entity box = stage.Scene.Find(new EntityId(0x5902));
        _builder.Drawing.Game.Graphics!.Meshes.GetLayer(box).Should().Be(StageDrawingTestsBuilder.Layer);
        stage.View.Should().NotBeNull();
        stage.View!.Enabled.Should().BeTrue();
        stage.View.Layer.Should().Be(StageDrawingTestsBuilder.Layer);
        stage.View.Target!.Description.Width.Should().Be(32);
        stage.View.Target.Description.Height.Should().Be(64);
        StageDrawingTestsBuilder.IsRed(_builder.Pixel(16, 32)).Should().BeFalse("the box is drawn there");
        StageDrawingTestsBuilder.IsRed(_builder.Pixel(16, 4)).Should().BeTrue("the stage is clear where it holds nothing");
        StageDrawingTestsBuilder.IsRed(_builder.Pixel(48, 32)).Should().BeTrue();
    }

    [Fact]
    public void AHiddenStageIsNotDrawn()
    {
        Stage stage = _builder.Build();
        _builder.Drawing.Run(3);

        StageListTestsBuilder.FindView(_builder.View).Visibility = Noesis.Visibility.Collapsed;
        _builder.Drawing.Run(2);

        stage.View!.Enabled.Should().BeFalse();
        StageDrawingTestsBuilder.IsRed(_builder.Pixel(16, 32)).Should().BeTrue();
    }

    [Fact]
    public void AStageWhoseViewGrowsIsDrawnAtItsNewSize()
    {
        Stage stage = _builder.Build();
        _builder.Drawing.Run(3);

        bool beyond = StageDrawingTestsBuilder.IsRed(_builder.Pixel(36, 32));

        StageListTestsBuilder.FindView(_builder.View).Width = 48;
        _builder.Drawing.Run(StageList.SettleFrames + 3);

        beyond.Should().BeTrue();
        stage.View!.Target!.Description.Width.Should().Be(48);
        StageDrawingTestsBuilder.IsRed(_builder.Pixel(36, 32)).Should().BeFalse("the metre box now spans 8 to 40 pixels");
        StageDrawingTestsBuilder.IsRed(_builder.Pixel(4, 32)).Should().BeTrue();
    }

    [Fact]
    public void WhileItsViewGrowsItsPictureIsStretchedAndMadeOnceAtTheEnd()
    {
        Stage stage = _builder.Build();
        _builder.Drawing.Run(3);
        Noesis.FrameworkElement view = StageListTestsBuilder.FindView(_builder.View);
        RenderView? first = stage.View;

        for (int i = 1; i <= 8; i++)
        {
            view.Width = 32 + (i * 2);
            _builder.Drawing.Run(1);
        }

        RenderView? growing = stage.View;
        bool stretched = !StageDrawingTestsBuilder.IsRed(_builder.Pixel(36, 32));
        _builder.Drawing.Run(StageList.SettleFrames + 2);

        growing.Should().BeSameAs(first);
        stretched.Should().BeTrue();
        stage.View.Should().NotBeSameAs(first);
        stage.View!.Target!.Description.Width.Should().Be(48);
    }

    [Fact]
    public void AStageFollowsTheMainViewsSettings()
    {
        Stage stage = _builder.Build();
        _builder.Drawing.Run(3);

        _builder.Drawing.Game.Graphics!.MainView.Renderer.FlatLook = true;
        _builder.Drawing.Run(1);

        stage.View!.Renderer.FlatLook.Should().BeTrue();
    }
}
