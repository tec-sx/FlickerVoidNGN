using System.Numerics;
using Straylight.Framework.Painting.Outlines;

namespace Straylight.Framework.Painting.Tests.Outlines;

/// <summary>An icon's path is read as SVG files write it, every letter of it, and a wrong one says where.</summary>
public sealed class OutlineReaderTests
{
    [Theory]
    [InlineData("M 2,1 L 12,1 L 12,6 L 2,6 Z")]
    [InlineData("M2 1L12 1 12 6 2 6z")]
    [InlineData("m2,1 l10,0 0,5 -10,0z")]
    [InlineData("M2 1H12V6H2Z")]
    [InlineData("M2,1h10v5h-10z")]
    [InlineData("  F1 M2,1h1e1v5h-10")]
    [InlineData("m2-0m0 1h10.0v5h-10z")]
    public void LinesAreReadHoweverTheyAreWritten(string path)
    {
        Outline outline = Read(path);

        outline.GetBounds(out Vector2 least, out Vector2 most);
        least.Should().Be(new Vector2(2, 1));
        most.Should().Be(new Vector2(12, 6));
        OutlineFacts.Area(outline, 0.25f).Should().BeApproximately(50, 0.01f);
    }

    [Theory]
    [InlineData("M0 10A10 10 0 0 1 20 10Z", 5f)]
    [InlineData("M0 10a10 10 0 0120 0z", 5f)]
    [InlineData("M0 10A10 10 0 0 0 20 10Z", 15f)]
    [InlineData("M0 10C0 4.477 4.477 0 10 0S20 4.477 20 10Z", 5f)]
    public void ArcsAndCurvesMakeHalfACircle(string path, float filledY)
    {
        Outline outline = Read(path);

        OutlineFacts.Fills(outline, 10, filledY).Should().BeTrue();
        OutlineFacts.Fills(outline, 10, 20 - filledY).Should().BeFalse();
        OutlineFacts.Area(outline, 0.1f).Should().BeApproximately(MathF.PI * 50, 0.6f);
    }

    [Fact]
    public void ALongArcGoesTheLongWayRound()
    {
        Outline shorter = Read("M10 0A10 10 0 0 1 20 10L10 10Z");
        Outline longer = Read("M10 0A10 10 0 1 0 20 10L10 10Z");

        OutlineFacts.Area(shorter, 0.1f).Should().BeApproximately(MathF.PI * 25, 0.6f);
        OutlineFacts.Area(longer, 0.1f).Should().BeApproximately(MathF.PI * 75, 0.9f);
    }

    [Fact]
    public void AnArcTooSmallToReachGrowsUntilItDoes()
    {
        Outline outline = Read("M0 10A1 1 0 0 1 20 10Z");

        OutlineFacts.Area(outline, 0.1f).Should().BeApproximately(MathF.PI * 50, 0.6f);
    }

    [Fact]
    public void SmoothCurvesMirrorTheLastOnes()
    {
        Outline quadratic = Read("M0 0Q5 10 10 0T20 0");

        quadratic.Curves[1].Control.Should().Be(new Vector2(15, -10));
    }

    [Fact]
    public void APathWithoutItsRuleFillsAsItTurnsAndF0FillsEvenOdd()
    {
        const string Twice = "M0 0H10V10H0Z M2 2H8V8H2Z";

        OutlineFacts.Fills(Read(Twice), 5, 5).Should().BeTrue();
        OutlineFacts.Fills(Read("F0" + Twice), 5, 5).Should().BeFalse();
        OutlineFacts.Fills(Read("F0" + Twice), 1, 1).Should().BeTrue();
    }

    [Fact]
    public void AfterACloseTheNextLineBeginsWhereTheContourDid()
    {
        Outline outline = Read("M1 1h2v2zl-1 -1");

        outline.Contours.Length.Should().Be(2);
        outline.Curves[outline.Contours[1].First].Start.Should().Be(new Vector2(1, 1));
    }

    [Theory]
    [InlineData("L 1", "*number*character 4*its end*")]
    [InlineData("M 1,1 K 2", "*one of M*character 7*'K'*")]
    [InlineData("12 4", "*a letter*character 1*'1'*")]
    [InlineData("M0 0A1 1 0 2 0 1 1", "*0 or 1*character 12*'2'*")]
    public void AWrongPathSaysWhere(string path, string message)
    {
        Action read = () => Read(path);

        read.Should().Throw<InvalidDataException>().WithMessage(message);
    }

    private static Outline Read(string path)
    {
        Outline outline = new Outline();
        OutlineReader.Read(path, outline, 0.01f);
        return outline;
    }
}
