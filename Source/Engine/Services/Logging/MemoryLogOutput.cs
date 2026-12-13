using System;

using Microsoft.Extensions.Logging;

namespace Straylight.Engine.Services.Logging;

/// <summary>
/// Keeps the last messages in one block of characters, for a console window or the editor's output panel. Each line is a row of
/// arrays, one per field; a reader compares <see cref="Version"/> with the one it saw last.
/// </summary>
public sealed class MemoryLogOutput : ILogOutput
{
    private readonly char[] _text;
    private readonly int[] _starts;
    private readonly int[] _lengths;
    private readonly LogLevel[] _levels;
    private readonly string[] _categories;
    private readonly DateTime[] _times;
    private int _first;
    private int _count;
    private int _writeAt;
    private long _version;

    public MemoryLogOutput(int lines, int characters)
    {
        _text = new char[characters];
        _starts = new int[lines];
        _lengths = new int[lines];
        _levels = new LogLevel[lines];
        _categories = new string[lines];
        _times = new DateTime[lines];
    }

    public int Count => _count;

    /// <summary>Goes up with every message.</summary>
    public long Version => _version;

    /// <summary>A line's text, the oldest at 0.</summary>
    public ReadOnlySpan<char> GetText(int index)
    {
        int row = GetRow(index);
        return new ReadOnlySpan<char>(_text, _starts[row], _lengths[row]);
    }

    public LogLevel GetLevel(int index)
    {
        int row = GetRow(index);
        return _levels[row];
    }

    public string GetCategory(int index)
    {
        int row = GetRow(index);
        return _categories[row];
    }

    public DateTime GetTime(int index)
    {
        int row = GetRow(index);
        return _times[row];
    }

    public void Write(in LogEntry entry)
    {
        int length = Math.Min(entry.Message.Length, _text.Length);
        int start = _writeAt;
        if (start + length > _text.Length)
        {
            DropFrom(start);
            start = 0;
        }

        if (_count == _starts.Length)
        {
            DropOldest();
        }

        while (_count > 0 && Overlaps(_first, start, length))
        {
            DropOldest();
        }

        ReadOnlySpan<char> message = entry.Message.Slice(0, length);
        Span<char> destination = new Span<char>(_text, start, length);
        message.CopyTo(destination);
        int row = _first + _count;
        if (row >= _starts.Length)
        {
            row -= _starts.Length;
        }

        _starts[row] = start;
        _lengths[row] = length;
        _levels[row] = entry.Level;
        _categories[row] = entry.Category;
        _times[row] = entry.Time;
        _count++;
        _writeAt = start + length;
        _version++;
    }

    public void Flush()
    {
    }

    private int GetRow(int index)
    {
        if ((uint)index >= (uint)_count)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        int row = _first + index;
        if (row >= _starts.Length)
        {
            row -= _starts.Length;
        }

        return row;
    }

    /// <summary>Going round to the start: every line from the old write position on was written before the last time round.</summary>
    private void DropFrom(int start)
    {
        while (_count > 0 && _starts[_first] >= start)
        {
            DropOldest();
        }
    }

    /// <summary>Whether the row's characters, counted as at least one, meet the range about to be written.</summary>
    private bool Overlaps(int row, int start, int length)
    {
        int rowStart = _starts[row];
        int rowEnd = rowStart + Math.Max(_lengths[row], 1);
        int end = start + Math.Max(length, 1);
        return rowStart < end && start < rowEnd;
    }

    private void DropOldest()
    {
        _categories[_first] = "";
        _first++;
        if (_first == _starts.Length)
        {
            _first = 0;
        }

        _count--;
    }
}
