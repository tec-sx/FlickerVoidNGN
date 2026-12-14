using Avalonia;
using Avalonia.Controls;

using FlickerVoid.EditorLegacy.Controls;

namespace FlickerVoid.EditorLegacy.Tests.Controls;

public sealed class OverlayBarsTests
{
    private readonly OverlayBarsTestsBuilder _builder = new();

    [Fact]
    public async Task PutsTheBarsAtTheirSidesInOneRowWhenTheyFit()
    {
        await _builder.Run(() =>
        {
            _builder.Views.Bounds.Position.Should().Be(new Point(0, 0));
            _builder.Preview.Bounds.Right.Should().Be(1200);
            _builder.Preview.Bounds.Y.Should().Be(0);
            _builder.Filter.Bounds.Width.Should().Be(300);
            _builder.Filter.Bounds.Center.X.Should().Be(600);
            _builder.Bars.Bounds.Height.Should().Be(30);
        });
    }

    [Fact]
    public async Task ShrinksTheMiddleBarBeforeAnyBarMoves()
    {
        _builder.Width = 760;

        await _builder.Run(() =>
        {
            _builder.Filter.Bounds.Width.Should().BeLessThan(300).And.BeGreaterThanOrEqualTo(140);
            _builder.Filter.Bounds.Y.Should().Be(0);
            _builder.Preview.Bounds.Y.Should().Be(0);
            ShouldNotOverlap(_builder.Views, _builder.Filter, _builder.Preview);
        });
    }

    [Fact]
    public async Task MovesWhatDoesNotFitToTheNextRowRatherThanOverlap()
    {
        _builder.Width = 520;

        await _builder.Run(() =>
        {
            _builder.Views.Bounds.Y.Should().Be(0);
            _builder.Preview.Bounds.Y.Should().BeGreaterThanOrEqualTo(_builder.Views.Bounds.Bottom);
            _builder.Preview.Bounds.Right.Should().Be(520);
            _builder.Bars.Bounds.Height.Should().BeGreaterThan(60);
            ShouldNotOverlap(_builder.Views, _builder.Filter, _builder.Preview);
        });
    }

    [Fact]
    public async Task FoldsABarWiderThanTheViewToItsIconsAndUnfoldsItWithRoomAgain()
    {
        _builder.WithWordedBar = true;
        _builder.Width = 160;

        await _builder.Run(() =>
        {
            bool folded = _builder.Views.Classes.Contains(OverlayBars.CompactClass);
            bool wordsShown = _builder.Words.Any(static word => word.IsVisible);
            double foldedWidth = _builder.Views.Bounds.Width;

            _builder.Window.Width = 1200;
            OverlayBarsTestsBuilder.Settle();

            folded.Should().BeTrue();
            wordsShown.Should().BeFalse("a folded bar shows its icons only");
            foldedWidth.Should().BeLessThanOrEqualTo(160);
            _builder.Views.Classes.Should().NotContain(OverlayBars.CompactClass);
            _builder.Words.Should().OnlyContain(static word => word.IsVisible);
        });
    }

    private static void ShouldNotOverlap(params Control[] bars)
    {
        for (int first = 0; first < bars.Length; first++)
        {
            for (int second = first + 1; second < bars.Length; second++)
            {
                Rect overlap = bars[first].Bounds.Intersect(bars[second].Bounds);
                (overlap.Width * overlap.Height).Should().Be(0, "bars never cover each other");
            }
        }
    }
}
