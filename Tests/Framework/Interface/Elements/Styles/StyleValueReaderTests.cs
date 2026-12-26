using Straylight.Framework.Elements.Markup;
using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Elements.Tests.Styles;

/// <summary>Each property takes its own kind of value, and tells what it takes when it is given another.</summary>
public sealed class StyleValueReaderTests
{
    [Theory]
    [InlineData("120", StyleSizeType.Number, 120)]
    [InlineData("50%", StyleSizeType.Percent, 0.5f)]
    [InlineData("fit", StyleSizeType.Fit, 0)]
    [InlineData("fill", StyleSizeType.Fill, 1)]
    [InlineData("2fill", StyleSizeType.Fill, 2)]
    [InlineData("auto", StyleSizeType.Auto, 0)]
    public void AWidthIsALengthAPartOrAWord(string text, StyleSizeType type, float amount)
    {
        StyleValue value = Read("width", text);

        ((StyleSizeType)value.Word).Should().Be(type);
        value.Number.Should().Be(amount);
    }

    [Theory]
    [InlineData("4", 4, 4, 4, 4)]
    [InlineData("4 10", 10, 4, 10, 4)]
    [InlineData("1 2 3 4", 4, 1, 2, 3)]
    [InlineData("0 -5 0 0", 0, 0, -5, 0)]
    public void SidesAreWrittenInTheOrderOfCss(string text, float left, float top, float right, float bottom)
    {
        StyleValue value = Read("margin", text);

        new[] { value.Number, value.Second, value.Third, value.Fourth }.Should().Equal(left, top, right, bottom);
    }

    [Theory]
    [InlineData("left", StyleAlignType.Start, StyleAlignType.Auto)]
    [InlineData("bottom", StyleAlignType.Auto, StyleAlignType.End)]
    [InlineData("center", StyleAlignType.Center, StyleAlignType.Center)]
    [InlineData("right center", StyleAlignType.End, StyleAlignType.Center)]
    [InlineData("center top", StyleAlignType.Center, StyleAlignType.Start)]
    [InlineData("top left", StyleAlignType.Start, StyleAlignType.Start)]
    [InlineData("stretch bottom", StyleAlignType.Stretch, StyleAlignType.End)]
    public void AlignSaysAcrossThenDown(string text, StyleAlignType across, StyleAlignType down)
    {
        StyleValue value = Read("align", text);

        ((StyleAlignType)value.Word).Should().Be(across);
        ((StyleAlignType)value.SecondWord).Should().Be(down);
    }

    [Theory]
    [InlineData("#E8A700", 0xFF00A7E8)]
    [InlineData("#E8A70080", 0x8000A7E8)]
    [InlineData("#fff", 0xFFFFFFFF)]
    [InlineData("black", 0xFF000000)]
    [InlineData("clear", 0x00000000)]
    [InlineData("white 50%", 0x80FFFFFF)]
    [InlineData("white 50% 50%", 0x40FFFFFF)]
    public void AColourCanBeFaded(string text, uint packed)
    {
        Read("color", text).Color.Should().Be(packed);
    }

    [Fact]
    public void ALineSaysItsWidthsItsColourOrBoth()
    {
        StyleValue both = Read("line", "0 0 0 2 white");
        StyleValue color = Read("line", "black");
        StyleValue none = Read("line", "none");

        both.HasColor.Should().BeTrue();
        both.HasNumbers.Should().BeTrue();
        both.Number.Should().Be(2, "the left side is the last");
        both.Second.Should().Be(0);
        color.HasColor.Should().BeTrue();
        color.HasNumbers.Should().BeFalse("the widths stay what they were");
        none.HasNumbers.Should().BeTrue();
        none.Number.Should().Be(0);
    }

    [Fact]
    public void AFillAndALineCanBeInTheColourOfTheWords()
    {
        StyleValue line = Read("line", "2 text 50%");

        line.IsOfText.Should().BeTrue();
        line.Color.Should().Be(0x80FFFFFF);
        line.Number.Should().Be(2);
        Read("fill", "text").IsOfText.Should().BeTrue();
        Read("fill", "white").IsOfText.Should().BeFalse();
    }

    [Fact]
    public void CornersAreRoundOrCut()
    {
        StyleValue round = Read("corners", "round 4");
        StyleValue cut = Read("corners", "cut 14 0 10 0");

        round.Fourth.Should().Be(4);
        new[] { cut.Number, cut.Second, cut.Third, cut.Fourth }.Should().Equal(-14, 0, -10, 0);
        StyleValue across = Read("corners", "cut 14 2");
        new[] { across.Number, across.Second, across.Third, across.Fourth }.Should().Equal(-14, -2, -14, -2);
    }

    [Fact]
    public void TracksCanBeRepeated()
    {
        StyleTrack[] tracks = (StyleTrack[])Read("columns", "130 3 * fill fit").Data!;

        tracks.Should().HaveCount(5);
        tracks[0].Amount.Should().Be(130);
        tracks[3].Type.Should().Be(StyleSizeType.Fill);
        tracks[4].Type.Should().Be(StyleSizeType.Fit);
    }

    [Fact]
    public void ARoundGradientHasItsMiddleItsReachAndItsColours()
    {
        StyleGradient gradient = (StyleGradient)Read("fill", "radial(0.22 0.36, 40% 33%, #060608E6, #060608C0 at 60%, #06060800)").Data!;

        gradient.IsRound.Should().BeTrue();
        gradient.StartX.Should().BeApproximately(0.22f, 1e-6f);
        gradient.EndY.Should().BeApproximately(0.33f, 1e-6f);
        gradient.Colors[0].Should().Be(0xE6080606);
        gradient.Stops.Should().Equal(0, 0.6f, 1, 1);
        gradient.Colors[3].Should().Be(gradient.Colors[2]);
    }

    [Theory]
    [InlineData("linear(0, black, white)", 0, 0.5f, 1, 0.5f)]
    [InlineData("linear(90, black, white)", 0.5f, 0, 0.5f, 1)]
    [InlineData("linear(45, black, white)", 0, 0, 1, 1)]
    public void ALineOfColoursRunsFromEdgeToEdge(string text, float startX, float startY, float endX, float endY)
    {
        StyleGradient gradient = (StyleGradient)Read("fill", text).Data!;

        gradient.StartX.Should().BeApproximately(startX, 1e-5f);
        gradient.StartY.Should().BeApproximately(startY, 1e-5f);
        gradient.EndX.Should().BeApproximately(endX, 1e-5f);
        gradient.EndY.Should().BeApproximately(endY, 1e-5f);
    }

    [Fact]
    public void APictureCanBeTiledAndFaded()
    {
        StylePicture picture = (StylePicture)Read("fill", "picture(\"Images/MapGrid.png\", tile 128 64, 50%)").Data!;

        picture.Path.Should().Be("Images/MapGrid.png");
        picture.TileWidth.Should().Be(128);
        picture.TileHeight.Should().Be(64);
        picture.Opacity.Should().Be(0.5f);
    }

    [Fact]
    public void ATransitionSaysItsSecondsAndHowItMoves()
    {
        Read("transition", "0.12s").Number.Should().BeApproximately(0.12f, 1e-6f);
        Read("transition", "0.12s").Word.Should().Be(0);
        Read("transition", "1s even").Word.Should().Be(1);
        Read("transition", "none").Number.Should().Be(0);
        StyleValue late = Read("transition", "0.2s after 0.1s even each 0.03s");
        new[] { late.Number, late.Second, late.Third }.Should().Equal(0.2f, 0.1f, 0.03f);
        late.Word.Should().Be(1);
    }

    [Fact]
    public void AGlowSaysItsReachWhereItLiesAndItsColour()
    {
        StyleValue plain = Read("glow", "12 white");
        StyleValue aside = Read("glow", "1 6 24 black 50%");
        StyleValue inside = Read("glow", "inside 8 text 60%");
        StyleValue color = Read("glow", "white");
        StyleValue none = Read("glow", "none");

        plain.Number.Should().Be(12);
        plain.Word.Should().Be(0);
        new[] { aside.Number, aside.Second, aside.Third }.Should().Equal(24, 1, 6);
        aside.Color.Should().Be(0x80000000);
        inside.Word.Should().Be(1);
        inside.IsOfText.Should().BeTrue();
        color.HasNumbers.Should().BeFalse("its reach stays what it was");
        none.HasColor.Should().BeTrue();
        none.Color.Should().Be(0);
    }

    [Fact]
    public void ACutSaysItsSweepItsSegmentsAndWhatShows()
    {
        StyleValue part = Read("sweep", "75%");
        StyleValue to = Read("sweep", "270");
        StyleValue both = Read("sweep", "225 495");
        StyleValue segments = Read("segments", "12 4 around lean 20");
        StyleValue reveal = Read("reveal", "40% 90");

        part.Word.Should().Be(1);
        part.Number.Should().Be(0.75f);
        new[] { to.Number, to.Second }.Should().Equal(0, 270);
        new[] { both.Number, both.Second }.Should().Equal(225, 495);
        new[] { segments.Number, segments.Second, segments.Third }.Should().Equal(12, 4, 20);
        ((PaintSegmentType)segments.Word).Should().Be(PaintSegmentType.Around);
        ((PaintSegmentType)Read("segments", "5 2 down").Word).Should().Be(PaintSegmentType.Down);
        Read("segments", "none").Number.Should().Be(1);
        reveal.Number.Should().Be(0.4f);
        reveal.Second.Should().Be(90);
        Read("reveal", "40%").HasNumbers.Should().BeFalse("the way it grows stays what it was");
    }

    [Theory]
    [InlineData("10", 10, 6, 3.5f, 0)]
    [InlineData("10 8", 10, 8, 3.5f, 0)]
    [InlineData("0 8 2", 0, 8, 2, 0)]
    [InlineData("10 every 5s", 10, 6, 3.5f, 5)]
    [InlineData("none", 0, 6, 0, 0)]
    public void AGlitchSaysHowFarHowHighHowApartAndHowOften(string text, float slip, float slice, float split, float every)
    {
        StyleValue glitch = Read("glitch", text);

        new[] { glitch.Number, glitch.Second, glitch.Third, glitch.Fourth }.Should().Equal(slip, slice, split, every);
    }

    [Theory]
    [InlineData("4", 4, 0, 0.6f, 0)]
    [InlineData("4 white", 4, 0, 0.6f, 0xFFFFFFFF)]
    [InlineData("4 300 white 50% 0.8s", 4, 300, 0.8f, 0x80FFFFFF)]
    [InlineData("none", 0, 0, 0, 0)]
    public void ARippleSaysHowMuchHowFarItsLightAndHowLong(string text, float push, float reach, float seconds, uint color)
    {
        StyleValue ripple = Read("ripple", text);

        new[] { ripple.Number, ripple.Second, ripple.Third }.Should().Equal(push, reach, seconds);
        ripple.Color.Should().Be(color);
    }

    [Theory]
    [InlineData("stripes(-45, 12, 4, white, black)", PaintPatternType.Stripes, -45, 12, 4, 0xFF000000)]
    [InlineData("grid(32, 1, white)", PaintPatternType.Grid, 0, 32, 1, 0)]
    [InlineData("dots(12, 3, white, black 50%)", PaintPatternType.Dots, 0, 12, 3, 0x80000000)]
    [InlineData("hexagons(24, 1, white)", PaintPatternType.Hexagons, 0, 24, 1, 0)]
    [InlineData("halftone(90, 10, white)", PaintPatternType.Halftone, 90, 10, 0, 0)]
    public void AFillCanBeAPattern(string text, PaintPatternType type, float turn, float cell, float width, uint behind)
    {
        StylePattern pattern = (StylePattern)Read("fill", text).Data!;

        pattern.Type.Should().Be(type);
        new[] { pattern.Turn, pattern.Cell, pattern.Width }.Should().Equal(turn, cell, width);
        pattern.Color.Should().Be(0xFFFFFFFF);
        pattern.Behind.Should().Be(behind);
    }

    [Theory]
    [InlineData("widht", "2", "*no property 'widht'*")]
    [InlineData("width", "wide", "*'wide' is no width: it takes a length*")]
    [InlineData("width", "2 3", "*is 2 values*")]
    [InlineData("width", "-2", "*it takes a length*")]
    [InlineData("margin", "1 2 3", "*takes one number for all sides*")]
    [InlineData("color", "yellow", "*it takes a colour*")]
    [InlineData("color", "white 50", "*how solid the colour is*")]
    [InlineData("visible", "yes", "*true or false*")]
    [InlineData("opacity", "2", "*from 0 to 1*")]
    [InlineData("columns", "0 * fill", "*whole number*")]
    [InlineData("column", "0", "*from 1 up*")]
    [InlineData("corners", "4", "*round 4 or cut 14*")]
    [InlineData("transition", "fast", "*the seconds it lasts*")]
    [InlineData("transition", "0.1s after", "*after 0.1s or each 0.03s*")]
    [InlineData("glow", "4 5 white", "*how far it reaches*")]
    [InlineData("glow", "-4 white", "*how far it reaches*")]
    [InlineData("glow", "inside white", "*inside before them*")]
    [InlineData("sweep", "1 2 3", "*from the top*")]
    [InlineData("sweep", "120%", "*from 0*")]
    [InlineData("segments", "12", "*the gap between them*")]
    [InlineData("segments", "4 2 up", "*down, around or lean 20*")]
    [InlineData("reveal", "2", "*from 0*")]
    [InlineData("glitch", "10 every", "*every 5s*")]
    [InlineData("glitch", "white", "*how far slices slip*")]
    [InlineData("ripple", "white", "*how far it moves things*")]
    [InlineData("fill", "grid(32, white)", "*it is written grid(32, 1, $rule)*")]
    [InlineData("fill", "dots(0, 1, white)", "*more than 0*")]
    [InlineData("fill", "waves(3, white)", "*")]
    [InlineData("fill", "linear(90, black)", "*two to four colours*")]
    [InlineData("layout", "stack", "*overlay, row, column, wrap or grid*")]
    [InlineData("font-weight", "heavy", "*400*")]
    public void WhatAPropertyTakesIsTold(string name, string text, string problem)
    {
        Action reading = () => Read(name, text);

        reading.Should().Throw<MarkupException>().WithMessage("Theme.slstyle(4,3): " + problem);
    }

    private static StyleValue Read(string name, string text)
    {
        return StyleValueReader.Read(new StyleDeclaration("Theme.slstyle", name, text, 4, 3), text);
    }
}
