using System;
using System.Globalization;

namespace Straylight.Engine.Services.Logging;

/// <summary>Puts a message together in memory the caller owns, usually on the stack, without making a string; text that does not fit is cut.</summary>
public ref struct LogText
{
    private readonly Span<char> _buffer;
    private int _length;

    public LogText(Span<char> buffer)
    {
        _buffer = buffer;
        _length = 0;
    }

    public readonly int Length => _length;

    public void Append(string text)
    {
        ReadOnlySpan<char> characters = text;
        Append(characters);
    }

    public void Append(scoped ReadOnlySpan<char> text)
    {
        Span<char> free = _buffer.Slice(_length);
        int count = Math.Min(text.Length, free.Length);
        ReadOnlySpan<char> fitting = text.Slice(0, count);
        fitting.CopyTo(free);
        _length += count;
    }

    public void Append(char character)
    {
        if (_length < _buffer.Length)
        {
            _buffer[_length] = character;
            _length++;
        }
    }

    public void Append(int value)
    {
        Span<char> free = _buffer.Slice(_length);
        int written;
        if (value.TryFormat(free, out written, default, CultureInfo.InvariantCulture))
        {
            _length += written;
            return;
        }

        Span<char> digits = stackalloc char[16];
        value.TryFormat(digits, out written, default, CultureInfo.InvariantCulture);
        Append(digits.Slice(0, written));
    }

    public void Append(long value)
    {
        Span<char> free = _buffer.Slice(_length);
        int written;
        if (value.TryFormat(free, out written, default, CultureInfo.InvariantCulture))
        {
            _length += written;
            return;
        }

        Span<char> digits = stackalloc char[24];
        value.TryFormat(digits, out written, default, CultureInfo.InvariantCulture);
        Append(digits.Slice(0, written));
    }

    public void Append(float value)
    {
        Span<char> free = _buffer.Slice(_length);
        int written;
        if (value.TryFormat(free, out written, default, CultureInfo.InvariantCulture))
        {
            _length += written;
            return;
        }

        Span<char> digits = stackalloc char[32];
        value.TryFormat(digits, out written, default, CultureInfo.InvariantCulture);
        Append(digits.Slice(0, written));
    }

    public void Append(double value)
    {
        Span<char> free = _buffer.Slice(_length);
        int written;
        if (value.TryFormat(free, out written, default, CultureInfo.InvariantCulture))
        {
            _length += written;
            return;
        }

        Span<char> digits = stackalloc char[32];
        value.TryFormat(digits, out written, default, CultureInfo.InvariantCulture);
        Append(digits.Slice(0, written));
    }

    public void Append(bool value)
    {
        if (value)
        {
            Append("true");
        }
        else
        {
            Append("false");
        }
    }

    /// <summary>What was written so far.</summary>
    public readonly ReadOnlySpan<char> AsSpan()
    {
        return _buffer.Slice(0, _length);
    }
}
