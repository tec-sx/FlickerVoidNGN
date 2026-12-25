using System;
using System.Buffers.Binary;
using System.IO;
using System.Numerics;
using System.Text;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Saves;

/// <summary>Reads what a <see cref="SaveWriter"/> wrote, in the same order. A save that ends early throws <see cref="InvalidDataException"/>.</summary>
public ref struct SaveReader
{
    private readonly ReadOnlySpan<byte> _bytes;
    private readonly TagRegistry _tags;
    private int _position;

    public SaveReader(ReadOnlySpan<byte> bytes, TagRegistry tags)
    {
        _bytes = bytes;
        _tags = tags;
        _position = 0;
    }

    public readonly bool IsAtEnd
    {
        get
        {
            return _position >= _bytes.Length;
        }
    }

    /// <summary>What is left to read.</summary>
    public readonly ReadOnlySpan<byte> Rest
    {
        get
        {
            return _bytes.Slice(_position);
        }
    }

    public bool ReadBool()
    {
        ReadOnlySpan<byte> span = Take(1);
        return span[0] != 0;
    }

    public byte ReadByte()
    {
        ReadOnlySpan<byte> span = Take(1);
        return span[0];
    }

    public int ReadInt()
    {
        ReadOnlySpan<byte> span = Take(4);
        return BinaryPrimitives.ReadInt32LittleEndian(span);
    }

    /// <summary>A count of things of at least <paramref name="leastBytes"/> each, refused when the bytes left can't hold them.</summary>
    public int ReadCount(int leastBytes)
    {
        int count = ReadInt();
        int room = (_bytes.Length - _position) / leastBytes;
        if (count < 0 || count > room)
        {
            throw new InvalidDataException("The save ends early.");
        }

        return count;
    }

    public float ReadNumber()
    {
        ReadOnlySpan<byte> span = Take(4);
        return BinaryPrimitives.ReadSingleLittleEndian(span);
    }

    public ulong ReadLong()
    {
        ReadOnlySpan<byte> span = Take(8);
        return BinaryPrimitives.ReadUInt64LittleEndian(span);
    }

    public double ReadDouble()
    {
        ReadOnlySpan<byte> span = Take(8);
        return BinaryPrimitives.ReadDoubleLittleEndian(span);
    }

    public Vector3 ReadVector()
    {
        float x = ReadNumber();
        float y = ReadNumber();
        float z = ReadNumber();
        return new Vector3(x, y, z);
    }

    public Quaternion ReadRotation()
    {
        Vector3 axis = ReadVector();
        float w = ReadNumber();
        return new Quaternion(axis, w);
    }

    /// <summary>By name; a tag no longer declared reads as <see cref="Tag.None"/>.</summary>
    public Tag ReadTag()
    {
        ReadOnlySpan<byte> name = ReadBytes();
        if (name.IsEmpty)
        {
            return Tag.None;
        }

        string text = Encoding.UTF8.GetString(name);
        Tag tag;
        if (_tags.TryGet(text, out tag))
        {
            return tag;
        }

        return Tag.None;
    }

    public EntityId ReadId()
    {
        ulong value = ReadLong();
        return new EntityId(value);
    }

    public FactValue ReadFact()
    {
        FactKindType kind = (FactKindType)ReadByte();
        switch (kind)
        {
            case FactKindType.Bool:
                bool truth = ReadBool();
                return FactValue.From(truth);
            case FactKindType.Int:
                int whole = ReadInt();
                return FactValue.From(whole);
            case FactKindType.Number:
                float number = ReadNumber();
                return FactValue.From(number);
            case FactKindType.Tag:
                Tag tag = ReadTag();
                return FactValue.From(tag);
            default:
                return FactValue.None;
        }
    }

    public string ReadText()
    {
        ReadOnlySpan<byte> bytes = ReadBytes();
        return Encoding.UTF8.GetString(bytes);
    }

    public ReadOnlySpan<byte> ReadBytes()
    {
        int count = ReadInt();
        return Take(count);
    }

    /// <summary>Bytes written by <see cref="SaveWriter.WriteRaw"/>, as many as were.</summary>
    public ReadOnlySpan<byte> ReadRaw(int count)
    {
        return Take(count);
    }

    /// <summary>A block <see cref="SaveWriter.BeginBlock"/> started, as a reader of its own; this one goes on after it.</summary>
    public SaveReader ReadBlock()
    {
        ReadOnlySpan<byte> bytes = ReadBytes();
        return new SaveReader(bytes, _tags);
    }

    private ReadOnlySpan<byte> Take(int count)
    {
        if (count < 0 || count > _bytes.Length - _position)
        {
            throw new InvalidDataException("The save ends early.");
        }

        ReadOnlySpan<byte> span = _bytes.Slice(_position, count);
        _position += count;
        return span;
    }
}
