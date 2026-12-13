using Arch.Core;

using System.Numerics;

using System.Drawing;

using FlickerVoid.EngineLegacy.Platform.Input;

using FlickerVoid.EngineLegacy.Ui.Stages;
using FlickerVoid.EngineLegacy.Ui.Xaml;

namespace FlickerVoid.EngineLegacy.Ui.Tests.Stages;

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
        stage.Area = new Rectangle(0, 0, 64, 48);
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
        using XamlView surface = new(StageTestsBuilder.Room(view), 120, 90);
        InputState input = new();
        surface.Update(input, 0);

        input.MoveMouse(new Vector2(30, 35));
        surface.Update(input, 0);
        input.PressButton(Silk.NET.Input.MouseButton.Left);
        surface.Update(input, 0);
        input.EndFrame();
        input.MoveMouse(new Vector2(50, 35));
        surface.Update(input, 0);

        stage.IsShown.Should().BeTrue();
        stage.Area.Should().Be(new Rectangle(10, 5, 80, 60));
        _builder.Yaw(stage).Should().BeApproximately(10, 0.01f);
    }

    [Fact]
    public void ItsViewShowsItInThePixelsOfAScaledInterface()
    {
        Stage stage = _builder.Build();
        StageView view = StageTestsBuilder.View(stage);
        using XamlView surface = new(StageTestsBuilder.Room(view), 120, 90);
        surface.LayoutSize = new Vector2(60, 45);

        surface.Update(new InputState(), 0);

        stage.Area.Should().Be(new Rectangle(20, 10, 160, 120));
    }

    [Fact]
    public void ItsViewFollowsItWhenItMovesWithoutALayout()
    {
        Stage stage = _builder.Build();
        StageView view = StageTestsBuilder.View(stage);
        Noesis.Grid room = StageTestsBuilder.Room(view);
        using XamlView surface = new(room, 120, 90);
        InputState input = new();
        surface.Update(input, 0);

        room.RenderTransform = new Noesis.TranslateTransform { X = 7 };
        surface.Update(input, 1f / 60);

        stage.Area.Should().Be(new Rectangle(17, 5, 80, 60));
    }

    [Fact]
    public void ItsViewLeavesTheInterfacesDrawingUnchangedAsTheStageTurns()
    {
        Stage stage = _builder.Build();
        StageView view = StageTestsBuilder.View(stage);
        using XamlView interfaceView = new(StageTestsBuilder.Room(view), 120, 90);
        using XamlSurface surface = new(_builder.Device, interfaceView);
        InputState input = new();
        interfaceView.Update(input, 0);
        _builder.Draw(surface);

        stage.Update(0.5f);
        _builder.Draw(stage);
        interfaceView.Update(input, 1f / 60);
        bool changed = _builder.Draw(surface);

        changed.Should().BeFalse("the interface draws the stage on the GPU, not into its controls");
    }

    [Fact]
    public void HidesWhenItsViewLeavesTheInterface()
    {
        Stage stage = _builder.Build();
        StageView view = StageTestsBuilder.View(stage);
        Noesis.Grid room = StageTestsBuilder.Room(view);
        using XamlView surface = new(room, 120, 90);
        InputState input = new();
        surface.Update(input, 0);

        room.Children.Clear();
        surface.Update(input, 0);

        stage.IsShown.Should().BeFalse();
    }
}
