using System;

namespace Straylight.Engine.Managers.Graphics.Commands;

/// <summary>
/// Numbers the command lists in the order they were begun and tells up to which number all have run on the GPU. What is let go while
/// lists are recorded may be used by any of them, whichever is sent first, so it waits for the last one begun.
/// </summary>
internal sealed class ListNumbers
{
    private const ulong Recording = ulong.MaxValue;

    // The timeline value each list was sent with, in a ring from the oldest that may still run.
    private ulong[] _values = new ulong[16];
    private ulong _oldest = 1;
    private ulong _next = 1;

    /// <summary>The number of the list begun last; 0 before the first.</summary>
    public ulong Last
    {
        get
        {
            return _next - 1;
        }
    }

    public ulong Begin()
    {
        if (_next - _oldest == (ulong)_values.Length)
        {
            Grow();
        }

        ulong number = _next;
        _next++;
        _values[IndexOf(number)] = Recording;
        return number;
    }

    /// <summary>The list was sent, and has run once the device's timeline reaches the value.</summary>
    public void Send(ulong number, ulong value)
    {
        _values[IndexOf(number)] = value;
    }

    /// <summary>The list is never sent, or was begun anew under another number.</summary>
    public void Drop(ulong number)
    {
        if (number >= _oldest && _values[IndexOf(number)] == Recording)
        {
            _values[IndexOf(number)] = 0;
        }
    }

    /// <summary>The number up to which every list has run, or never will, now that the timeline is at the value.</summary>
    public ulong Finish(ulong completed)
    {
        while (_oldest < _next && _values[IndexOf(_oldest)] <= completed)
        {
            _oldest++;
        }

        return _oldest - 1;
    }

    private int IndexOf(ulong number)
    {
        return (int)(number & (ulong)(_values.Length - 1));
    }

    private void Grow()
    {
        ulong[] values = new ulong[_values.Length * 2];
        for (ulong number = _oldest; number < _next; number++)
        {
            values[(int)(number & (ulong)(values.Length - 1))] = _values[IndexOf(number)];
        }

        _values = values;
    }
}
