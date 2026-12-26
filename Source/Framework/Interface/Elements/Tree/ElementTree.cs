using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using Straylight.Framework.Elements.Controls;
using Straylight.Framework.Elements.Drawings;
using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Elements.Templates;
using Straylight.Framework.Elements.Texts;

namespace Straylight.Framework.Elements.Tree;

/// <summary>
/// The elements on the screen, one array a field. Those made together stand side by side in the order written, so an element is found
/// from its block's first by adding its place in the view's file, and what shows a list's items is made and taken away as one piece.
/// </summary>
internal sealed class ElementTree
{
    public const int None = -1;

    public PlanNode[] Plans = Array.Empty<PlanNode>();

    /// <summary>The element it lies in, the first that lies in it and the next in the same; none for no such.</summary>
    public int[] Parents = Array.Empty<int>();
    public int[] Firsts = Array.Empty<int>();
    public int[] Nexts = Array.Empty<int>();

    public int[] BlockOf = Array.Empty<int>();

    /// <summary>How often the place was given back, so what remembers an element knows that it is gone.</summary>
    public int[] Uses = Array.Empty<int>();
    public ElementStates[] States = Array.Empty<ElementStates>();
    public ElementFlags[] Flags = Array.Empty<ElementFlags>();

    /// <summary>The row of the style it has now.</summary>
    public int[] StyleOf = Array.Empty<int>();

    /// <summary>Its row in the table of what it is: the texts, the drawings or the controls.</summary>
    public int[] Rows = Array.Empty<int>();

    /// <summary>The room it was measured for and what it wants of it, its margin with both.</summary>
    public Vector2[] Offered = Array.Empty<Vector2>();
    public Vector2[] Wanted = Array.Empty<Vector2>();

    /// <summary>Where it lies in the element around it, and how large it is.</summary>
    public Vector2[] Positions = Array.Empty<Vector2>();
    public Vector2[] Sizes = Array.Empty<Vector2>();

    /// <summary>In a grid, its column in the low half and its row in the high one, from 0.</summary>
    public int[] Cells = Array.Empty<int>();

    /// <summary>The painting that painted it last.</summary>
    public int[] PaintedIn = Array.Empty<int>();

    /// <summary>The row of the group that one put it in, whose place moves it.</summary>
    public int[] Groups = Array.Empty<int>();

    public BlockRow[] Blocks = new BlockRow[16];

    public readonly StyleTable Styles;
    public readonly TextTable Texts;
    public readonly DrawingTable Drawings = new DrawingTable();
    public readonly List<ElementControl?> Controls = new List<ElementControl?>();

    /// <summary>Whether something has to be laid out, painted or only moved before the next picture.</summary>
    public bool IsLayoutStale;
    public bool IsPaintStale;
    public bool IsPlaceStale;

    private readonly RangeTable _nodes = new RangeTable();
    private readonly RangeTable _blocks = new RangeTable();
    private readonly List<int> _freeControls = new List<int>();

    public ElementTree(StyleTable styles, TextTable texts)
    {
        Styles = styles;
        Texts = texts;
    }

    /// <summary>Counts how often the views were painted.</summary>
    public int Paintings { get; set; } = 1;

    /// <summary>The elements there are, for the statistics.</summary>
    public int Count { get; private set; }

    /// <summary>Makes a block's elements, without a place among those of the host yet, and returns the block.</summary>
    public int AddBlock(ViewPlan view, int planned, int around, int host)
    {
        PlanBlock plan = view.Blocks[planned];
        int block = _blocks.Take(1);
        if (_blocks.Count > Blocks.Length)
        {
            Array.Resize(ref Blocks, Blocks.Length * 2);
        }

        int count = plan.Nodes.Count;
        int start = _nodes.Take(count);
        if (_nodes.Count > Plans.Length)
        {
            Grow(_nodes.Count);
        }

        ref BlockRow row = ref Blocks[block];
        row = default;
        row.View = view;
        row.Plan = plan;
        row.Start = start;
        row.Around = around;
        row.Host = host;
        row.FirstTop = None;
        row.LastTop = None;
        Count += count;

        for (int i = 0; i < count; i++)
        {
            int node = start + i;
            PlanNode made = plan.Nodes[i];
            Plans[node] = made;
            BlockOf[node] = block;
            Parents[node] = Move(made.Parent, start);
            Firsts[node] = Move(made.First, start);
            Nexts[node] = Move(made.Next, start);
            States[node] = ElementStates.None;
            Flags[node] = ElementFlags.Unmeasured | ElementFlags.Unplaced;
            StyleOf[node] = made.Style;
            Rows[node] = None;
            Offered[node] = new Vector2(float.NaN);
            Wanted[node] = Vector2.Zero;
            Positions[node] = Vector2.Zero;
            Sizes[node] = Vector2.Zero;
            PaintedIn[node] = 0;
            if (made.IsControl)
            {
                Flags[node] |= ElementFlags.Focusable;
            }

            if (made.Parent == PlanNode.None)
            {
                Parents[node] = host;
                row.LastTop = node;
                if (row.FirstTop == None)
                {
                    row.FirstTop = node;
                }
            }

            if (made.Type == ElementType.Text)
            {
                Rows[node] = Texts.Add(node);
            }
            else if (IsDrawing(made.Type))
            {
                Rows[node] = Drawings.Add(node);
            }
        }

        return block;
    }

    /// <summary>Takes a block's elements away; what its hosts hold has to be gone before.</summary>
    public void RemoveBlock(int block)
    {
        ref BlockRow row = ref Blocks[block];
        int count = row.Plan.Nodes.Count;
        for (int node = row.Start; node < row.Start + count; node++)
        {
            if ((Flags[node] & ElementFlags.OwnStyle) != 0)
            {
                Styles.Remove(StyleOf[node]);
            }

            if (Plans[node].Type == ElementType.Text)
            {
                Texts.Remove(Rows[node]);
            }
            else if (IsDrawing(Plans[node].Type))
            {
                Drawings.Remove(Rows[node]);
            }
            else if (Rows[node] != None)
            {
                Controls[Rows[node]] = null;
                _freeControls.Add(Rows[node]);
            }

            Flags[node] = ElementFlags.None;
            Rows[node] = None;
            BlockOf[node] = None;
            Uses[node]++;
        }

        _nodes.Give(row.Start, count);
        _blocks.Give(block, 1);
        row = default;
        Count -= count;
        IsPaintStale = true;
    }

    /// <summary>Gives an element what it keeps beside its box.</summary>
    public void AddControl(int node, ElementControl control)
    {
        control.Node = node;
        if (_freeControls.Count > 0)
        {
            int last = _freeControls.Count - 1;
            Rows[node] = _freeControls[last];
            Controls[Rows[node]] = control;
            _freeControls.RemoveAt(last);
            return;
        }

        Rows[node] = Controls.Count;
        Controls.Add(control);
    }

    /// <summary>The control of an element that acts by itself.</summary>
    public ActingControl GetActing(int node)
    {
        return Unsafe.As<ActingControl>(Controls[Rows[node]])!;
    }

    /// <summary>Whether an element is in the picture as it was painted last.</summary>
    public bool IsPainted(int node)
    {
        return PaintedIn[node] == Paintings;
    }

    /// <summary>Which item of the nearest list around an element it lies in, from 0; 0 for one in no list.</summary>
    public int FindItemIndex(int node)
    {
        int block = BlockOf[node];
        while (Blocks[block].Around != None && Plans[Blocks[block].Host].Type != ElementType.Each)
        {
            block = Blocks[block].Around;
        }

        if (Blocks[block].Around == None)
        {
            return 0;
        }

        int index = 0;
        int last = None;
        for (int item = Firsts[Blocks[block].Host]; item != None && BlockOf[item] != block; item = Nexts[item])
        {
            if (BlockOf[item] != last)
            {
                last = BlockOf[item];
                index++;
            }
        }

        return index;
    }

    /// <summary>Puts the elements of blocks into the one they lie in, in the order of the blocks.</summary>
    public void Link(int host, ReadOnlySpan<int> blocks)
    {
        int next = None;
        for (int i = blocks.Length - 1; i >= 0; i--)
        {
            ref BlockRow row = ref Blocks[blocks[i]];
            if (row.FirstTop == None)
            {
                continue;
            }

            Nexts[row.LastTop] = next;
            next = row.FirstTop;
        }

        Firsts[host] = next;
        MarkUnmeasured(host);
    }

    /// <summary>Has an element measured and placed again, and what it lies in with it, as that may then be of another size.</summary>
    public void MarkUnmeasured(int node)
    {
        const ElementFlags Both = ElementFlags.Unmeasured | ElementFlags.Unplaced;
        Flags[node] |= Both;
        IsLayoutStale = true;
        node = Parents[node];

        // Those around one that waits for it already do too, but around a list: it is not laid out itself, so it always waits.
        while (node != None && ((Flags[node] & Both) != Both || Plans[node].Type == ElementType.Each))
        {
            Flags[node] |= Both;
            node = Parents[node];
        }
    }

    /// <summary>
    /// The first element laid out by one: a list's items stand for it, as if they had been written there. It may take no room now.
    /// </summary>
    public int GetFirst(int node)
    {
        return Settle(Firsts[node]);
    }

    /// <summary>The element laid out after another by the same one.</summary>
    public int GetNext(int node)
    {
        int next = Nexts[node];
        while (next == None)
        {
            node = Parents[node];
            if (node == None || Plans[node].Type != ElementType.Each)
            {
                return None;
            }

            next = Nexts[node];
        }

        return Settle(next);
    }

    /// <summary>The element after another in the order written, among those that lie in a third; from that one itself, its first.</summary>
    public int GetNextInside(int node, int outermost)
    {
        if (Firsts[node] != None)
        {
            return Firsts[node];
        }

        while (node != outermost)
        {
            if (Nexts[node] != None)
            {
                return Nexts[node];
            }

            node = Parents[node];
        }

        return None;
    }

    /// <summary>What to remember an element by, or none by.</summary>
    public ElementHandle GetHandle(int node)
    {
        if (node == None)
        {
            return ElementHandle.None;
        }

        return new ElementHandle(node, Uses[node]);
    }

    /// <summary>The element remembered, or none once it was taken away.</summary>
    public int Find(in ElementHandle handle)
    {
        if (handle.Node == None || Uses[handle.Node] != handle.Use)
        {
            return None;
        }

        return handle.Node;
    }

    /// <summary>Whether an element is another or lies in it.</summary>
    public bool IsInside(int node, int outer)
    {
        while (node != None && node != outer)
        {
            node = Parents[node];
        }

        return node != None;
    }

    /// <summary>Whether an element is to be seen, as far as its style and those of all it lies in say.</summary>
    public bool IsShown(int node)
    {
        while (node != None)
        {
            int style = StyleOf[node];
            if (Styles.Looks[style].IsHidden || !Styles.Layouts[style].IsVisible)
            {
                return false;
            }

            node = Parents[node];
        }

        return true;
    }

    /// <summary>Whether an element and all it lies in take room, seen or not.</summary>
    public bool IsVisible(int node)
    {
        while (node != None)
        {
            if (!Styles.Layouts[StyleOf[node]].IsVisible)
            {
                return false;
            }

            node = Parents[node];
        }

        return true;
    }

    /// <summary>Whether what an element of a type shows is a row of <see cref="Drawings"/>.</summary>
    public static bool IsDrawing(ElementType type)
    {
        return type == ElementType.Icon || type == ElementType.Shape || type == ElementType.Picture;
    }

    // Goes into lists until something that is laid out, past those with nothing in them.
    private int Settle(int node)
    {
        while (node != None && Plans[node].Type == ElementType.Each)
        {
            int next = Firsts[node];
            while (next == None)
            {
                next = Nexts[node];
                if (next != None)
                {
                    break;
                }

                node = Parents[node];
                if (node == None || Plans[node].Type != ElementType.Each)
                {
                    return None;
                }
            }

            node = next;
        }

        return node;
    }

    private static int Move(int local, int start)
    {
        if (local == PlanNode.None)
        {
            return None;
        }

        return start + local;
    }

    private void Grow(int count)
    {
        int length = Math.Max(Math.Max(count, 256), Plans.Length * 2);
        Array.Resize(ref Plans, length);
        Array.Resize(ref Parents, length);
        Array.Resize(ref Firsts, length);
        Array.Resize(ref Nexts, length);
        Array.Resize(ref BlockOf, length);
        Array.Resize(ref Uses, length);
        Array.Resize(ref States, length);
        Array.Resize(ref Flags, length);
        Array.Resize(ref StyleOf, length);
        Array.Resize(ref Rows, length);
        Array.Resize(ref Offered, length);
        Array.Resize(ref Wanted, length);
        Array.Resize(ref Positions, length);
        Array.Resize(ref Sizes, length);
        Array.Resize(ref Cells, length);
        Array.Resize(ref PaintedIn, length);
        Array.Resize(ref Groups, length);
    }
}
