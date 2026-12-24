using System.Buffers.Binary;
using Straylight.Framework.Painting.Fonts;

namespace Straylight.Framework.Painting.Tests.Fonts;

/// <summary>Pairs of letters stand closer as each kind of kerning table says; the tables here are written by hand after OpenType's description.</summary>
public sealed class KerningTableTests
{
    private const int A = 10;
    private const int T = 20;
    private const int V = 30;

    [Fact]
    public void TheOldTableHoldsPairsOneByOne()
    {
        FontData kern = Table(
            0, 1,               // version, one subtable
            0, 14 + 12, 1,      // its version, length, coverage: across the line
            2, 0, 0, 0,         // two pairs
            A, V, -80,
            T, A, -60);

        KerningTable table = new KerningTable(default, kern);

        table.Find(A, V).Should().Be(-80);
        table.Find(T, A).Should().Be(-60);
        table.Find(V, A).Should().Be(0);
    }

    [Fact]
    public void PairsByGlyphAreRead()
    {
        KerningTable table = new KerningTable(Positions(2, PairsByGlyph()), default);

        table.Find(A, T).Should().Be(-40);
        table.Find(A, V).Should().Be(-70);
        table.Find(A, A).Should().Be(0);
        table.Find(T, V).Should().Be(0, "the table begins no pair with a T");
    }

    [Fact]
    public void PairsByClassAreReadWithTheOtherNumbersBesideThem()
    {
        KerningTable table = new KerningTable(Positions(2, PairsByClass()), default);

        table.Find(A, V).Should().Be(-90);
        table.Find(A, T).Should().Be(5, "a glyph in no class is in the first");
        table.Find(V, V).Should().Be(0);
    }

    [Fact]
    public void ATableFarAwayIsFoundThroughItsExtension()
    {
        short[] extension = [1, 2, 0, 8, .. PairsByGlyph()];

        KerningTable table = new KerningTable(Positions(9, extension), default);

        table.Find(A, V).Should().Be(-70);
    }

    [Fact]
    public void TheNewTableWinsOverTheOld()
    {
        FontData kern = Table(0, 1, 0, 14 + 6, 1, 1, 0, 0, 0, A, V, -80);

        KerningTable table = new KerningTable(Positions(2, PairsByGlyph()), kern);

        table.Find(A, V).Should().Be(-70);
    }

    [Fact]
    public void AFontWithoutKerningMovesNothing()
    {
        KerningTable table = new KerningTable(default, default);

        table.Find(A, V).Should().Be(0);
    }

    // One set of pairs, begun by an A: with a T and with a V.
    private static short[] PairsByGlyph()
    {
        return
        [
            1, 12, 4, 0, 1, 18, // format, coverage at 12, the advance alone, one set at 18
            1, 1, A,            // coverage: the A
            2, T, -40, V, -70,
        ];
    }

    // An A before the class of V; a left placement stands before the advance.
    private static short[] PairsByClass()
    {
        return
        [
            2, 24, 5, 0, 30, 38, 1, 2, // format, coverage, placement and advance, the two classes' places, one class by two
            3, 5, 7, -90,
            1, 1, A,
            1, A, 1, 0,                // the A is of the class of all others
            2, 1, V, V, 1,             // the V is of class one
        ];
    }

    // A positions table with one kerning feature and one lookup of a kind, holding one table.
    private static FontData Positions(int kind, short[] table)
    {
        return Table(
        [
            1, 0, 0, 10, 24,                  // version, scripts (none read), features at 10, lookups at 24
            1, 0x6B65, 0x726E, 8, 0, 1, 0,    // one feature, 'kern', whose list names lookup 0
            1, 4,                             // one lookup
            (short)kind, 0, 1, 8,             // its kind and its one table
            .. table,
        ]);
    }

    private static FontData Table(params short[] words)
    {
        byte[] bytes = new byte[words.Length * 2];
        for (int i = 0; i < words.Length; i++)
        {
            BinaryPrimitives.WriteInt16BigEndian(bytes.AsSpan(i * 2), words[i]);
        }

        return new FontData(bytes, 0, bytes.Length);
    }
}
