using System;
using System.IO;

namespace Straylight.Framework.Gameplay.Animation.Tests;

/// <summary>Reads a built file cut short at every length and with each of its bytes' four turned wrong, as a disk or a stopped build leaves one.</summary>
public static class DamagedFiles
{
    private static readonly uint[] Wrong = new uint[] { 0, 1, 0x7fffffff, 0x80000000, 0xffffffff, 0x7fc00000, 0x7f7fffff };

    /// <summary>Reads each; one is refused with <see cref="InvalidDataException"/> or is given to <paramref name="use"/>. Returns how many were refused.</summary>
    public static int Read<T>(byte[] whole, Func<Stream, T> read, Action<T> use)
    {
        int refused = 0;
        for (int length = 0; length < whole.Length; length++)
        {
            using MemoryStream stream = new MemoryStream(whole, 0, length);
            refused += TryRead(stream, read, use);
        }

        for (int at = 0; at + sizeof(uint) <= whole.Length; at++)
        {
            for (int index = 0; index < Wrong.Length; index++)
            {
                byte[] damaged = (byte[])whole.Clone();
                BitConverter.TryWriteBytes(damaged.AsSpan(at), Wrong[index]);
                using MemoryStream stream = new MemoryStream(damaged);
                refused += TryRead(stream, read, use);
            }
        }

        return refused;
    }

    private static int TryRead<T>(Stream stream, Func<Stream, T> read, Action<T> use)
    {
        T made;
        try
        {
            made = read(stream);
        }
        catch (InvalidDataException)
        {
            return 1;
        }

        use(made);
        return 0;
    }
}
