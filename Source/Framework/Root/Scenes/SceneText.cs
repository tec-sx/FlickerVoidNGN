using System;
using System.IO;

namespace Straylight.Framework.Scenes;

/// <summary>Reading a scene's or a template's bytes whole.</summary>
internal static class SceneText
{
    public static byte[] ReadAll(Stream file)
    {
        if (file.CanSeek)
        {
            long length = file.Length - file.Position;
            byte[] bytes = new byte[length];
            file.ReadExactly(bytes);
            return bytes;
        }

        MemoryStream copy = new MemoryStream();
        file.CopyTo(copy);
        return copy.ToArray();
    }

    /// <summary>The text after the mark some editors write at the start of UTF-8 files.</summary>
    public static ReadOnlyMemory<byte> SkipMark(byte[] bytes)
    {
        ReadOnlyMemory<byte> text = bytes;
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            return text.Slice(3);
        }

        return text;
    }
}
