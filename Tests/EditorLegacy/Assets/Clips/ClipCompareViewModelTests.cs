using FlickerVoid.EditorLegacy.Assets.Clips;

namespace FlickerVoid.EditorLegacy.Assets.Tests.Clips;

public sealed class ClipCompareViewModelTests : IDisposable
{
    private readonly ClipToolViewModelTestsBuilder _builder = new();

    [Fact]
    public void ComparingSetsTheSourceOnTheLeftBesideTheChosenPresetOnTheRight()
    {
        ClipCompressionViewModel dock = _builder.OpenCompression(_builder.WithOpenDoor().Open());
        ClipCompareViewModel compare = dock.Compare;

        compare.IsOn = true;

        compare.Left!.Name.Should().Be("Source");
        compare.Right!.Name.Should().Be("Body");
        compare.LeftClip.Should().BeNull("the source plays the model's own take");
        compare.RightClip.Should().NotBeNull();
        compare.LeftLabel.Should().Be("Source · 7.1 KB · 61 frames");
        compare.RightLabel.Should().StartWith("Body · ").And.EndWith(" ×");
        compare.Exaggerate.Should().Be(20);
        compare.ShowsHeat.Should().BeTrue();
    }

    [Fact]
    public void TheRightsErrorsAtATimeAreEachJointsAtTheNearestFrame()
    {
        ClipCompressionViewModel dock = _builder.OpenCompression(_builder.WithOpenDoor().Open());
        ClipCompareViewModel compare = dock.Compare;
        compare.IsOn = true;
        compare.Right = dock.Rows.Single(static row => row.Name == "Crowd");

        IReadOnlyDictionary<string, float> errors = compare.ErrorsAt(1.0);

        errors.Keys.Should().Contain("hand");
        errors["hand"].Should().BeGreaterThan(0);
        compare.ErrorsAt(0.5).Should().NotBeSameAs(errors);
    }

    [Fact]
    public void TheSidesStayOnTheirPresetsWhenTheDockMeasuresAgain()
    {
        ClipCompressionViewModel dock = _builder.OpenCompression(_builder.WithOpenDoor().Open());
        ClipCompareViewModel compare = dock.Compare;
        compare.IsOn = true;
        compare.Left = dock.Rows.Single(static row => row.Name == "Fine");

        dock.Refresh();

        compare.Left!.Name.Should().Be("Fine");
        compare.LeftClip.Should().NotBeNull();
        compare.Right!.Name.Should().Be("Body");
    }

    public void Dispose() => _builder.Dispose();
}
