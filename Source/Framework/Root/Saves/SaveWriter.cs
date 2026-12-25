using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Saves;

/// <summary>
/// Writes plain values one after another, little-endian, into a buffer that is kept and grows to the largest save. Tags are written
/// by name and entities by file id, so a save outlives a change of numbering. JSON can be written straight into it.
/// </summary>
public sealed class SaveWriter : IBufferWriter<byte>
{
    private readonly TagRegistry _tags;
    private byte[] _buffer = new byte[4096];
    private int _length;

    public SaveWriter(TagRegistry tags)
    {
        _tags = tags;
    }

    public ReadOnlySpan<byte> Written
    {
        get
        {
            return new ReadOnlySpan<byte>(_buffer, 0, _length);
        }
    }

    public int Capacity
    {
        get
        {
            return _buffer.Length;
        }
    }

    /// <summary>Empties the buffer and keeps its size.</summary>
    public void Reset()
    {
        _length = 0;
    }

    public void Write(bool value)
    {
        Span<byte> span = Take(1);
        if (value)
        {
            span[0] = 1;
        }
        else
        {
            span[0] = 0;
        }
    }

    public void Write(byte value)
    {
        Span<byte> span = Take(1);
        span[0] = value;
    }

    public void Write(int value)
    {
        Span<byte> span = Take(4);
        BinaryPrimitives.WriteInt32LittleEndian(span, value);
    }

    public void Write(float value)
    {
        Span<byte> span = Take(4);
        BinaryPrimitives.WriteSingleLittleEndian(span, value);
    }

    public void Write(ulong value)
    {
        Span<byte> span = Take(8);
        BinaryPrimitives.WriteUInt64LittleEndian(span, value);
    }

    public void Write(double value)
    {
        Span<byte> span = Take(8);
        BinaryPrimitives.WriteDoubleLittleEndian(span, value);
    }

    public void Write(Vector3 value)
    {
        Write(value.X);
        Write(value.Y);
        Write(value.Z);
    }

    public void Write(Quaternion value)
    {
        Write(value.X);
        Write(value.Y);
        Write(value.Z);
        Write(value.W);
    }

    /// <summary>By name; <see cref="Tag.None"/> as an empty name.</summary>
    public void Write(Tag value)
    {
        if (value.IsNone)
        {
            Write(ReadOnlySpan<char>.Empty);
            return;
        }

        string name = _tags.GetName(value);
        Write(name.AsSpan());
    }

    public void Write(EntityId value)
    {
        Write(value.Value);
    }

    public void Write(FactValue value)
    {
        Write((byte)value.Kind);
        switch (value.Kind)
        {
            case FactKindType.Bool:
                Write(value.AsBool);
                break;
            case FactKindType.Int:
                Write(value.AsInt);
                break;
            case FactKindType.Number:
                Write(value.AsNumber);
                break;
            case FactKindType.Tag:
                Write(value.AsTag);
                break;
        }
    }

    /// <summary>As UTF-8, after its length in bytes.</summary>
    public void Write(ReadOnlySpan<char> text)
    {
        int count = Encoding.UTF8.GetByteCount(text);
        Write(count);
        Span<byte> span = Take(count);
        Encoding.UTF8.GetBytes(text, span);
    }

    public void Write(string text)
    {
        Write(text.AsSpan());
    }

    /// <summary>After their length.</summary>
    public void Write(ReadOnlySpan<byte> bytes)
    {
        Write(bytes.Length);
        Span<byte> span = Take(bytes.Length);
        bytes.CopyTo(span);
    }

    /// <summary>The bytes alone, without their length, such as a file's mark.</summary>
    public void WriteRaw(ReadOnlySpan<byte> bytes)
    {
        Span<byte> span = Take(bytes.Length);
        bytes.CopyTo(span);
    }

    /// <summary>Starts a block that a reader takes whole, or skips; give the returned place to <see cref="EndBlock"/>.</summary>
    public int BeginBlock()
    {
        int start = _length;
        Take(4);
        return start;
    }

    public void EndBlock(int start)
    {
        int length = _length - start - 4;
        Span<byte> span = new Span<byte>(_buffer, start, 4);
        BinaryPrimitives.WriteInt32LittleEndian(span, length);
    }

    /// <summary>Writes over eight bytes written before, such as a checksum of what came after them.</summary>
    public void WriteAt(int position, ulong value)
    {
        Span<byte> span = new Span<byte>(_buffer, 0, _length).Slice(position, 8);
        BinaryPrimitives.WriteUInt64LittleEndian(span, value);
    }

    public void Advance(int count)
    {
        if (count < 0 || _length + count > _buffer.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(count));
        }

        _length += count;
    }

    public Memory<byte> GetMemory(int sizeHint)
    {
        Reserve(sizeHint);
        return new Memory<byte>(_buffer, _length, _buffer.Length - _length);
    }

    public Span<byte> GetSpan(int sizeHint)
    {
        Reserve(sizeHint);
        return new Span<byte>(_buffer, _length, _buffer.Length - _length);
    }

    private Span<byte> Take(int count)
    {
        Reserve(count);
        Span<byte> span = new Span<byte>(_buffer, _length, count);
        _length += count;
        return span;
    }

    private void Reserve(int count)
    {
        int needed = _length + Math.Max(count, 1);
        if (needed <= _buffer.Length)
        {
            return;
        }

        int size = _buffer.Length * 2;
        while (size < needed)
        {
            size *= 2;
        }

        Array.Resize(ref _buffer, size);
    }
}
