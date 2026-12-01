using System.Numerics;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

using FlickerVoid.Engine.Ui.Surfaces;

using Silk.NET.Input;

namespace FlickerVoid.Engine.Ui.Tests.Surfaces;

public sealed class UiSurfaceTests : IDisposable
{
    private readonly UiSurfaceTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void ItsControlsAreDrawnOverTransparentPixels()
    {
        UiSurface surface = _builder.Build();

        surface.Draw();

        UiSurfaceTestsBuilder.At(surface, 10, 10).Should().Be(((byte)255, (byte)0, (byte)0, (byte)255));
        UiSurfaceTestsBuilder.At(surface, 160, 100).A.Should().Be(0);
    }

    [Fact]
    public void ClicksReachItsButtons()
    {
        UiSurface surface = _builder.Build();
        _builder.Input.MoveMouse(new Vector2(280, 180));
        surface.Update(_builder.Input);
        _builder.Input.EndFrame();

        _builder.Input.PressButton(MouseButton.Left);
        surface.Update(_builder.Input);
        _builder.Input.EndFrame();
        _builder.Input.ReleaseButton(MouseButton.Left);
        surface.Update(_builder.Input);

        _builder.Clicks.Should().Be(1);
    }

    [Fact]
    public void AControlShownInADrawingCanBeClickedRightAfter()
    {
        UiSurface surface = _builder.Build();
        _builder.Button.IsVisible = false;
        _builder.Input.MoveMouse(new Vector2(280, 180));
        surface.Update(_builder.Input);
        _builder.Input.EndFrame();
        surface.Draw();

        _builder.Button.IsVisible = true;
        surface.Draw();
        _builder.Click();

        _builder.Clicks.Should().Be(1);
    }

    [Fact]
    public void AControlStaysUnderThePointerWhileOthersChange()
    {
        UiSurface surface = _builder.Build();
        _builder.Input.MoveMouse(new Vector2(280, 180));
        surface.Update(_builder.Input);
        _builder.Input.EndFrame();
        bool over = _builder.Button.IsPointerOver;

        for (int frame = 0; frame < 3; frame++)
        {
            _builder.Panel.Width += 1;
            surface.Update(_builder.Input);
            surface.Draw();
        }

        over.Should().BeTrue();
        _builder.Button.IsPointerOver.Should().BeTrue();
    }

    [Fact]
    public void TypedTextReachesTheTextBoxThatWasClicked()
    {
        UiSurface surface = _builder.Build();
        TextBox box = _builder.Add(new TextBox { Width = 120, Height = 32 });
        surface.Draw();
        _builder.Input.MoveMouse(new Vector2(160, 100));
        _builder.Click();

        _builder.Input.TypeText('f');
        _builder.Input.TypeText('o');
        _builder.Input.TypeText('x');
        surface.Update(_builder.Input);

        box.IsFocused.Should().BeTrue();
        box.Text.Should().Be("fox");
    }

    [Fact]
    public void KeysReachTheFocusedControl()
    {
        UiSurface surface = _builder.Build();
        TextBox box = _builder.Add(new TextBox { Width = 120, Height = 32, Text = "fox" });
        surface.Draw();
        _builder.Input.MoveMouse(new Vector2(160, 100));
        _builder.Click();
        box.CaretIndex = 3;

        _builder.Input.PressKey(Key.Backspace);
        surface.Update(_builder.Input);
        _builder.Input.EndFrame();
        _builder.Input.ReleaseKey(Key.Backspace);
        surface.Update(_builder.Input);

        box.Text.Should().Be("fo");
    }

    [Fact]
    public void TheWheelScrollsWhatIsUnderThePointer()
    {
        UiSurface surface = _builder.Build();
        Border tall = new() { Height = 1000, Background = Brushes.Blue };
        ScrollViewer scroller = _builder.Add(new ScrollViewer { Width = 120, Height = 80, Content = tall });
        surface.Draw();
        _builder.Input.MoveMouse(new Vector2(160, 100));
        surface.Update(_builder.Input);
        _builder.Input.EndFrame();

        _builder.Input.Scroll(-1);
        surface.Update(_builder.Input);

        scroller.Offset.Y.Should().BeGreaterThan(0);
    }

    [Fact]
    public void OnlyADrawingPaintsItsControls()
    {
        UiSurface surface = _builder.Build();
        PaintCounter counter = _builder.Add(new PaintCounter { Width = 60, Height = 40 });
        surface.Update(_builder.Input);
        surface.Draw();
        int drawn = counter.Painted;

        for (int frame = 0; frame < 5; frame++)
        {
            counter.InvalidateVisual();
            _builder.Input.MoveMouse(new Vector2(20 + frame, 20));
            _builder.Input.TypeText('w');
            surface.Update(_builder.Input);
            _builder.Input.EndFrame();
        }

        int afterInput = counter.Painted;
        surface.Draw();

        drawn.Should().BeGreaterThan(0);
        afterInput.Should().Be(drawn, "handing the mouse and typed text over paints nothing");
        counter.Painted.Should().Be(drawn + 1);
    }

    [Fact]
    public void ItCapturesThePointerOnlyOverItsControls()
    {
        UiSurface surface = _builder.Build();

        _builder.Input.MoveMouse(new Vector2(20, 20));
        surface.Update(_builder.Input);
        bool overPanel = surface.CapturesPointer;
        _builder.Input.MoveMouse(new Vector2(160, 100));
        surface.Update(_builder.Input);
        bool overNothing = surface.CapturesPointer;

        overPanel.Should().BeTrue();
        overNothing.Should().BeFalse();
    }

    [Fact]
    public void ItFollowsTheWindowsSize()
    {
        UiSurface surface = _builder.Build();

        surface.Resize(640, 400);

        surface.Width.Should().Be(640);
        surface.Height.Should().Be(400);
        surface.Draw();
        UiSurfaceTestsBuilder.At(surface, 640 - 10, 400 - 10).A.Should().BeGreaterThan(0, "the button moved to the new bottom right corner");
    }

    [Fact]
    public void ItTellsWhetherADrawingLooksDifferentFromTheLast()
    {
        UiSurface surface = _builder.Build();

        bool first = surface.Draw();
        surface.Update(_builder.Input);
        bool same = surface.Draw();
        _builder.Panel.Background = Brushes.Lime;
        surface.Update(_builder.Input);
        bool recoloured = surface.Draw();

        first.Should().BeTrue("nothing was drawn before");
        same.Should().BeFalse("nothing changed");
        recoloured.Should().BeTrue("the panel took a new colour");
        UiSurfaceTestsBuilder.At(surface, 10, 10).Should().Be(((byte)0, (byte)255, (byte)0, (byte)255));
    }

    [Fact]
    public void ItTellsWhereADrawingChanged()
    {
        UiSurface surface = _builder.Build();
        surface.Draw();
        PixelRect first = surface.Changed;
        surface.Update(_builder.Input);
        surface.Draw();
        PixelRect same = surface.Changed;

        _builder.Panel.Background = Brushes.Lime;
        surface.Update(_builder.Input);
        surface.Draw();

        first.Should().Be(new PixelRect(0, 0, UiSurfaceTestsBuilder.Width, UiSurfaceTestsBuilder.Height), "nothing was drawn before");
        same.Should().Be(default(PixelRect), "nothing changed");
        surface.Changed.Should().Be(new PixelRect(0, 0, 100, 60), "only the panel took a new colour");
    }

    [Fact]
    public void APartThatHidesLeavesItsPlaceClear()
    {
        UiSurface surface = _builder.Build();
        surface.Draw();

        _builder.Panel.IsVisible = false;
        surface.Update(_builder.Input);
        bool changed = surface.Draw();

        changed.Should().BeTrue();
        surface.Changed.Should().Be(new PixelRect(0, 0, 100, 60), "only its place");
        UiSurfaceTestsBuilder.At(surface, 10, 10).A.Should().Be(0);
    }

    [Fact]
    public void PartsOverOthersAreBlendedOverThem()
    {
        UiSurface surface = _builder.Build();
        Border veil = new()
        {
            Width = 50,
            Height = 50,
            Background = new SolidColorBrush(Colors.Blue, 0.5),
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top,
        };
        ((Grid)surface.Content).Children.Add(veil);
        surface.Update(_builder.Input);

        surface.Draw();

        (byte red, byte green, byte blue, byte alpha) = UiSurfaceTestsBuilder.At(surface, 10, 10);
        red.Should().BeInRange(126, 129, "half the red panel shows through the veil");
        green.Should().Be(0);
        blue.Should().BeInRange(126, 129);
        alpha.Should().Be(255);
        UiSurfaceTestsBuilder.At(surface, 75, 10).Should().Be(((byte)255, (byte)0, (byte)0, (byte)255), "the panel beside the veil is as it was");
    }

    [Fact]
    public void APartWithAHigherZIndexIsDrawnOverTheOnesAfterIt()
    {
        UiSurface surface = _builder.Build();
        _builder.Panel.ZIndex = 1;
        Border later = new()
        {
            Width = 50,
            Height = 50,
            Background = Brushes.Blue,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top,
        };
        _builder.Add(later);

        surface.Draw();

        UiSurfaceTestsBuilder.At(surface, 10, 10).Should().Be(((byte)255, (byte)0, (byte)0, (byte)255), "the panel is over the square added after it");
    }

    [Fact]
    public void APartTurnedByItsOwnTransformIsDrawnWhereItStands()
    {
        UiSurface surface = _builder.Build();
        _builder.Panel.Child = new Border
        {
            Width = 20,
            Height = 20,
            Background = Brushes.Blue,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top,
        };
        _builder.Panel.RenderTransform = new RotateTransform(180);

        surface.Draw();

        UiSurfaceTestsBuilder.At(surface, 5, 5).Should().Be(((byte)255, (byte)0, (byte)0, (byte)255), "the panel stays in its corner");
        UiSurfaceTestsBuilder.At(surface, 95, 55).Should().Be(((byte)0, (byte)0, (byte)255, (byte)255), "its square turned to the opposite corner");
    }

    [Fact]
    public void ADrawingAfterAResizeLooksDifferent()
    {
        UiSurface surface = _builder.Build();
        surface.Draw();

        surface.Resize(640, 400);

        surface.Draw().Should().BeTrue();
    }
}
