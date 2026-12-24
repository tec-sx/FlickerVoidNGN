using System;

namespace Straylight.Framework.Elements.Tree;

/// <summary>Hands out rows of a table that stand side by side; those given back are handed out again to who asks for as many.</summary>
internal sealed class RangeTable
{
    // The first range given back of each length, and for a range's first row the next of its length; both one higher, 0 for none.
    private int[] _freeOfLength = new int[32];
    private int[] _nextFree = new int[64];

    /// <summary>The rows the table has to have room for.</summary>
    public int Count { get; private set; }

    /// <summary>Takes rows and returns the first.</summary>
    public int Take(int length)
    {
        if (length == 0)
        {
            return 0;
        }

        if (length < _freeOfLength.Length && _freeOfLength[length] != 0)
        {
            int free = _freeOfLength[length] - 1;
            _freeOfLength[length] = _nextFree[free];
            return free;
        }

        int start = Count;
        Count += length;
        return start;
    }

    /// <summary>Gives rows back.</summary>
    public void Give(int start, int length)
    {
        if (length == 0)
        {
            return;
        }

        if (length >= _freeOfLength.Length)
        {
            Array.Resize(ref _freeOfLength, Math.Max(length + 1, _freeOfLength.Length * 2));
        }

        if (start >= _nextFree.Length)
        {
            Array.Resize(ref _nextFree, Math.Max(start + 1, _nextFree.Length * 2));
        }

        _nextFree[start] = _freeOfLength[length];
        _freeOfLength[length] = start + 1;
    }
}
