using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Elements.Tree;

namespace Straylight.Framework.Elements.Controls;

/// <summary>
/// Shows one of several pages, each made when it first shows and kept after. As another comes the two slide side by side, one that lies
/// further on in the list from the right, for as long as the style's transition takes.
/// </summary>
internal sealed class PagesControl : ActingControl
{
    /// <summary>The pages as the model gave them, and the one it shows.</summary>
    public object? List;
    public object? Shown;

    /// <summary>Whether what the model says may be other than what was made.</summary>
    public bool IsChanged;

    /// <summary>The pages made so far.</summary>
    public readonly List<int> Blocks = new List<int>();

    /// <summary>The page that shows, and the one on its way out; none for no such.</summary>
    public int Showing = ElementTree.None;
    public int Going = ElementTree.None;

    // The element of each page made that was in focus as the page went.
    private readonly List<ElementHandle> _focused = new List<ElementHandle>();
    private Glide _way;
    private float _side;

    public PagesControl(ElementControls controls, int node)
        : base(controls, node)
    {
    }

    public override bool IsCut
    {
        get
        {
            return Going != ElementTree.None;
        }
    }

    public void Add(int block)
    {
        Blocks.Add(block);
        _focused.Add(ElementHandle.None);
    }

    public void RemoveAt(int index)
    {
        if (Blocks[index] == Showing)
        {
            Showing = ElementTree.None;
            Going = ElementTree.None;
        }
        else if (Blocks[index] == Going)
        {
            Going = ElementTree.None;
        }

        Blocks.RemoveAt(index);
        _focused.RemoveAt(index);
    }

    /// <summary>Shows a page that was made, or none.</summary>
    public void Turn(int block)
    {
        if (block == Showing)
        {
            return;
        }

        int before = Showing;
        Going = ElementTree.None;
        Showing = block;
        if (before != ElementTree.None)
        {
            RememberFocus(before);
            ref LookStyle look = ref GetLook();
            if (block != ElementTree.None && look.TransitionSeconds > 0 && Tree.IsPainted(Node))
            {
                Going = before;
                _side = 1;
                if (FindIndex(block) < FindIndex(before))
                {
                    _side = -1;
                }

                _way.Set(0);
                _way.Begin(1, look);
                Controls.Move(this);
            }
        }

        if (block != ElementTree.None)
        {
            Controls.AddArrived(this);
        }

        Tree.MarkUnmeasured(Node);
        Tree.IsPaintStale = true;
    }

    /// <summary>The element of the page that shows that was last in focus, or none.</summary>
    public int FindFocused()
    {
        int index = Blocks.IndexOf(Showing);
        return Tree.Find(_focused[index]);
    }

    public override Vector2 Measure(in LayoutStyle style, Vector2 room)
    {
        Vector2 most = Vector2.Zero;
        for (int child = Tree.GetFirst(Node); child != ElementTree.None; child = Tree.GetNext(child))
        {
            if (FindGroup(child) != NotShown)
            {
                Vector2 wanted = Controls.Layout.Measure(child, room);
                most = Vector2.Max(most, wanted);
            }
        }

        return most;
    }

    public override void Place(in LayoutStyle style, Vector2 start, Vector2 room)
    {
        for (int child = Tree.GetFirst(Node); child != ElementTree.None; child = Tree.GetNext(child))
        {
            if (FindGroup(child) != NotShown)
            {
                Controls.Layout.PlaceInside(child, start, room, style.ItemsAcross, style.ItemsDown);
            }
        }
    }

    public override bool Advance(float seconds)
    {
        _way.Advance(seconds);
        Tree.IsPlaceStale = true;
        if (_way.IsMoving && Going != ElementTree.None)
        {
            return true;
        }

        // The page that went is painted no longer.
        Going = ElementTree.None;
        Tree.IsPaintStale = true;
        return false;
    }

    public override int FindGroup(int child)
    {
        int block = Tree.BlockOf[child];
        if (block == Showing)
        {
            return Content;
        }

        if (block == Going)
        {
            return Leaving;
        }

        return NotShown;
    }

    public override Matrix3x2 FindPlace(int group)
    {
        if (Going == ElementTree.None)
        {
            return Matrix3x2.Identity;
        }

        float width = Tree.Sizes[Node].X * _side;
        if (group == Leaving)
        {
            return Matrix3x2.CreateTranslation(-width * _way.Now, 0);
        }

        return Matrix3x2.CreateTranslation(width * (1 - _way.Now), 0);
    }

    private void RememberFocus(int block)
    {
        int inside = Tree.Blocks[block].FirstTop;
        while (inside != ElementTree.None)
        {
            if ((Tree.States[inside] & ElementStates.Focus) != 0)
            {
                _focused[Blocks.IndexOf(block)] = Tree.GetHandle(inside);
                return;
            }

            inside = Tree.GetNextInside(inside, Node);
        }
    }

    private int FindIndex(int block)
    {
        object? item = Tree.Blocks[block].Item;
        int count = ViewList.GetCount(List);
        for (int i = 0; i < count; i++)
        {
            if (ViewList.IsSame(ViewList.GetItem(List!, i), item))
            {
                return i;
            }
        }

        return -1;
    }
}
