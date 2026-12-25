using System.Collections.Generic;
using System.Numerics;
using Straylight.Framework.Elements.Controls;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Elements.Tree;

namespace Straylight.Framework.Elements.Input;

/// <summary>
/// The one element the keys act on. The pointer and the keys move it alike, a part of a view that holds the focus keeps it to itself
/// while it shows, and what is taken away hands it to what is nearest.
/// </summary>
internal sealed class ElementFocus
{
    private readonly ElementTree _tree;
    private readonly ElementStyler _styler;
    private readonly ElementPainter _painter;
    private readonly ElementControls _controls;
    private readonly ElementCalls _calls;
    private readonly StateChain _within;
    private readonly List<HolderRow> _holders = new List<HolderRow>();
    private ElementHandle _focused = ElementHandle.None;

    // Where the element in focus was painted last.
    private Vector2 _least;
    private Vector2 _most;

    public ElementFocus(ElementTree tree, ElementStyler styler, ElementPainter painter, ElementControls controls, ElementCalls calls)
    {
        _tree = tree;
        _styler = styler;
        _painter = painter;
        _controls = controls;
        _calls = calls;
        _within = new StateChain(tree, styler, ElementStates.FocusWithin);
    }

    /// <summary>The element in focus, or none.</summary>
    public int Node
    {
        get
        {
            return _tree.Find(_focused);
        }
    }

    /// <summary>The part in front that keeps the focus, or none.</summary>
    public int Holder
    {
        get
        {
            if (_holders.Count == 0)
            {
                return ElementTree.None;
            }

            return _tree.Find(_holders[_holders.Count - 1].Holder);
        }
    }

    /// <summary>The field the player writes in, which keeps the focus as the pointer passes over others, or none.</summary>
    public int Written
    {
        get
        {
            if (_controls.Written == null)
            {
                return ElementTree.None;
            }

            return _controls.Written.Node;
        }
    }

    /// <summary>Ends the writing in a field.</summary>
    public void StopWriting()
    {
        _controls.StopWriting(true);
    }

    /// <summary>Whether an element can be acted on: it takes the focus, is of use and lies in no part behind the one that holds the focus.</summary>
    public bool CanTake(int node)
    {
        return (_tree.Flags[node] & ElementFlags.Focusable) != 0 && CanReach(node);
    }

    /// <summary>Whether an element is of use and lies in no part behind the one that holds the focus.</summary>
    public bool CanReach(int node)
    {
        if ((_tree.States[node] & ElementStates.Disabled) != 0)
        {
            return false;
        }

        int holder = Holder;
        return holder == ElementTree.None || _tree.IsInside(node, holder);
    }

    /// <summary>Gives an element the focus, or takes it off all by none, and has the parts around it told that its item is the one chosen.</summary>
    public void Set(int node)
    {
        SetOver(node);
        if (node != ElementTree.None)
        {
            TellItem(node, true);
        }
    }

    /// <summary>Gives an element the focus as the pointer passes over it or what had it is gone, which chooses nothing.</summary>
    public void SetOver(int node)
    {
        int before = Node;
        if (node == before)
        {
            if (node == ElementTree.None)
            {
                // What had it may be gone and what was around it not.
                _within.Set(node);
            }

            return;
        }

        if (before != ElementTree.None)
        {
            _styler.SetStates(before, ElementStates.Focus, false);
        }

        // A field is written in only while it has the focus.
        _controls.StopWriting(true);
        _focused = _tree.GetHandle(node);
        _within.Set(node);
        if (node != ElementTree.None)
        {
            _styler.SetStates(node, ElementStates.Focus, true);
            RememberPlace(node);
            TellItem(node, false);
        }
    }

    /// <summary>Gives the focus to what lies in a direction from the element that has it; false when nothing does.</summary>
    public bool Move(FocusDirectionType direction)
    {
        int from = Node;
        int holder = Holder;
        if (from == ElementTree.None)
        {
            return SetFirst(holder);
        }

        RememberPlace(from);
        Vector2 fromLeast = _least;
        Vector2 fromMost = _most;
        FocusFinder.Turn(direction, ref fromLeast, ref fromMost);
        int best = ElementTree.None;
        Vector2 bestLeast = Vector2.Zero;
        Vector2 bestMost = Vector2.Zero;
        for (int i = 0; i < _painter.HitCount; i++)
        {
            ref HitRow hit = ref _painter.Hits[i];
            int node = _tree.Find(hit.Element);
            if (node == ElementTree.None || node == from || !CanTake(node))
            {
                continue;
            }

            Vector2 least;
            Vector2 most;
            _painter.GetBounds(hit, out least, out most);
            FocusFinder.Turn(direction, ref least, ref most);
            if (!FocusFinder.IsAhead(fromLeast, fromMost, least, most))
            {
                continue;
            }

            if (best == ElementTree.None || FocusFinder.IsBetter(direction, fromLeast, fromMost, least, most, bestLeast, bestMost))
            {
                best = node;
                bestLeast = least;
                bestMost = most;
            }
        }

        if (best == ElementTree.None)
        {
            return false;
        }

        Set(best);
        _controls.Reveal(best, false);
        return true;
    }

    /// <summary>Gives the focus to the first in a part that takes it, one said to be the first before all others; false when none does.</summary>
    public bool SetFirst(int part)
    {
        int first = ElementTree.None;
        for (int i = 0; i < _painter.HitCount; i++)
        {
            int node = _tree.Find(_painter.Hits[i].Element);
            if (node == ElementTree.None || !CanTake(node) || (part != ElementTree.None && !_tree.IsInside(node, part)))
            {
                continue;
            }

            if ((_tree.Flags[node] & ElementFlags.First) != 0)
            {
                first = node;
                break;
            }

            if (first == ElementTree.None)
            {
                first = node;
            }
        }

        if (first == ElementTree.None)
        {
            return false;
        }

        SetShown(first);
        return true;
    }

    /// <summary>After the views were painted: hands the focus to a part that came and holds it, back once that went, and on from what is gone.</summary>
    public void Settle()
    {
        LeaveHolders();
        EnterHolders();
        EnterPages();
        int node = Node;
        if (node != ElementTree.None && CanTake(node) && _tree.IsShown(node))
        {
            return;
        }

        if (Holder == ElementTree.None || !SetNearest())
        {
            Set(ElementTree.None);
        }
    }

    // Those that hold it no longer give it back, the last that came first.
    private void LeaveHolders()
    {
        for (int i = _holders.Count - 1; i >= 0; i--)
        {
            int holder = _tree.Find(_holders[i].Holder);
            if (holder != ElementTree.None && _painter.Holders.Contains(holder))
            {
                continue;
            }

            int back = _tree.Find(_holders[i].ReturnTo);
            bool wasInFront = i == _holders.Count - 1;
            _holders.RemoveAt(i);
            if (wasInFront)
            {
                bool canReturn = back != ElementTree.None && CanTake(back) && _tree.IsShown(back);
                if (canReturn)
                {
                    SetShown(back);
                }
                else if (Holder == ElementTree.None || !SetFirst(Holder))
                {
                    Set(ElementTree.None);
                }
            }
            else if (i < _holders.Count)
            {
                // The one over it gives the focus back to where this one would have.
                HolderRow over = _holders[i];
                over.ReturnTo = _tree.GetHandle(back);
                _holders[i] = over;
            }
        }
    }

    private void EnterHolders()
    {
        List<int> painted = _painter.Holders;
        for (int i = 0; i < painted.Count; i++)
        {
            if (i < _holders.Count && _tree.Find(_holders[i].Holder) == painted[i])
            {
                continue;
            }

            HolderRow row;
            row.Holder = _tree.GetHandle(painted[i]);
            row.ReturnTo = _focused;
            for (int known = _holders.Count - 1; known > i; known--)
            {
                // One that held it already and lies further back now.
                if (_tree.Find(_holders[known].Holder) == painted[i])
                {
                    row = _holders[known];
                    _holders.RemoveAt(known);
                }
            }

            _holders.Insert(i, row);
            if (i == _holders.Count - 1 && !SetFirst(painted[i]))
            {
                Set(ElementTree.None);
            }
        }
    }

    private bool SetNearest()
    {
        int nearest = ElementTree.None;
        float least = float.PositiveInfinity;
        for (int i = 0; i < _painter.HitCount; i++)
        {
            ref HitRow hit = ref _painter.Hits[i];
            int node = _tree.Find(hit.Element);
            if (node == ElementTree.None || !CanTake(node))
            {
                continue;
            }

            Vector2 from;
            Vector2 to;
            _painter.GetBounds(hit, out from, out to);
            float nearness = FocusFinder.GetNearness(_least, _most, from, to);
            if (nearness < least)
            {
                least = nearness;
                nearest = node;
            }
        }

        if (nearest == ElementTree.None)
        {
            return false;
        }

        // Nobody chose it: the item chosen stays so, though its card's button went with a press on it.
        SetOver(nearest);
        _controls.Reveal(nearest, true);
        return true;
    }

    // What nobody pointed at is brought where it is seen.
    private void SetShown(int node)
    {
        Set(node);
        _controls.Reveal(node, true);
    }

    // A page that came takes the focus where the page before had it: what had it when the page went, or its first.
    private void EnterPages()
    {
        List<PagesControl> arrived = _controls.Arrived;
        for (int i = 0; i < arrived.Count; i++)
        {
            PagesControl pages = arrived[i];
            int holder = Holder;
            if (holder == ElementTree.None || pages.Showing == ElementTree.None || !_tree.IsInside(pages.Node, holder))
            {
                continue;
            }

            int before = pages.FindFocused();
            if (before != ElementTree.None && CanTake(before) && _tree.IsShown(before))
            {
                SetShown(before);
            }
            else
            {
                SetFirst(pages.Node);
            }
        }

        arrived.Clear();
    }

    private void RememberPlace(int node)
    {
        for (int i = 0; i < _painter.HitCount; i++)
        {
            if (_painter.Hits[i].Element.Node == node)
            {
                _painter.GetBounds(_painter.Hits[i], out _least, out _most);
                return;
            }
        }
    }

    // Each part around that asks for it is told whose element has the focus, or was chosen; a part whose element is none of its items' isn't.
    private void TellItem(int node, bool isChosen)
    {
        int part = _tree.Parents[node];
        while (part != ElementTree.None)
        {
            PlanBinding? asked = _tree.Plans[part].Focused;
            if (isChosen)
            {
                asked = _tree.Plans[part].Chosen;
            }

            int next = _tree.Parents[part];
            object? item = null;
            if (asked != null)
            {
                item = FindItem(node, _tree.BlockOf[part]);
            }

            if (asked != null && item != null)
            {
                ViewValue value = default;
                ViewModel? model = item as ViewModel;
                if (model != null)
                {
                    value.Set(model);
                }
                else
                {
                    value.Set(item as string);
                }

                _calls.Write(part, asked, value);
            }

            part = next;
        }
    }

    // What the outermost block in another that an element lies in shows.
    private object? FindItem(int node, int outer)
    {
        int block = _tree.BlockOf[node];
        if (block == outer)
        {
            return null;
        }

        while (_tree.Blocks[block].Around != outer)
        {
            block = _tree.Blocks[block].Around;
        }

        return _tree.Blocks[block].Item;
    }
}
