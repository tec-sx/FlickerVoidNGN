using FlickerVoid.EditorLegacy.Core.Music.Arrangements;

namespace FlickerVoid.EditorLegacy.Core.Tests.Music.Arrangements;

public sealed class MarkerViewModelTests
{
    [Fact]
    public void ShowsWhereTheMarkerIsAndPutsItOnALayerOrTheWholeArrangement()
    {
        MarkerViewModelTestsBuilder builder = new();
        MarkerViewModel marker = builder.Build("Turn", 6);

        marker.Place.Should().Be("Street / marker 1 / bar 6");
        marker.LayerChoices.Should().Equal("Whole arrangement", "Bass", "Drums");
        marker.Layer.Should().Be("Whole arrangement");

        marker.Layer = "Drums";
        marker.Bar = 7.5m;
        marker.Name = "Drop";

        marker.Marker.Layer.Should().Be("Drums");
        marker.Marker.Bar.Should().Be(7.5);
        marker.Marker.Name.Should().Be("Drop");
        marker.Layer = "Whole arrangement";
        marker.Marker.Layer.Should().BeEmpty();
        builder.Edits.Should().Be(4);
    }

    [Fact]
    public void RemovesTheMarkerFromItsButton()
    {
        MarkerViewModelTestsBuilder builder = new();
        MarkerViewModel marker = builder.Build("Turn", 6);

        marker.RemoveCommand.Execute(null);

        builder.Removed.Should().Equal("Turn");
    }
}
