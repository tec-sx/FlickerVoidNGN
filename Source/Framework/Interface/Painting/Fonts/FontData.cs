using System;
using System.Buffers.Binary;
using System.IO;

namespace Straylight.Framework.Painting.Fonts;

/// <summary>A table of a font file, its numbers with the high byte first; a place past its end throws, as the file is cut short.</summary>
internal readonly struct FontData
{
    private readonly byte[] _file;
    private readonly int _start;
    private readonly int _length;

    public FontData(byte[] file, int start, int length)
    {
        if (start < 0 || length < 0 || start > file.Length || length > file.Length - start)
        {
            throw new InvalidDataException("The font file is cut short.");
        }

        _file = file;
        _start = start;
        _length = length;
    }

    public int Length
    {
        get
        {
            return _length;
        }
    }

    public bool IsEmpty
    {
        get
        {
            return _length == 0;
        }
    }

    public byte Byte(int at)
    {
        return Take(at, 1)[0];
    }

    public ushort UShort(int at)
    {
        return BinaryPrimitives.ReadUInt16BigEndian(Take(at, 2));
    }

    public short Short(int at)
    {
        return BinaryPrimitives.ReadInt16BigEndian(Take(at, 2));
    }

    public uint UInt(int at)
    {
        return BinaryPrimitives.ReadUInt32BigEndian(Take(at, 4));
    }

    /// <summary>The rest of the table from a place, its own places counted from there.</summary>
    public FontData From(int at)
    {
        return new FontData(_file, _start + at, _length - at);
    }

    private ReadOnlySpan<byte> Take(int at, int size)
    {
        if (at < 0 || at > _length - size)
        {
            throw new InvalidDataException("The font file is cut short.");
        }

        return new ReadOnlySpan<byte>(_file, _start + at, size);
    }
}
