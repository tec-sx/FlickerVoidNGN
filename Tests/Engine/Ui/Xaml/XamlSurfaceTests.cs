using System.Numerics;

namespace FlickerVoid.Engine.Ui.Tests.Xaml;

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
        bool over = _builder.Surface.CapturesPointer;
        _builder.Input.MoveMouse(new Vector2(200, 150));
        _builder.RenderFrame();
        bool away = _builder.Surface.CapturesPointer;

        over.Should().BeTrue();
        away.Should().BeFalse();
    }

    [Fact]
    public void FollowsANewSize()
    {
        _builder.Surface.Resize(160, 100);

        _builder.RenderFrame();

        _builder.Surface.Texture!.Description.Width.Should().Be(160);
        _builder.Surface.Texture!.Description.Height.Should().Be(100);
    }
}
