using Straylight.Editor.Core.Inspector;

namespace Straylight.Editor.Core.Tests.Inspector;

public sealed class ReadOnlyFieldViewModelTests
{
    [Fact]
    public void ASolidsPointsAndFacesShowAsCounts()
    {
        string solid = "{ \"points\": [[0, 0, 0], [1, 0, 0], [0, 1, 0], [0, 0, 1]], \"faces\": [[0, 2, 1], [0, 1, 3], [0, 3, 2], [1, 2, 3]] }";

        ReadOnlyFieldViewModel points = ReadOnlyFieldViewModelTestsBuilder.Build(solid, "points");
        ReadOnlyFieldViewModel faces = ReadOnlyFieldViewModelTestsBuilder.Build(solid, "faces");

        points.Text.Should().Be("4 points");
        faces.Text.Should().Be("4 faces");
    }

    [Fact]
    public void AnythingElseShowsAsWritten()
    {
        ReadOnlyFieldViewModel mixed = ReadOnlyFieldViewModelTestsBuilder.Build("{ \"odd\": [1, \"two\"] }", "odd");

        mixed.Text.Should().Contain("two");
    }
}
