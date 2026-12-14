using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;

using FlickerVoid.EditorLegacy.Controls.Lists;

namespace FlickerVoid.EditorLegacy.Tests.Controls.Lists;

public sealed class RowListTests
{
    private readonly RowListTestsBuilder _builder = new();

    [Fact]
    public async Task DrawsItsRowsOnAWellDarkerThanThePanel()
    {
        await _builder.Run(() =>
        {
            var well = (ISolidColorBrush)_builder.List.Background!;
            var panel = (ISolidColorBrush)_builder.PanelBrush!;

            well.Should().BeSameAs(_builder.WellBrush);
            Brightness(well.Color).Should().BeLessThan(Brightness(panel.Color));
        });
    }

    [Fact]
    public async Task PutsItsAddButtonUnderItsRowsAndToldWhenItIsClicked()
    {
        await _builder.Run(() =>
        {
            var add = _builder.List.AddButton!;
            var lastRow = _builder.List.ContainerFromIndex(1)!;

            add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Point? foot = lastRow.TranslatePoint(new Point(0, lastRow.Bounds.Height), _builder.List);
            Point? top = add.TranslatePoint(default, _builder.List);
            add.IsVisible.Should().BeTrue();
            top!.Value.Y.Should().BeGreaterThanOrEqualTo(foot!.Value.Y);
            _builder.AddClicks.Should().Be(1);
        });
    }

    [Fact]
    public async Task HasNoAddButtonWithoutItsText()
    {
        _builder.AddText = null;

        await _builder.Run(() => _builder.List.AddButton!.IsVisible.Should().BeFalse());
    }

    [Fact]
    public async Task KeepsNoChoiceAmongRowsOfValues()
    {
        _builder.IsSelectable = false;

        await _builder.Run(() =>
        {
            _builder.List.SelectedIndex = 0;

            _builder.List.SelectedItem.Should().BeNull();
            _builder.List.ContainerFromIndex(0)!.Classes.Should().Contain(RowList.ValueRowClass);
        });
    }

    [Fact]
    public async Task ChoosesARowWhenItsRowsAreChosen()
    {
        await _builder.Run(() =>
        {
            _builder.List.SelectedIndex = 1;

            _builder.List.SelectedItem.Should().Be("Spine");
            _builder.List.ContainerFromIndex(1)!.Classes.Should().NotContain(RowList.ValueRowClass);
        });
    }

    private static double Brightness(Color color) => (0.2126 * color.R) + (0.7152 * color.G) + (0.0722 * color.B);
}
