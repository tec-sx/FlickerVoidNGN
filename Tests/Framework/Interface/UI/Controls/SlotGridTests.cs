using AwesomeAssertions;

namespace Straylight.Framework.Interface.UI.Tests.Controls;

/// <summary>Children sit in slots of one size, row after row, with the spacing between them; the grid is as wide as its columns.</summary>
public sealed class SlotGridTests
{
    [Fact]
    public void LaysTheCellsRowAfterRowInTheirSlots()
    {
        using SlotGridTestsBuilder builder = new SlotGridTestsBuilder();

        builder.CellAt(25, 20).Should().Be("1");
        builder.CellAt(85, 20).Should().Be("2");
        builder.CellAt(145, 20).Should().Be("3");
        builder.CellAt(25, 70).Should().Be("4");
        builder.CellAt(25, 120).Should().Be("7");
        builder.CellAt(55, 20).Should().BeNull("the spacing lies between the slots");
        builder.CellAt(85, 120).Should().BeNull("the last row is short");
    }

    [Fact]
    public void IsAsLargeAsItsColumnsAndRows()
    {
        using SlotGridTestsBuilder builder = new SlotGridTestsBuilder();

        builder.Cells.ActualWidth.Should().Be(170);
        builder.Cells.ActualHeight.Should().Be(140);
    }
}
