using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace Straylight.Engine.Services.Resources;

/// <summary>
/// Reads a file the content build wrote, little-endian, trusting nothing in it: a length is held against the bytes left before
/// anything is made for it, and a number is finite. What a damaged file gives is one failure, <see cref="InvalidDataException"/>.
/// </summary>
public sealed class BuiltReader : IDisposable
{
    /// <summary>The largest number a file holds, either way; more is damage, and would leave the numbers made from it not finite.</summary>
    public const float MostNumber = 1e9f;

    private readonly Stream _stream;
    private readonly BinaryReader _reader;

    /// <summary>Reads from where the stream stands and leaves it open.</summary>
    public BuiltReader(Stream stream)
    {
        _stream = stream;
        _reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
    }

    public void Dispose()
    {
        _reader.Dispose();
    }

    /// <summary>The file's mark and version, refused when they are not these.</summary>
    public void ReadHeader(uint mark, int version, string what)
    {
        if (ReadUInt() != mark)
        {
            throw new InvalidDataException("Not a " + what + ".");
        }

        int read = ReadInt();
        if (read != version)
        {
            throw new InvalidDataException("The " + what + " is version " + read + "; this engine reads version " + version + ". Build the content again.");
        }
    }

    public bool ReadBool()
    {
        Need(1);
        return _reader.ReadBoolean();
    }

    public uint ReadUInt()
    {
        Need(sizeof(uint));
        return _reader.ReadUInt32();
    }

    public int ReadInt()
    {
        Need(sizeof(int));
        return _reader.ReadInt32();
    }

    public long ReadLong()
    {
        Need(sizeof(long));
        return _reader.ReadInt64();
    }

    public float ReadNumber()
    {
        Need(sizeof(float));
        float value = _reader.ReadSingle();
        CheckNumbers(new ReadOnlySpan<float>(in value));
        return value;
    }

    public string ReadText()
    {
        try
        {
            return _reader.ReadString();
        }
        catch (Exception exception) when (exception is IOException || exception is FormatException)
        {
            throw new InvalidDataException("The file is damaged: a text runs past its end.", exception);
        }
    }

    /// <summary>How many things follow, each of at least so many bytes.</summary>
    public int ReadCount(int leastBytes)
    {
        int count = ReadInt();
        if (count < 0)
        {
            throw new InvalidDataException("The file is damaged: it says that " + count + " things follow.");
        }

        Need((long)count * leastBytes);
        return count;
    }

    /// <summary>A list, its length before it.</summary>
    public T[] ReadArray<T>() where T : unmanaged
    {
        int size = Unsafe.SizeOf<T>();
        int length = ReadCount(size);
        return ReadArray<T>(length);
    }

    /// <summary>So many of them, one after the other.</summary>
    public T[] ReadArray<T>(int length) where T : unmanaged
    {
        T[] items = new T[length];
        Span<byte> bytes = MemoryMarshal.AsBytes(items.AsSpan());
        Need(bytes.Length);
        _stream.ReadExactly(bytes);
        return items;
    }

    /// <summary>A list of numbers, or of things made of numbers alone, its length before it.</summary>
    public T[] ReadNumbers<T>() where T : unmanaged
    {
        T[] items = ReadArray<T>();
        CheckNumbers(MemoryMarshal.Cast<T, float>(items));
        return items;
    }

    public T[] ReadNumbers<T>(int length) where T : unmanaged
    {
        T[] items = ReadArray<T>(length);
        CheckNumbers(MemoryMarshal.Cast<T, float>(items));
        return items;
    }

    /// <summary>Refuses numbers that are not finite or are beyond <see cref="MostNumber"/>.</summary>
    public static void CheckNumbers(ReadOnlySpan<float> numbers)
    {
        for (int i = 0; i < numbers.Length; i++)
        {
            if (!(MathF.Abs(numbers[i]) <= MostNumber))
            {
                throw new InvalidDataException("The file is damaged: one of its numbers is none.");
            }
        }
    }

    private void Need(long bytes)
    {
        if (_stream.CanSeek && bytes > _stream.Length - _stream.Position)
        {
            throw new InvalidDataException("The file is damaged: it ends before what it says it holds.");
        }
    }
}
