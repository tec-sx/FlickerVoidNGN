using System;
using System.Globalization;
using System.Numerics;
using System.Text;
using Hexa.NET.ImGui;

namespace Straylight.Extensions.Interface.Debug;

/// <summary>
/// A line of a debug window put together piece by piece in one kept buffer and drawn as it is, so a page that shows numbers makes
/// nothing each frame: <c>Add("Posed ").Add(count).Draw()</c>. On the main thread, one line at a time; what does not fit is cut off.
/// </summary>
public sealed unsafe class DebugText
{
    private readonly byte[] _bytes = new byte[1024];
    private int _length;

    /// <summary>The one line the page's windows share.</summary>
    public static readonly DebugText Line = new DebugText();

    /// <summary>The text put together so far.</summary>
    public ReadOnlySpan<byte> Bytes
    {
        get
        {
            return new ReadOnlySpan<byte>(_bytes, 0, _length);
        }
    }

    public DebugText Add(ReadOnlySpan<char> text)
    {
        int written;
        if (Encoding.UTF8.TryGetBytes(text, _bytes.AsSpan(_length), out written))
        {
            _length += written;
        }

        return this;
    }

    public DebugText Add(long number)
    {
        int written;
        if (number.TryFormat(_bytes.AsSpan(_length), out written, default, CultureInfo.InvariantCulture))
        {
            _length += written;
        }

        return this;
    }

    /// <summary>A number in a format such as <c>0.0</c>.</summary>
    public DebugText Add(double number, string format)
    {
        int written;
        if (number.TryFormat(_bytes.AsSpan(_length), out written, format, CultureInfo.InvariantCulture))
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

    /// <summary>The size it takes when drawn.</summary>
    public Vector2 Measure()
    {
        fixed (byte* text = _bytes)
        {
            return ImGui.CalcTextSize(text, text + _length);
        }
    }

    /// <summary>Draws the line and begins the next.</summary>
    public void Draw()
    {
        fixed (byte* text = _bytes)
        {
            ImGui.TextUnformatted(text, text + _length);
        }

        _length = 0;
    }

    private void PadTo(int column)
    {
        while (_length < column)
        {
            _bytes[_length] = (byte)' ';
            _length++;
        }
    }
}
