using System.Numerics;
using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Elements.Texts;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Elements.Tests.Texts;

/// <summary>A text's letters stand after each other and its lines break where its room ends.</summary>
public sealed class TextTableTests
{
    private readonly TextTableTestsBuilder _texts = new TextTableTestsBuilder();

    [Fact]
    public void ALineIsAsWideAsItsLettersAndAsHighAsItsFont()
    {
        TextTable table = _texts.Build("AVE Tomorrow");

        Vector2 size = table.Measure(0, float.PositiveInfinity);

        size.X.Should().BeApproximately(_texts.Width("AVE Tomorrow"), 0.001f);
        size.Y.Should().BeApproximately((_texts.Font.Ascent + _texts.Font.Descent + _texts.Font.LineGap) * 20, 0.001f);
    }

    [Fact]
    public void RoomBetweenLettersComesAfterEach()
    {
        TextTable table = _texts.With((ref style) => style.Spacing = 100).Build("ABC");

        table.Measure(0, 1000).X.Should().BeApproximately(_texts.Width("ABC") + (3 * 2), 0.001f);
    }

    [Fact]
    public void LinesBreakAtSpacesThatTakeNoRoomThere()
    {
        TextTable table = _texts.Build("one two three");

        Vector2 size = table.Measure(0, _texts.Width("one two") + 1);

        _texts.Lines().Should().Equal("one two ", "three");
        size.X.Should().BeApproximately(_texts.Width("one two"), 0.001f);
        size.Y.Should().BeApproximately(2 * table.Measure(0, 1000).Y, 0.001f);
    }

    [Fact]
    public void AWordWiderThanTheRoomBreaksInItself()
    {
        TextTable table = _texts.Build("Interface");

        table.Measure(0, _texts.Width("Inter") + 0.5f);

        _texts.Lines().Should().Equal("Inter", "face");
    }

    [Fact]
    public void LinesEndWhereTheTextSaysSo()
    {
        TextTable table = _texts.With((ref style) => style.IsWrapped = false).Build("one\n\nthree four");

        table.Measure(0, 10);

        _texts.Lines().Should().Equal("one\n", "\n", "three four");
    }

    [Fact]
    public void WhatDoesNotFitEndsInThreeDots()
    {
        TextTable table = _texts.With((ref style) => style.IsTrimmed = true).Build("A long name");
        float room = _texts.Width("A long ") + _texts.Width("…");

        Vector2 size = table.Measure(0, room);

        table.Rows[0].LineCount.Should().Be(1);
        table.Rows[0].Lines[0].IsCut.Should().BeTrue();
        _texts.Lines().Should().Equal("A long");
        size.X.Should().BeLessThanOrEqualTo(room);
        table.Measure(0, 1000);
        table.Rows[0].Lines[0].IsCut.Should().BeFalse();
    }

    [Fact]
    public void TheSameWordsAreNotWrittenAgain()
    {
        TextTable table = _texts.Build("Weight");
        table.Measure(0, 1000);

        table.SetLetters(0, "Weight").Should().BeFalse();
        table.Rows[0].IsShaped.Should().BeTrue();
        table.SetLetters(0, "Weights").Should().BeTrue();
        table.Rows[0].IsShaped.Should().BeFalse();
    }

    [Fact]
    public void AnotherColourMovesNothing()
    {
        TextTable table = _texts.Build("Weight");
        var style = table.Rows[0].Style;
        style.Color = PaintColor.Black;

        table.SetStyle(0, style).Should().BeFalse();
        style.Size = 21;
        table.SetStyle(0, style).Should().BeTrue();
    }

    [Fact]
    public void AnEmptyTextIsALineHigh()
    {
        TextTable table = _texts.Build(string.Empty);

        table.Measure(0, 1000).Y.Should().BeGreaterThan(0);
        table.Measure(0, 1000).X.Should().Be(0);
    }

    [Fact]
    public void LettersArePaintedOnTheirLineAlignedInTheWidth()
    {
        TextTable table = _texts.With((ref style) => style.Align = StyleAlignType.End).Build("AB C");
        table.Measure(0, 1000);
        PaintList list = new PaintList();
        int group = list.AddGroup(Matrix3x2.Identity, 1, PaintList.None, true);

        table.Paint(0, list, group, new Vector2(100, 50), 300, PaintColor.White);

        list.ShapeCount.Should().Be(3, "a space has nothing to draw");
        list.Shapes[0].Place.X.Should().BeApproximately(400 - _texts.Width("AB C"), 0.001f);
        list.Shapes[0].Place.Y.Should().BeApproximately(50 + (_texts.Font.Ascent * 20), 0.001f);
    }

    [Fact]
    public void AStruckTextHasALineThroughItsSmallLetters()
    {
        TextTable table = _texts.With((ref style) => style.IsStruck = true).Build("AB C");
        table.Measure(0, 1000);
        PaintList list = new PaintList();
        int group = list.AddGroup(Matrix3x2.Identity, 1, PaintList.None, true);

        table.Paint(0, list, group, new Vector2(100, 50), 300, PaintColor.White);

        list.ShapeCount.Should().Be(4);
        list.Shapes[3].Place.X.Should().Be(100);
        list.Shapes[3].Place.Y.Should().BeInRange(50 + ((_texts.Font.Ascent - _texts.Font.CapitalHeight) * 20), 50 + (_texts.Font.Ascent * 20));
    }

    [Fact]
    public void ALetterItsFontLacksIsTakenFromOneThatHasIt()
    {
        TextTable table = _texts.Build("A→");
        table.Measure(0, 1000);

        table.Rows[0].GlyphCount.Should().Be(2, "one no font has is drawn as the font's own sign for none");
    }

    [Fact]
    public void NothingIsAllocatedOnceTheTextsHaveGrown()
    {
        TextTable table = _texts.Build("one two three");
        table.Measure(0, 60);
        long before = GC.GetAllocatedBytesForCurrentThread();

        for (int i = 0; i < 100; i++)
        {
            table.SetLetters(0, i % 2 == 0 ? "three two one" : "one two three");
            table.Measure(0, 60);
        }

        (GC.GetAllocatedBytesForCurrentThread() - before).Should().Be(0);
    }
}
