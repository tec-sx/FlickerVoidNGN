using System.Numerics;

namespace FlickerVoid.EngineLegacy.Ui.Tests.Xaml;

public sealed class XamlSurfaceTests : IDisposable
{
    private const uint Red = 0xFF0000FF;
    private const uint Lime = 0xFF00FF00;

    private readonly XamlSurfaceTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void DrawsItsControlsAndLeavesTheRestTransparent()
    {
        uint[] pixels = _builder.RenderFrame();

        XamlSurfaceTestsBuilder.At(pixels, 10, 10).Should().Be(Red);
        XamlSurfaceTestsBuilder.At(pixels, 99, 59).Should().Be(Red);
        XamlSurfaceTestsBuilder.At(pixels, 100, 10).Should().Be(0u);
        XamlSurfaceTestsBuilder.At(pixels, 160, 100).Should().Be(0u);
    }

    [Fact]
    public void DrawsAGroupWithItsOpacityAsOne()
    {
        _builder.Panel.Opacity = 0.5f;

        uint[] pixels = _builder.RenderFrame();

        uint alpha = XamlSurfaceTestsBuilder.At(pixels, 10, 10) >> 24;
        alpha.Should().BeInRange(126u, 129u, "the panel is drawn half see-through, through an offscreen group");
    }

    [Fact]
    public void DrawsTextAndImagesInsideAGroup()
    {
        _builder.WithShapes();
        _builder.Surface.View.Content.Opacity = 0.5f;

        uint[] pixels = _builder.RenderFrame();

        uint alpha = XamlSurfaceTestsBuilder.At(pixels, 10, 10) >> 24;
        alpha.Should().BeInRange(126u, 129u);
    }

    [Fact]
    public void DrawsTwoShapesInsideAGroup()
    {
        _builder.Panel.Child = new Noesis.Border { Width = 20, Height = 20, Background = Noesis.Brushes.Lime };
        _builder.Panel.Opacity = 0.5f;

        uint[] pixels = _builder.RenderFrame();

        (XamlSurfaceTestsBuilder.At(pixels, 60, 40) >> 24).Should().BeInRange(126u, 129u);
    }

    [Fact]
    public void DrawsAMaskedImage()
    {
        _builder.WithShapes();
        Noesis.ImageBrush mask = new() { ImageSource = new Noesis.BitmapImage(new Uri("/Images/Quarters.png", UriKind.Relative)) };
        _builder.Picture.OpacityMask = mask;

        uint[] pixels = _builder.RenderFrame();

        (XamlSurfaceTestsBuilder.At(pixels, 10, 10) >> 24).Should().Be(255u);
    }

    [Fact]
    public void DrawsAgainOnlyWhenTheControlsChange()
    {
        _builder.RenderFrame();

        _builder.RenderFrame();
        bool idle = _builder.Surface.Redrew;
        _builder.Panel.Background = Noesis.Brushes.Lime;
        uint[] changed = _builder.RenderFrame();
        bool afterChange = _builder.Surface.Redrew;

        idle.Should().BeFalse();
        afterChange.Should().BeTrue();
        XamlSurfaceTestsBuilder.At(changed, 10, 10).Should().Be(Lime);
    }

    [Fact]
    public void KeepsItsDrawingOnFramesWhereNothingChanged()
    {
        _builder.RenderFrame();

        uint[] second = _builder.RenderFrame();
        uint[] third = _builder.RenderFrame();

        XamlSurfaceTestsBuilder.At(second, 10, 10).Should().Be(Red);
        XamlSurfaceTestsBuilder.At(third, 10, 10).Should().Be(Red);
    }

    [Fact]
    public void CapturesThePointerOnlyOverItsControls()
    {
        _builder.Input.MoveMouse(new Vector2(20, 20));
        _builder.RenderFrame();
        bool over = _builder.Surface.View.CapturesPointer;
        _builder.Input.MoveMouse(new Vector2(200, 150));
        _builder.RenderFrame();
        bool away = _builder.Surface.View.CapturesPointer;

        over.Should().BeTrue();
        away.Should().BeFalse();
    }

    [Fact]
    public void FollowsANewSize()
    {
        _builder.Surface.View.Resize(160, 100);

        _builder.RenderFrame();

        _builder.Surface.Texture!.Description.Width.Should().Be(160);
        _builder.Surface.Texture!.Description.Height.Should().Be(100);
    }

    [Fact]
    public void ReadsImagesAndFontsFromTheAssembly()
    {
        _builder.WithShapes();

        uint[] pixels = _builder.RenderFrame();

        XamlSurfaceTestsBuilder.At(pixels, 10, 10).Should().Be(Red, "the image's top left quarter is red");
        XamlSurfaceTestsBuilder.At(pixels, 30, 10).Should().Be(Lime);
        XamlSurfaceTestsBuilder.At(pixels, 30, 30).Should().Be(0xFFFFFFFF);
        Noesis.TextBlock text = (Noesis.TextBlock)_builder.Surface.View.Content.FindName("Text");
        text.ActualWidth.Should().BeInRange(80, 120, "Rajdhani sets the line about 100 pixels wide at 17");
        int lit = 0;
        for (int y = 60; y < 85; y++)
        {
            for (int x = 0; x < 120; x++)
            {
                if ((XamlSurfaceTestsBuilder.At(pixels, x, y) >> 24) > 128)
                {
                    lit++;
                }
            }
        }

        lit.Should().BeGreaterThan(100, "the text's glyphs are drawn");
    }
}
