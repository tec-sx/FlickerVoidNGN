using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Straylight.Extensions.Foliage.Placing;

/// <summary>
/// The plants a brush painted, by cells of 64 metres, and their file: a <c>.slfield</c> is the word SLFD, a version, how many cells and
/// copies there are, a row for each cell and the copies one after another, each a <see cref="FieldCopy"/> as it is in memory.
/// </summary>
public sealed class FoliageField
{
    public const string Extension = ".slfield";

    private const uint Magic = 0x44464C53;
    private const int Version = 1;

    private readonly Dictionary<long, FieldCopy[]> _cells = new Dictionary<long, FieldCopy[]>();

    /// <summary>A file's first sixteen bytes.</summary>
    private struct Head
    {
        public uint Magic;
        public int Version;
        public int Cells;
        public int Copies;
    }

    private struct CellRow
    {
        public short Column;
        public short Row;
        public int First;
        public int Count;
    }

    /// <summary>The file it is of, in the content.</summary>
    public string Path { get; internal set; } = string.Empty;

    public int Count { get; private set; }

    internal Dictionary<long, FieldCopy[]>.KeyCollection Cells
    {
        get
        {
            return _cells.Keys;
        }
    }

    public static int FindCell(float along)
    {
        return FoliageTable.ToCell(along);
    }

    /// <summary>The copies of a cell, in the order of their places.</summary>
    public ReadOnlySpan<FieldCopy> Get(int column, int row)
    {
        FieldCopy[]? copies;
        _cells.TryGetValue(FoliageCell.KeyOf(column, row), out copies);
        return copies;
    }

    /// <summary>Gives a cell these copies in place of its own; two at one place are one.</summary>
    public void Set(int column, int row, ReadOnlySpan<FieldCopy> copies)
    {
        long key = FoliageCell.KeyOf(column, row);
        FieldCopy[]? before;
        if (_cells.Remove(key, out before))
        {
            Count -= before.Length;
        }

        if (copies.Length == 0)
        {
            return;
        }

        FieldCopy[] ordered = copies.ToArray();
        uint[] places = new uint[ordered.Length];
        for (int i = 0; i < ordered.Length; i++)
        {
            places[i] = ordered[i].Place;
        }

        Array.Sort(places, ordered);
        int kept = 1;
        for (int i = 1; i < ordered.Length; i++)
        {
            if (places[i] != places[i - 1])
            {
                ordered[kept] = ordered[i];
                kept++;
            }
        }

        Array.Resize(ref ordered, kept);
        _cells[key] = ordered;
        Count += kept;
    }

    /// <summary>The number of the copy at a place among its cell's, or -1.</summary>
    public int Find(float x, float z)
    {
        ReadOnlySpan<FieldCopy> copies = Get(FindCell(x), FindCell(z));
        uint place = (uint)FieldCopy.ToPlace(x) << 16 | FieldCopy.ToPlace(z);
        int low = 0;
        int high = copies.Length - 1;
        while (low <= high)
        {
            int middle = (low + high) / 2;
            uint found = copies[middle].Place;
            if (found == place)
            {
                return middle;
            }

            if (found < place)
            {
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        return -1;
    }

    public byte[] Write()
    {
        long[] keys = new long[_cells.Count];
        _cells.Keys.CopyTo(keys, 0);
        Array.Sort(keys);
        byte[] bytes = new byte[Marshal.SizeOf<Head>() + keys.Length * Marshal.SizeOf<CellRow>() + Count * Marshal.SizeOf<FieldCopy>()];
        Head head = new Head();
        head.Magic = Magic;
        head.Version = Version;
        head.Cells = keys.Length;
        head.Copies = Count;
        MemoryMarshal.Write(bytes, in head);
        Span<byte> written = bytes;
        Span<CellRow> rows = GetRows(written, keys.Length);
        Span<FieldCopy> copies = GetCopies(written, keys.Length);
        int first = 0;
        for (int i = 0; i < keys.Length; i++)
        {
            FieldCopy[] own = _cells[keys[i]];
            rows[i].Column = (short)(keys[i] >> 32);
            rows[i].Row = (short)keys[i];
            rows[i].First = first;
            rows[i].Count = own.Length;
            own.CopyTo(copies.Slice(first, own.Length));
            first += own.Length;
        }

        return bytes;
    }

    /// <summary>The field of a file's bytes; an empty one, and what is wrong, when they are none.</summary>
    public static FoliageField Read(ReadOnlySpan<byte> bytes, out string? problem)
    {
        FoliageField field = new FoliageField();
        problem = null;
        Head head = default;
        if (bytes.Length >= Marshal.SizeOf<Head>())
        {
            head = MemoryMarshal.Read<Head>(bytes);
        }

        if (head.Magic != Magic)
        {
            problem = "is no field of plants";
            return field;
        }

        if (head.Version != Version)
        {
            problem = "was written by another version of the editor";
            return field;
        }

        long length = Marshal.SizeOf<Head>() + (long)head.Cells * Marshal.SizeOf<CellRow>() + (long)head.Copies * Marshal.SizeOf<FieldCopy>();
        if (head.Cells < 0 || head.Copies < 0 || length != bytes.Length)
        {
            problem = "is cut short or damaged";
            return field;
        }

        ReadOnlySpan<CellRow> rows = GetRows(bytes, head.Cells);
        ReadOnlySpan<FieldCopy> copies = GetCopies(bytes, head.Cells);
        int first = 0;
        for (int i = 0; i < rows.Length; i++)
        {
            if (rows[i].First != first || rows[i].Count < 0 || rows[i].Count > copies.Length - first)
            {
                problem = "is damaged, so some of its plants are left out";
                return field;
            }

            ReadOnlySpan<FieldCopy> own = copies.Slice(first, rows[i].Count);
            field.Set(rows[i].Column, rows[i].Row, own);
            first += rows[i].Count;
        }

        return field;
    }

    private static Span<CellRow> GetRows(Span<byte> bytes, int cells)
    {
        Span<byte> rows = bytes.Slice(Marshal.SizeOf<Head>(), cells * Marshal.SizeOf<CellRow>());
        return MemoryMarshal.Cast<byte, CellRow>(rows);
    }

    private static ReadOnlySpan<CellRow> GetRows(ReadOnlySpan<byte> bytes, int cells)
    {
        ReadOnlySpan<byte> rows = bytes.Slice(Marshal.SizeOf<Head>(), cells * Marshal.SizeOf<CellRow>());
        return MemoryMarshal.Cast<byte, CellRow>(rows);
    }

    private static Span<FieldCopy> GetCopies(Span<byte> bytes, int cells)
    {
        Span<byte> copies = bytes.Slice(Marshal.SizeOf<Head>() + cells * Marshal.SizeOf<CellRow>());
        return MemoryMarshal.Cast<byte, FieldCopy>(copies);
    }

    private static ReadOnlySpan<FieldCopy> GetCopies(ReadOnlySpan<byte> bytes, int cells)
    {
        ReadOnlySpan<byte> copies = bytes.Slice(Marshal.SizeOf<Head>() + cells * Marshal.SizeOf<CellRow>());
        return MemoryMarshal.Cast<byte, FieldCopy>(copies);
    }
}
