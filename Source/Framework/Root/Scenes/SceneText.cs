using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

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

    /// <summary>Tag names and other words read from files are copied into this many characters on the stack; longer ones are made as strings.</summary>
    public const int MaxWordLength = 128;

    /// <summary>A string value's UTF-8 bytes as the file holds them, when it has no escapes to undo; otherwise false.</summary>
    public static bool TryGetPlainString(JsonElement value, out ReadOnlySpan<byte> utf8)
    {
        if (value.ValueKind != JsonValueKind.String)
        {
            utf8 = default;
            return false;
        }

        ReadOnlySpan<byte> raw = JsonMarshal.GetRawUtf8Value(value);
        ReadOnlySpan<byte> inside = raw.Slice(1, raw.Length - 2);
        if (inside.IndexOf((byte)'\\') >= 0)
        {
            utf8 = default;
            return false;
        }

        utf8 = inside;
        return true;
    }

    /// <summary>
    /// A string value copied into <paramref name="chars"/> without making a string, when it has no escapes and fits; the length
    /// copied, or -1 when the value must be read with <see cref="JsonElement.GetString"/>.
    /// </summary>
    public static int CopyPlainString(JsonElement value, Span<char> chars)
    {
        ReadOnlySpan<byte> utf8;
        if (!TryGetPlainString(value, out utf8) || utf8.Length > chars.Length)
        {
            return -1;
        }

        return Encoding.UTF8.GetChars(utf8, chars);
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
