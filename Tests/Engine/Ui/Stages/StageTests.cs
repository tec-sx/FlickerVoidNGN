using Arch.Core;

using System.Numerics;

using Avalonia;
using Avalonia.Controls;

using FlickerVoid.Engine.Platform.Input;
using FlickerVoid.Engine.Ui.Surfaces;

using FlickerVoid.Engine.Ui.Stages;

namespace FlickerVoid.Engine.Ui.Tests.Stages;

public sealed class StageTests : IDisposable
{
    private readonly StageTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void LoadsItsSceneIntoAWorldOfItsOwn()
    {
        Stage stage = _builder.Build();

        stage.World.Should().NotBeSameAs(_builder.Game.World);
        stage.World.CountEntities(new QueryDescription()).Should().Be(2);
        _builder.Game.World.CountEntities(new QueryDescription()).Should().Be(0);
    }

    [Fact]
    public void DrawsTheCamerasViewIntoATextureOnlyWhileShown()
    {
        Stage stage = _builder.Build();

        bool hidden = _builder.Draw(stage);
        stage.Area = new PixelRect(0, 0, 64, 48);
        stage.IsShown = true;
        bool shown = _builder.Draw(stage);

        hidden.Should().BeFalse("a hidden stage draws nothing");
        shown.Should().BeTrue();
        stage.Texture!.Description.Width.Should().Be(64);
        stage.Texture.Description.Height.Should().Be(48);
        _builder.Errors.Should().BeEmpty();
    }

    [Fact]
    public void TurnsItsTurntablesAsItUpdatesAndIsDragged()
    {
        Stage stage = _builder.Build();

        stage.Update(0.5f);
        stage.Drag(10);

        _builder.Yaw(stage).Should().BeApproximately(45, 0.01f);
    }

    [Fact]
    public void ItsViewShowsItAtItsPlaceAndSizeAndTurnsItWhenDragged()
    {
        Stage stage = _builder.Build();
        StageView view = StageTestsBuilder.View(stage);
        using UiSurface surface = new(StageTestsBuilder.Room(view), 120, 90);
        InputState input = new();
        surface.Update(input);

        input.MoveMouse(new Vector2(30, 35));
        surface.Update(input);
        input.PressButton(Silk.NET.Input.MouseButton.Left);
        surface.Update(input);
        input.EndFrame();
        input.MoveMouse(new Vector2(50, 35));
        surface.Update(input);

        stage.IsShown.Should().BeTrue();
        stage.Area.Should().Be(new PixelRect(10, 5, 80, 60));
        _builder.Yaw(stage).Should().BeApproximately(10, 0.01f);
    }

    [Fact]
    public void ItsViewLeavesTheInterfacesDrawingUnchangedAsTheStageTurns()
    {
        Stage stage = _builder.Build();
        StageView view = StageTestsBuilder.View(stage);
        using UiSurface surface = new(StageTestsBuilder.Room(view), 120, 90);
        InputState input = new();
        surface.Update(input);
        surface.Draw();

        stage.Update(0.5f);
        _builder.Draw(stage);
        surface.Update(input);
        bool changed = surface.Draw();

        changed.Should().BeFalse("the interface draws the stage on the GPU, not into its controls");
    }

    [Fact]
    public void HidesWhenItsViewLeavesTheInterface()
    {
        Stage stage = _builder.Build();
        StageView view = StageTestsBuilder.View(stage);
        Grid room = StageTestsBuilder.Room(view);
        using UiSurface surface = new(room, 120, 90);
        InputState input = new();
        surface.Update(input);

        room.Children.Clear();
        surface.Update(input);

        stage.IsShown.Should().BeFalse();
    }
}
