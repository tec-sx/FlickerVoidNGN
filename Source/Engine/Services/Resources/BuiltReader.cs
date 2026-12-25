using System;
using System.IO;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace Straylight.Engine.Services.Resources;

/// <summary>
/// Reads the bytes of a file the content build wrote, little-endian, trusting nothing in it: a length is held against the bytes left
/// before anything is made for it, and a number is finite. What a damaged file gives is one failure, <see cref="InvalidDataException"/>.
/// </summary>
public ref struct BuiltReader
{
    /// <summary>The largest number a file holds, either way; more is damage, and would leave the numbers made from it not finite.</summary>
    public const float MostNumber = 1e9f;

    private readonly ReadOnlySpan<byte> _file;
    private int _position;

    public BuiltReader(ReadOnlySpan<byte> file)
    {
        _file = file;
        _position = 0;
    }

    /// <summary>The byte read next.</summary>
    public readonly int Position => _position;

    /// <summary>The rest of a stream, whole.</summary>
    public static byte[] ReadAll(Stream stream)
    {
        if (stream.CanSeek)
        {
            byte[] bytes = new byte[stream.Length - stream.Position];
            stream.ReadExactly(bytes);
            return bytes;
        }

        MemoryStream copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    /// <summary>The file's mark and version, refused when they are not these.</summary>
    public void ReadHeader(uint mark, int version, string what)
    {
        if (_file.Length - _position < sizeof(uint) || Read<uint>() != mark)
        {
            throw new InvalidDataException("The file is not a " + what + ".");
        }

        int read = Read<int>();
        if (read != version)
        {
            throw new InvalidDataException("The " + what + " is version " + read + "; this engine reads version " + version + ". Build the content again, or bake it again.");
        }
    }

    public bool ReadBool()
    {
        return Read<byte>() != 0;
    }

    public int ReadInt()
    {
        return Read<int>();
    }

    public long ReadLong()
    {
        return Read<long>();
    }

    public float ReadNumber()
    {
        float value = Read<float>();
        CheckNumbers(new ReadOnlySpan<float>(in value));
        return value;
    }

    /// <summary>A text as a <see cref="BinaryWriter"/> writes it: its length in UTF-8, seven bits a byte, then its bytes.</summary>
    public string ReadText()
    {
        int length = 0;
        int shift = 0;
        byte part;
        do
        {
            part = Read<byte>();
            if (shift > 28)
            {
                throw new InvalidDataException("The file is damaged: a text's length has no end.");
            }

            length |= (part & 0x7F) << shift;
            shift += 7;
        }
        while ((part & 0x80) != 0);

        ReadOnlySpan<byte> text = ReadBytes(length);
        return Encoding.UTF8.GetString(text);
    }

    /// <summary>How many things follow, each of at least so many bytes.</summary>
    public int ReadCount(int leastBytes)
    {
        int count = Read<int>();
        Need(count, leastBytes);
        return count;
    }

    /// <summary>So many bytes, where they lie in the file.</summary>
    public ReadOnlySpan<byte> ReadBytes(int length)
    {
        Need(length, 1);
        ReadOnlySpan<byte> bytes = _file.Slice(_position, length);
        _position += length;
        return bytes;
    }

    /// <summary>A list, its length before it.</summary>
    public T[] ReadArray<T>() where T : unmanaged
    {
        int length = Read<int>();
        return ReadArray<T>(length);
    }

    /// <summary>So many of them, one after the other.</summary>
    public T[] ReadArray<T>(int length) where T : unmanaged
    {
        int size = Unsafe.SizeOf<T>();
        Need(length, size);
        T[] items = new T[length];
        Span<byte> into = MemoryMarshal.AsBytes(items.AsSpan());
        ReadOnlySpan<byte> bytes = ReadBytes(into.Length);
        bytes.CopyTo(into);
        return items;
    }

    /// <summary>A list of numbers, or of things made of numbers alone, its length before it.</summary>
    public T[] ReadNumbers<T>() where T : unmanaged
    {
        int length = Read<int>();
        return ReadNumbers<T>(length);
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
        int index = 0;
        Vector<float> most = new Vector<float>(MostNumber);
        while (index <= numbers.Length - Vector<float>.Count)
        {
            Vector<float> some = new Vector<float>(numbers.Slice(index));
            if (!Vector.LessThanOrEqualAll(Vector.Abs(some), most))
            {
                throw new InvalidDataException("The file is damaged: one of its numbers is none.");
            }

            index += Vector<float>.Count;
        }

        while (index < numbers.Length)
        {
            if (!(MathF.Abs(numbers[index]) <= MostNumber))
            {
                throw new InvalidDataException("The file is damaged: one of its numbers is none.");
            }

            index++;
        }
    }

    private T Read<T>() where T : unmanaged
    {
        ReadOnlySpan<byte> bytes = ReadBytes(Unsafe.SizeOf<T>());
        return MemoryMarshal.Read<T>(bytes);
    }

    private readonly void Need(int count, int size)
    {
        if (count < 0 || (long)count * size > _file.Length - _position)
        {
            throw new InvalidDataException("The file is damaged: it ends before the " + count + " things it says come next.");
        }
    }
}
