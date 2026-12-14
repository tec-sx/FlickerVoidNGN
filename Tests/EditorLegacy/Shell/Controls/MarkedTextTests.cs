using FlickerVoid.EditorLegacy.Controls;

namespace FlickerVoid.EditorLegacy.Tests.Controls;

public sealed class MarkedTextTests
{
    [Fact]
    public void SplitsATextIntoPlainAndBoldPartsByItsMarks()
    {
        IReadOnlyList<MarkedPart> parts = MarkedText.Split("Asked by **Inn Room** in Main. Back to **Street**.");

        parts.Should().Equal(
            new MarkedPart("Asked by ", false),
            new MarkedPart("Inn Room", true),
            new MarkedPart(" in Main. Back to ", false),
            new MarkedPart("Street", true),
            new MarkedPart(".", false));
    }

    [Fact]
    public void KeepsAnUnclosedMarkAsWritten()
    {
        MarkedText.Split("2 ** 3").Should().Equal(new MarkedPart("2 ** 3", false));
    }
}
