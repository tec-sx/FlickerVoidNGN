using FlickerVoid.EditorLegacy.Controls.Mix;

namespace FlickerVoid.EditorLegacy.Tests.Controls.Mix;

public sealed class DecibelScaleTests
{
    [Fact]
    public void SpacesTheFadersMarksAsTheDesignsDoWithTheQuietEndSqueezed()
    {
        double[] marks = [6, 0, -6, -12, -24, -48];

        double[] places = [.. marks.Select(DecibelScale.ToFader)];

        places.Should().Equal([1, 0.79, 0.58, 0.37, 0.04, 0], (a, b) => Math.Abs(a - b) < 1e-9, "the designs put 0 dB a fifth down and -24 at the foot");
        DecibelScale.ToFader(-60).Should().Be(0);
        DecibelScale.ToFader(12).Should().Be(1);
    }

    [Theory]
    [InlineData(4.5)]
    [InlineData(-3)]
    [InlineData(-18)]
    [InlineData(-40)]
    public void ReadsBackTheDecibelsOfAPlaceOnTheFader(double decibels)
    {
        double place = DecibelScale.ToFader(decibels);

        DecibelScale.FromFader(place).Should().BeApproximately(decibels, 1e-9);
    }
}
