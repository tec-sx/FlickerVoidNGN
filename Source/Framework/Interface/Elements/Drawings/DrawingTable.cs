using System;

namespace Straylight.Framework.Elements.Drawings;

/// <summary>What the icons, shapes and pictures on the screen show.</summary>
internal sealed class DrawingTable
{
    public DrawingRow[] Rows = new DrawingRow[32];

    private int[] _free = new int[16];
    private int _freeCount;
    private int _count;

    public int Add(int node)
    {
        int row;
        if (_freeCount > 0)
        {
            _freeCount--;
            row = _free[_freeCount];
        }
        else
        {
            row = _count;
            _count++;
            if (row == Rows.Length)
            {
                Array.Resize(ref Rows, row * 2);
            }
        }

        Rows[row] = default;
        Rows[row].Node = node;
        return row;
    }

    public void Remove(int row)
    {
        Rows[row] = default;
        Rows[row].Node = -1;
        if (_freeCount == _free.Length)
        {
            Array.Resize(ref _free, _freeCount * 2);
        }

        _free[_freeCount] = row;
        _freeCount++;
    }
}
