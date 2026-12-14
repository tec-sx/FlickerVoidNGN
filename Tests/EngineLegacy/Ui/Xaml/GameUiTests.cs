using System.Numerics;

using FlickerVoid.EngineLegacy.Graphics.Commands;

namespace FlickerVoid.EngineLegacy.Ui.Tests.Xaml;

public sealed class GameUiTests : IDisposable
{
    private readonly GameUiTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void DrawsItsControlsOverTheSceneAndLeavesTheSceneElsewhere()
    {
        uint[] pixels = _builder.RenderFrame();

        GameUiTestsBuilder.At(pixels, 10, 10).Should().Be(0xFF0000FF, "the red panel covers the top left");
        GameUiTestsBuilder.At(pixels, 160, 100).Should().Be(GameUiTestsBuilder.Scene);
    }

    [Fact]
    public void DrawsNothingWhileHidden()
    {
        _builder.Ui.Visible = false;

        uint[] pixels = _builder.RenderFrame();

        pixels.Should().OnlyContain(pixel => pixel == GameUiTestsBuilder.Scene);
    }

    [Fact]
    public void FollowsTheWindowsSize()
    {
        _builder.ResizeWindow(GameUiTestsBuilder.Width / 2, GameUiTestsBuilder.Height / 2);

        _builder.RenderFrame();

        _builder.Ui.Surface.Texture!.Description.Width.Should().Be(GameUiTestsBuilder.Width / 2);
        _builder.Ui.Surface.Texture!.Description.Height.Should().Be(GameUiTestsBuilder.Height / 2);
    }

    [Fact]
    public void CapturesThePointerOverItsControlsOnlyWhileVisible()
    {
        _builder.MoveMouse(new Vector2(20, 20));
        _builder.RenderFrame();
        bool shown = _builder.Ui.CapturesPointer;

        _builder.Ui.Visible = false;
        _builder.RenderFrame();
        bool hidden = _builder.Ui.CapturesPointer;

        shown.Should().BeTrue();
        hidden.Should().BeFalse();
    }

    [Fact]
    public void KeepsShowingItsControlsOnFramesWhereNothingChanged()
    {
        _builder.RenderFrame();

        uint[] second = _builder.RenderFrame();
        uint[] third = _builder.RenderFrame();
        uint[] fourth = _builder.RenderFrame();

        GameUiTestsBuilder.At(second, 10, 10).Should().Be(0xFF0000FF);
        GameUiTestsBuilder.At(third, 10, 10).Should().Be(0xFF0000FF);
        GameUiTestsBuilder.At(fourth, 10, 10).Should().Be(0xFF0000FF);
    }

    [Fact]
    public void ShowsAChangeOnTheNextFrame()
    {
        _builder.RenderFrame();
        _builder.RenderFrame();

        _builder.Panel.Background = Noesis.Brushes.Lime;
        uint[] pixels = _builder.RenderFrame();

        GameUiTestsBuilder.At(pixels, 10, 10).Should().Be(0xFF00FF00);
    }

    [Fact]
    public void KeepsWhatDidNotChangeWhenOnlyAPartChanges()
    {
        _builder.RenderFrame();
        _builder.Panel.Background = Noesis.Brushes.Lime;
        _builder.RenderFrame();

        _builder.Panel.Width = 50;
        uint[] narrowed = _builder.RenderFrame();
        uint[] kept = _builder.RenderFrame();

        GameUiTestsBuilder.At(narrowed, 10, 10).Should().Be(0xFF00FF00, "the panel kept the colour of the frame before");
        GameUiTestsBuilder.At(narrowed, 75, 10).Should().Be(GameUiTestsBuilder.Scene, "the part the panel left shows the scene again");
        GameUiTestsBuilder.At(kept, 10, 10).Should().Be(0xFF00FF00);
        GameUiTestsBuilder.At(kept, 160, 100).Should().Be(GameUiTestsBuilder.Scene);
    }

    [Fact]
    public void DrawsItsShownStagesOverItsControlsInsideTheirViews()
    {
        _builder.WithStage();

        uint[] pixels = _builder.RenderFrame();

        GameUiTestsBuilder.At(pixels, 240, 130).Should().Be(0xFF000000, "the stage's black covers its view");
        GameUiTestsBuilder.At(pixels, 200, 100).Should().Be(0xFF000000);
        GameUiTestsBuilder.At(pixels, 279, 159).Should().Be(0xFF000000);
        GameUiTestsBuilder.At(pixels, 199, 130).Should().Be(GameUiTestsBuilder.Scene, "the stage stays inside its view");
        GameUiTestsBuilder.At(pixels, 280, 130).Should().Be(GameUiTestsBuilder.Scene);
        GameUiTestsBuilder.At(pixels, 240, 160).Should().Be(GameUiTestsBuilder.Scene);
        GameUiTestsBuilder.At(pixels, 10, 10).Should().Be(0xFF0000FF);
    }

    [Fact]
    public void TimesItsDrawingOnTheGpuInsideTheTimerThatIsOpen()
    {
        IReadOnlyList<GpuTiming> timings = _builder.RenderTimedFrame();

        timings.Select(timing => timing.Name).Should().Equal("Overlay", "Interface");
        timings.Select(timing => timing.Depth).Should().Equal(0, 1);
    }

    [Fact]
    public void TimesItsStagesApartFromItsControls()
    {
        _builder.WithStage();

        IReadOnlyList<GpuTiming> timings = _builder.RenderTimedFrame();

        timings.Where(timing => timing.Depth == 1).Select(timing => timing.Name).Should().Equal("Interface", "Stages");
    }

    [Fact]
    public void CountsNoesissWorkOnTheFrameItDrew()
    {
        _builder.RenderFrame();

        Noesis.ViewStats stats = _builder.Ui.View.Stats;

        stats.Triangles.Should().BeGreaterThan(0u);
        stats.Draws.Should().BeGreaterThan(0u);
    }
}
