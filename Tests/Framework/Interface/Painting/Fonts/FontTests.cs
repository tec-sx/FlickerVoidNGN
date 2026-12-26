using System.Numerics;
using Straylight.Framework.Painting.Fonts;
using Straylight.Framework.Painting.Outlines;
using Straylight.Framework.Painting.Tests.Outlines;

namespace Straylight.Framework.Painting.Tests.Fonts;

/// <summary>A font's letters, sizes and outlines are read from its file; the numbers are what fontTools reads from the same file.</summary>
public sealed class FontTests
{
    private const float Unit = 1 / 1000f;

    [Fact]
    public void AFontSaysHowHighItsLinesAre()
    {
        Font font = Rajdhani();

        font.Ascent.Should().BeApproximately(930 * Unit, 1e-6f);
        font.Descent.Should().BeApproximately(346 * Unit, 1e-6f);
        font.LineGap.Should().Be(0);
        font.CapitalHeight.Should().BeApproximately(643 * Unit, 1e-6f);
        font.UnderlineDepth.Should().BeApproximately(75 * Unit, 1e-6f);
        font.UnderlineThickness.Should().BeApproximately(50 * Unit, 1e-6f);
        font.GlyphCount.Should().Be(1100);
    }

    [Fact]
    public void ACharacterFindsItsGlyphAndWidth()
    {
        Font font = Rajdhani();

        font.FindGlyph('A').Should().Be(38);
        font.FindGlyph('é').Should().Be(161);
        font.GetAdvance(38).Should().BeApproximately(533 * Unit, 1e-6f);
        font.GetAdvance(161).Should().BeApproximately(492 * Unit, 1e-6f);
    }

    [Theory]
    [InlineData(0x4E00)]
    [InlineData(0x1F600)]
    [InlineData(-1)]
    [InlineData(0x110000)]
    public void ACharacterTheFontLacksIsTheMissingGlyph(int character)
    {
        Rajdhani().FindGlyph(character).Should().Be(0);
    }

    [Fact]
    public void ALetterIsDrawnStandingOnTheLine()
    {
        Outline outline = new Outline();

        Rajdhani().DrawGlyph(38, outline);

        outline.GetBounds(out Vector2 least, out Vector2 most);
        least.Y.Should().BeApproximately(-643 * Unit, 1e-4f, "y runs down, so the letter stands over zero");
        most.Y.Should().BeApproximately(0, 1e-4f);
        least.X.Should().BeInRange(26 * Unit - 1e-4f, 30 * Unit);
        most.X.Should().BeInRange(503 * Unit, 508 * Unit);
        OutlineFacts.Fills(outline, 266 * Unit, -100 * Unit).Should().BeFalse("an A is open at its foot");
        OutlineFacts.Fills(outline, 266 * Unit, -620 * Unit).Should().BeTrue("and closed at its tip");
    }

    [Fact]
    public void ALetterMadeOfOthersHasAllItsParts()
    {
        Outline plain = new Outline();
        Outline accented = new Outline();
        Font font = Rajdhani();

        font.DrawGlyph(font.FindGlyph('e'), plain);
        font.DrawGlyph(font.FindGlyph('é'), accented);

        accented.GetBounds(out Vector2 least, out Vector2 _);
        least.Y.Should().BeApproximately(-703 * Unit, 1e-4f);
        accented.Contours.Length.Should().BeGreaterThan(plain.Contours.Length);
    }

    [Fact]
    public void ASpaceDrawsNothing()
    {
        Outline outline = new Outline();
        Font font = Rajdhani();

        font.DrawGlyph(font.FindGlyph(' '), outline);

        outline.Curves.Length.Should().Be(0);
        font.GetAdvance(font.FindGlyph(' ')).Should().BeGreaterThan(0);
    }

    [Fact]
    public void EveryGlyphOfAFontIsRead()
    {
        Font font = Rajdhani();
        OutlineTable table = new OutlineTable();
        Outline outline = new Outline();
        for (int glyph = 0; glyph < font.GlyphCount; glyph++)
        {
            outline.Clear();
            font.DrawGlyph(glyph, outline);
            table.Add(outline);
        }

        table.Count.Should().BeGreaterThan(1000);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(200)]
    [InlineData(20000)]
    public void AFileCutShortSaysSo(int length)
    {
        byte[] file = File.ReadAllBytes(Path()).AsSpan(0, length).ToArray();

        Action read = () => new Font(file);

        read.Should().Throw<InvalidDataException>();
    }

    [Fact]
    public void AnotherKindOfFontSaysWhichIsRead()
    {
        byte[] file = new byte[64];
        "OTTO"u8.CopyTo(file);

        Action read = () => new Font(file);

        read.Should().Throw<InvalidDataException>().WithMessage("*TrueType*.ttf*");
    }

    private static string Path()
    {
        return System.IO.Path.Combine(AppContext.BaseDirectory, "Fonts", "Rajdhani-Regular.ttf");
    }

    private static Font Rajdhani()
    {
        return new Font(File.ReadAllBytes(Path()));
    }
}
