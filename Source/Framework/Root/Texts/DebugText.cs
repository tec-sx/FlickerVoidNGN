using System;
using System.Globalization;
using System.Text;

namespace Straylight.Framework.Texts;

/// <summary>
/// Lines of numbers for a developer, put together piece by piece in one kept buffer, so a debug page makes nothing each frame:
/// <c>Add("Posed ").Add(count).End()</c>. What does not fit is cut off.
/// </summary>
public sealed class DebugText
{
    private const int MostBytes = 8191;

    private readonly byte[] _bytes = new byte[MostBytes + 1];
    private int _length;
    private int _line;

    /// <summary>The text put together so far, a zero after its end, up to which Dear ImGui reads.</summary>
    public ReadOnlySpan<byte> Bytes
    {
        get
        {
            _bytes[_length] = 0;
            return new ReadOnlySpan<byte>(_bytes, 0, _length);
        }
    }

    public DebugText Add(ReadOnlySpan<char> text)
    {
        int written;
        if (Encoding.UTF8.TryGetBytes(text, _bytes.AsSpan(_length, MostBytes - _length), out written))
        {
            _length += written;
        }

        return this;
    }

    public DebugText Add(long number)
    {
        int written;
        if (number.TryFormat(_bytes.AsSpan(_length, MostBytes - _length), out written, default, CultureInfo.InvariantCulture))
        {
            _length += written;
        }

        return this;
    }

    /// <summary>A number in a format such as <c>0.0</c>.</summary>
    public DebugText Add(double number, string format)
    {
        int written;
        if (number.TryFormat(_bytes.AsSpan(_length, MostBytes - _length), out written, format, CultureInfo.InvariantCulture))
        {
            _length += written;
        }

        return this;
    }

    /// <summary>A row of a table of times: the name, then the microseconds, each in its column.</summary>
    public DebugText AddTime(string name, double milliseconds)
    {
        Add(name);
        PadTo(14);
        int start = _length;
        Add(milliseconds * 1000, "0.0");
        int digits = _length - start;
        PadTo(14 + 9);
        int blank = _length - start - digits;
        if (blank > 0)
        {
            Span<byte> column = _bytes.AsSpan(start, digits + blank);
            column.Slice(0, digits).CopyTo(column.Slice(blank));
            column.Slice(0, blank).Fill((byte)' ');
        }

        return Add(" µs");
    }

    /// <summary>Ends the line; ending one with nothing on it leaves an empty line.</summary>
    public void End()
    {
        Add("\n");
        _line = _length;
    }

    /// <summary>Takes back what was put together after the first bytes, all of it by default.</summary>
    public void CutTo(int length = 0)
    {
        _length = length;
        _line = length;
    }

    /// <summary>Fills the line with blanks up to the column.</summary>
    public void PadTo(int column)
    {
        int end = Math.Min(_line + column, MostBytes);
        while (_length < end)
        {
            _bytes[_length] = (byte)' ';
            _length++;
        }
    }
}
