using System.Numerics;
using Straylight.Framework.Painting.Outlines;

namespace Straylight.Framework.Painting.Tests.Outlines;

/// <summary>Outlines are kept for the GPU cut in rows and columns, each with the curves that cross it, the furthest first.</summary>
public sealed class OutlineTableTests
{
    [Fact]
    public void AnOutlineKeepsItsBox()
    {
        OutlineTable table = new OutlineTable();

        int first = table.Add(Read("M2 1H12V6H2Z"));
        int second = table.Add(Read("M0 0H1V1H0Z"));

        table.GetBounds(first, out Vector2 least, out Vector2 most);
        least.Should().Be(new Vector2(2, 1));
        most.Should().Be(new Vector2(12, 6));
        second.Should().BeGreaterThan(first);
        table.Count.Should().Be(2);
    }

    [Theory]
    [InlineData("")]
    [InlineData("M0 0H10")]
    [InlineData("M5 5")]
    public void AnOutlineThatFillsNothingIsNone(string path)
    {
        OutlineTable table = new OutlineTable();

        table.Add(Read(path)).Should().Be(OutlineTable.None);
        table.Words.Length.Should().Be(0);
    }

    [Fact]
    public void EveryRowAndColumnHoldsWhatCrossesItFurthestFirst()
    {
        OutlineTable table = new OutlineTable();
        Outline circle = Read("M20 10A10 10 0 1 1 0 10A10 10 0 1 1 20 10Z");

        int outline = table.Add(circle);

        ReadOnlySpan<uint> words = table.Words;
        int columns = (int)(words[outline + 6] & 255);
        int rows = (int)((words[outline + 6] >> 8) & 255);
        rows.Should().Be(3, "eight curves are cut in three");
        for (int list = 0; list < rows + columns; list++)
        {
            bool isRow = list < rows;
            uint word = words[outline + OutlineTable.HeaderWords + list];
            int count = (int)(word & ((1 << OutlineTable.CountBits) - 1));
            int at = outline + (int)(word >> OutlineTable.CountBits);
            count.Should().BeInRange(2, 7);
            float last = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                int reachWord = at + (i * OutlineTable.CurveWords) + (isRow ? 0 : 1);
                float reach = MathF.Max(Number(words[reachWord]), MathF.Max(Number(words[reachWord + 2]), Number(words[reachWord + 4])));
                reach.Should().BeLessThanOrEqualTo(last);
                last = reach;
            }
        }
    }

    [Fact]
    public void AnOpenContourIsBroughtHome()
    {
        OutlineTable table = new OutlineTable();

        int open = table.Add(Read("M0 0L10 5L0 10"));
        int openWords = table.Words.Length;
        int closed = table.Add(Read("M0 0L10 5L0 10Z"));

        (table.Words.Length - closed).Should().Be(openWords - open);
    }

    private static float Number(uint word)
    {
        return BitConverter.UInt32BitsToSingle(word);
    }

    private static Outline Read(string path)
    {
        Outline outline = new Outline();
        OutlineReader.Read(path, outline, 0.01f);
        return outline;
    }
}
