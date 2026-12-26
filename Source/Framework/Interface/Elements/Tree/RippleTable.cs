using System;
using System.Numerics;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Elements.Tree;

/// <summary>The ripples that run now, one an element: a press on one whose style has a ripple starts it.</summary>
internal sealed class RippleTable
{
    private readonly ElementTree _tree;
    private readonly PaintList _list;
    private RippleRow[] _rows = new RippleRow[4];
    private int _count;

    public RippleTable(ElementTree tree, PaintList list)
    {
        _tree = tree;
        _list = list;
    }

    /// <summary>The innermost element around one, itself counted, whose style has a ripple, or none.</summary>
    public int FindTaker(int node)
    {
        while (node != ElementTree.None && _tree.Styles.Looks[_tree.StyleOf[node]].Ripple.Seconds <= 0)
        {
            node = _tree.Parents[node];
        }

        return node;
    }

    /// <summary>Has a ripple run from the middle of the innermost element around one that takes it, as a key runs what is in focus.</summary>
    public void StartAround(int node)
    {
        int taker = FindTaker(node);
        if (taker != ElementTree.None)
        {
            Start(taker, _tree.Sizes[taker] * 0.5f);
        }
    }

    /// <summary>Has a ripple run over an element from a place in it.</summary>
    public void Start(int node, Vector2 at)
    {
        ElementHandle element = _tree.GetHandle(node);
        int row = Find(element);
        if (row == ElementTree.None)
        {
            if (_count == _rows.Length)
            {
                Array.Resize(ref _rows, _count * 2);
            }

            row = _count;
            _count++;
        }

        ref RippleRow started = ref _rows[row];
        started.Element = element;
        started.At = at;
        started.Start = _list.Seconds;
        started.Seconds = _tree.Styles.Looks[_tree.StyleOf[node]].Ripple.Seconds;
        _tree.IsPaintStale = true;
    }

    /// <summary>Forgets those that ran out.</summary>
    public void Advance()
    {
        for (int i = _count - 1; i >= 0; i--)
        {
            if (_list.Seconds - _rows[i].Start >= _rows[i].Seconds)
            {
                _count--;
                _rows[i] = _rows[_count];
                _rows[_count] = default;
                _tree.IsPaintStale = true;
            }
        }
    }

    /// <summary>The ripple over an element as it is to be painted; false when none runs.</summary>
    public bool TryFind(int node, Vector2 position, Vector2 size, out PaintRipple ripple)
    {
        ripple = default;
        if (_count == 0)
        {
            return false;
        }

        int row = Find(_tree.GetHandle(node));
        if (row == ElementTree.None)
        {
            return false;
        }

        ripple = _tree.Styles.Looks[_tree.StyleOf[node]].Ripple;
        ripple.Middle = position + _rows[row].At;
        ripple.Start = _rows[row].Start;
        if (ripple.Reach <= 0)
        {
            // As far as its farthest corner.
            Vector2 farthest = Vector2.Max(_rows[row].At, size - _rows[row].At);
            ripple.Reach = farthest.Length();
        }

        return true;
    }

    private int Find(ElementHandle element)
    {
        for (int i = 0; i < _count; i++)
        {
            if (_rows[i].Element.Node == element.Node && _rows[i].Element.Use == element.Use)
            {
                return i;
            }
        }

        return ElementTree.None;
    }
}
