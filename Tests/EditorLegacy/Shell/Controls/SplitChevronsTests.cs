using Avalonia.Controls;

namespace FlickerVoid.EditorLegacy.Tests.Controls;

public sealed class SplitChevronsTests
{
    private readonly SplitChevronsTestsBuilder _builder = new();

    [Fact]
    public async Task GivesOnePaneTheWholeWidthAndPutsTheSplitBackOnASecondClick()
    {
        await _builder.Run(() =>
        {
            _builder.Chevrons.Toggle(2);
            SplitChevronsTestsBuilder.Settle();
            double full = _builder.Second.Bounds.Width;
            bool firstShown = _builder.First.IsVisible;

            _builder.Chevrons.Toggle(2);
            SplitChevronsTestsBuilder.Settle();

            full.Should().Be(800);
            firstShown.Should().BeFalse();
            _builder.Chevrons.Full.Should().BeNull();
            _builder.First.IsVisible.Should().BeTrue();
            _builder.Grid.ColumnDefinitions[0].Width.Should().Be(new GridLength(300));
            _builder.First.Bounds.Width.Should().Be(300);
        });
    }
}
