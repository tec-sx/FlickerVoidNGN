using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using Straylight.Framework.Elements.Controls;
using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Elements.Templates;

namespace Straylight.Framework.Elements.Tree;

/// <summary>
/// Finds where every element lies. First each is asked what it wants of the room there is, from the inside out; then each is given its
/// place, from the outside in. Only what changed, and what that moves, is asked and placed again.
/// </summary>
internal sealed class ElementLayout
{
    // Sums of parts differ from the whole by less than this.
    private const float Tolerance = 0.01f;

    private readonly ElementTree _tree;
    private readonly GridLayout _grid;

    public ElementLayout(ElementTree tree)
    {
        _tree = tree;
        _grid = new GridLayout(tree, this);
    }

    /// <summary>Lays out a view's outermost element, which has the whole of a size.</summary>
    public void Update(int root, Vector2 size)
    {
        const ElementFlags Stale = ElementFlags.Unmeasured | ElementFlags.Unplaced;
        bool isRight = (_tree.Flags[root] & Stale) == 0 && _tree.Offered[root] == size;
        if (isRight || !_tree.Styles.Layouts[_tree.StyleOf[root]].IsVisible)
        {
            return;
        }

        Measure(root, size);
        PlaceInside(root, Vector2.Zero, size, StyleAlignType.Stretch, StyleAlignType.Stretch);
        _tree.IsPaintStale = true;
    }

    /// <summary>Lays out a view's outermost element as large as it wants to be.</summary>
    public void UpdateFree(int root)
    {
        const ElementFlags Stale = ElementFlags.Unmeasured | ElementFlags.Unplaced;
        if ((_tree.Flags[root] & Stale) == 0 || !_tree.Styles.Layouts[_tree.StyleOf[root]].IsVisible)
        {
            return;
        }

        Vector2 wanted = Measure(root, new Vector2(float.PositiveInfinity));
        PlaceInside(root, Vector2.Zero, wanted, StyleAlignType.Stretch, StyleAlignType.Stretch);
        _tree.IsPaintStale = true;
    }

    /// <summary>What an element wants of a room, with its margin; a part of the room without end is as large as it needs to be.</summary>
    public Vector2 Measure(int node, Vector2 room)
    {
        ref LayoutStyle style = ref _tree.Styles.Layouts[_tree.StyleOf[node]];
        if (!style.IsVisible)
        {
            _tree.Wanted[node] = Vector2.Zero;
            return Vector2.Zero;
        }

        ref ElementFlags flags = ref _tree.Flags[node];
        if ((flags & ElementFlags.Unmeasured) == 0 && _tree.Offered[node] == room)
        {
            return _tree.Wanted[node];
        }

        flags &= ~ElementFlags.Unmeasured;
        flags |= ElementFlags.Unplaced;
        _tree.Offered[node] = room;
        Vector2 margin = new Vector2(style.Margin.Left + style.Margin.Right, style.Margin.Top + style.Margin.Bottom);
        Vector2 padding = new Vector2(style.Padding.Left + style.Padding.Right, style.Padding.Top + style.Padding.Bottom);
        Vector2 inside = room - margin;
        bool isWidthSet = FindLength(style.WidthType, style.Width, room.X, ref inside.X);
        bool isHeightSet = FindLength(style.HeightType, style.Height, room.Y, ref inside.Y);
        inside.X = Limit(inside.X, style.MinWidth, style.MaxWidth);
        inside.Y = Limit(inside.Y, style.MinHeight, style.MaxHeight);
        Vector2 content = MeasureContent(node, style, Vector2.Max(inside - padding, Vector2.Zero));
        Vector2 size = content + padding;
        if (isWidthSet)
        {
            size.X = inside.X;
        }

        if (isHeightSet)
        {
            size.Y = inside.Y;
        }

        size.X = Limit(size.X, style.MinWidth, style.MaxWidth);
        size.Y = Limit(size.Y, style.MinHeight, style.MaxHeight);
        Vector2 wanted = size + margin;
        _tree.Wanted[node] = wanted;
        return wanted;
    }

    /// <summary>
    /// Gives an element its place in a slot, its margin inside that. What fills the slot and what is aligned in it is for the element to
    /// say, and for what it lies in where it doesn't.
    /// </summary>
    public void PlaceInside(int node, Vector2 slot, Vector2 size, StyleAlignType across, StyleAlignType down)
    {
        ref LayoutStyle style = ref _tree.Styles.Layouts[_tree.StyleOf[node]];
        if (!style.IsVisible)
        {
            return;
        }

        if (style.AlignAcross != StyleAlignType.Auto)
        {
            across = style.AlignAcross;
        }

        if (style.AlignDown != StyleAlignType.Auto)
        {
            down = style.AlignDown;
        }

        Vector2 wanted = _tree.Wanted[node];
        Vector2 position;
        Vector2 found;
        position.X = FindPlace(slot.X, size.X, wanted.X, style.WidthType, style.Width, style.Margin.Left, style.Margin.Right, style.MinWidth, style.MaxWidth, across, out found.X);
        position.Y = FindPlace(slot.Y, size.Y, wanted.Y, style.HeightType, style.Height, style.Margin.Top, style.Margin.Bottom, style.MinHeight, style.MaxHeight, down, out found.Y);
        Place(node, position, found);
    }

    /// <summary>Gives an element its place in the one around it, without its margin.</summary>
    public void Place(int node, Vector2 position, Vector2 size)
    {
        ref LayoutStyle style = ref _tree.Styles.Layouts[_tree.StyleOf[node]];
        Vector2 margin = new Vector2(style.Margin.Left + style.Margin.Right, style.Margin.Top + style.Margin.Bottom);
        Vector2 whole = size + margin;
        Vector2 wanted = _tree.Wanted[node];
        if (whole.X < wanted.X - Tolerance || whole.Y < wanted.Y - Tolerance)
        {
            // Smaller than it was measured for, so its lines break elsewhere, and what fills shares less.
            Measure(node, whole);
        }

        ref ElementFlags flags = ref _tree.Flags[node];
        _tree.Positions[node] = position;
        if ((flags & ElementFlags.Unplaced) == 0 && _tree.Sizes[node] == size)
        {
            return;
        }

        flags &= ~ElementFlags.Unplaced;
        _tree.Sizes[node] = size;
        Vector2 start = new Vector2(style.Padding.Left, style.Padding.Top);
        Vector2 padding = start + new Vector2(style.Padding.Right, style.Padding.Bottom);
        Vector2 inside = Vector2.Max(size - padding, Vector2.Zero);
        PlaceContent(node, style, start, inside);
    }

    private Vector2 MeasureContent(int node, in LayoutStyle style, Vector2 room)
    {
        PlanNode plan = _tree.Plans[node];
        if (plan.Type == ElementType.Text)
        {
            return _tree.Texts.Measure(_tree.Rows[node], room.X);
        }

        if (ElementTree.IsDrawing(plan.Type))
        {
            return MeasureDrawing(node, style, room);
        }

        if (plan.IsActing)
        {
            ActingControl control = _tree.GetActing(node);
            return control.Measure(style, room);
        }

        return MeasureChildren(node, style, room);
    }

    /// <summary>What the elements in one want of a room, as its style lays them out.</summary>
    public Vector2 MeasureChildren(int node, in LayoutStyle style, Vector2 room)
    {
        switch (style.Layout)
        {
            case StyleLayoutType.Row:
                return MeasureLine(node, style, room, 0);
            case StyleLayoutType.Column:
                return MeasureLine(node, style, room, 1);
            case StyleLayoutType.Wrap:
                return FlowWrap(node, style, Vector2.Zero, room, false);
            case StyleLayoutType.Grid:
                return _grid.Measure(node, style, room);
            default:
                return MeasureOver(node, room);
        }
    }

    private void PlaceContent(int node, in LayoutStyle style, Vector2 start, Vector2 room)
    {
        PlanNode plan = _tree.Plans[node];
        if (plan.Type == ElementType.Text)
        {
            // The lines it is painted with are the ones of the width it has.
            _tree.Texts.Measure(_tree.Rows[node], room.X);
            return;
        }

        if (plan.IsActing)
        {
            ActingControl control = _tree.GetActing(node);
            control.Place(style, start, room);
            return;
        }

        if (_tree.Firsts[node] != ElementTree.None)
        {
            PlaceChildren(node, style, start, room);
        }
    }

    /// <summary>Gives the elements in one their places in a room, as its style lays them out.</summary>
    public void PlaceChildren(int node, in LayoutStyle style, Vector2 start, Vector2 room)
    {
        switch (style.Layout)
        {
            case StyleLayoutType.Row:
                PlaceLine(node, style, start, room, 0);
                break;
            case StyleLayoutType.Column:
                PlaceLine(node, style, start, room, 1);
                break;
            case StyleLayoutType.Wrap:
                FlowWrap(node, style, start, room, true);
                break;
            case StyleLayoutType.Grid:
                _grid.Place(node, style, start, room);
                break;
            default:
                PlaceOver(node, style, start, room);
                break;
        }
    }

    // As large as it is by itself; where the style says one side, the other keeps its form.
    private Vector2 MeasureDrawing(int node, in LayoutStyle style, Vector2 room)
    {
        Vector2 size = _tree.Drawings.Rows[_tree.Rows[node]].Size;
        bool isWidthSet = style.WidthType == StyleSizeType.Number || style.WidthType == StyleSizeType.Percent;
        bool isHeightSet = style.HeightType == StyleSizeType.Number || style.HeightType == StyleSizeType.Percent;
        if (size.X <= 0 || size.Y <= 0 || isWidthSet == isHeightSet || _tree.Plans[node].Type == ElementType.Shape)
        {
            return size;
        }

        if (isWidthSet)
        {
            return size * (room.X / size.X);
        }

        return size * (room.Y / size.Y);
    }

    private Vector2 MeasureOver(int node, Vector2 room)
    {
        Vector2 most = Vector2.Zero;
        for (int child = _tree.GetFirst(node); child != ElementTree.None; child = _tree.GetNext(child))
        {
            Vector2 wanted = Measure(child, room);
            most = Vector2.Max(most, wanted);
        }

        return most;
    }

    private void PlaceOver(int node, in LayoutStyle style, Vector2 start, Vector2 room)
    {
        StyleAlignType across = style.ItemsAcross;
        StyleAlignType down = style.ItemsDown;
        for (int child = _tree.GetFirst(node); child != ElementTree.None; child = _tree.GetNext(child))
        {
            PlaceInside(child, start, room, across, down);
        }
    }

    // A row is a line across, axis 0; a column a line down, axis 1. What fills is asked last, with its share of what the others left.
    private Vector2 MeasureLine(int node, in LayoutStyle style, Vector2 room, int axis)
    {
        int other = 1 - axis;
        float gap = style.Gap[axis];
        float used = 0;
        float shares = 0;
        float widest = 0;
        int count = 0;
        for (int child = _tree.GetFirst(node); child != ElementTree.None; child = _tree.GetNext(child))
        {
            ref LayoutStyle its = ref _tree.Styles.Layouts[_tree.StyleOf[child]];
            if (!its.IsVisible)
            {
                Measure(child, room);
                continue;
            }

            if (count > 0)
            {
                used += gap;
            }

            count++;
            float share = GetShare(its, axis);
            if (share > 0)
            {
                shares += share;
                continue;
            }

            Vector2 left = room;
            if (!IsPart(its, axis))
            {
                left[axis] = MathF.Max(room[axis] - used, 0);
            }

            Vector2 wanted = Measure(child, left);
            used += wanted[axis];
            widest = MathF.Max(widest, wanted[other]);
        }

        Vector2 size = default;
        size[axis] = used;
        size[other] = widest;
        if (shares == 0)
        {
            return size;
        }

        float rest = MathF.Max(room[axis] - used, 0);
        float wantedOfOne = 0;
        for (int child = _tree.GetFirst(node); child != ElementTree.None; child = _tree.GetNext(child))
        {
            ref LayoutStyle its = ref _tree.Styles.Layouts[_tree.StyleOf[child]];
            float share = GetShare(its, axis);
            if (!its.IsVisible || share == 0)
            {
                continue;
            }

            Vector2 left = room;
            left[axis] = rest * share / shares;
            Vector2 wanted = Measure(child, left);
            wantedOfOne = MathF.Max(wantedOfOne, wanted[axis] / share);
            size[other] = MathF.Max(size[other], wanted[other]);
        }

        size[axis] += wantedOfOne * shares;
        return size;
    }

    private void PlaceLine(int node, in LayoutStyle style, Vector2 start, Vector2 room, int axis)
    {
        float used = 0;
        float shares = 0;
        int count = 0;
        for (int child = _tree.GetFirst(node); child != ElementTree.None; child = _tree.GetNext(child))
        {
            ref LayoutStyle its = ref _tree.Styles.Layouts[_tree.StyleOf[child]];
            if (!its.IsVisible)
            {
                continue;
            }

            count++;
            float share = GetShare(its, axis);
            shares += share;
            if (share == 0)
            {
                used += _tree.Wanted[child][axis];
            }
        }

        float gap = style.Gap[axis];
        float at = start[axis];
        used += gap * (count - 1);
        float rest = MathF.Max(room[axis] - used, 0);
        if (shares == 0 && count > 0)
        {
            switch (style.Justify)
            {
                case StyleJustifyType.Center:
                    at += rest * 0.5f;
                    break;
                case StyleJustifyType.End:
                    at += rest;
                    break;
                case StyleJustifyType.Between:
                    gap += rest / Math.Max(count - 1, 1);
                    break;
            }
        }

        StyleAlignType across = StyleAlignType.Stretch;
        StyleAlignType down = style.ItemsDown;
        if (axis == 1)
        {
            across = style.ItemsAcross;
            down = StyleAlignType.Stretch;
        }

        for (int child = _tree.GetFirst(node); child != ElementTree.None; child = _tree.GetNext(child))
        {
            ref LayoutStyle its = ref _tree.Styles.Layouts[_tree.StyleOf[child]];
            if (!its.IsVisible)
            {
                continue;
            }

            float share = GetShare(its, axis);
            float length = _tree.Wanted[child][axis];
            if (share > 0)
            {
                length = rest * share / shares;
            }

            Vector2 slot = start;
            Vector2 size = room;
            slot[axis] = at;
            if (!IsPart(its, axis))
            {
                size[axis] = length;
            }

            PlaceInside(child, slot, size, across, down);
            at += length + gap;
        }
    }

    // One after another across, and on below where they no longer fit.
    private Vector2 FlowWrap(int node, in LayoutStyle style, Vector2 start, Vector2 room, bool isPlaced)
    {
        Vector2 at = Vector2.Zero;
        Vector2 size = Vector2.Zero;
        float height = 0;
        int first = _tree.GetFirst(node);
        int last = first;
        for (int child = first; child != ElementTree.None; child = _tree.GetNext(child))
        {
            ref LayoutStyle its = ref _tree.Styles.Layouts[_tree.StyleOf[child]];
            Vector2 wanted = _tree.Wanted[child];
            if (!isPlaced)
            {
                wanted = Measure(child, room);
            }

            if (!its.IsVisible)
            {
                continue;
            }

            if (at.X > 0 && at.X + wanted.X > room.X + Tolerance)
            {
                if (isPlaced)
                {
                    PlaceWrapped(last, child, style, start + new Vector2(0, at.Y), height);
                }

                last = child;
                at.X = 0;
                at.Y += height + style.Gap.Y;
                height = 0;
            }

            size.X = MathF.Max(size.X, at.X + wanted.X);
            height = MathF.Max(height, wanted.Y);
            at.X += wanted.X + style.Gap.X;
        }

        if (isPlaced)
        {
            PlaceWrapped(last, ElementTree.None, style, start + new Vector2(0, at.Y), height);
        }

        size.Y = at.Y + height;
        return size;
    }

    // Those of one line, once it is known how high it is.
    private void PlaceWrapped(int first, int end, in LayoutStyle style, Vector2 start, float height)
    {
        for (int child = first; child != end; child = _tree.GetNext(child))
        {
            if (!_tree.Styles.Layouts[_tree.StyleOf[child]].IsVisible)
            {
                continue;
            }

            float width = _tree.Wanted[child].X;
            PlaceInside(child, start, new Vector2(width, height), StyleAlignType.Stretch, style.ItemsDown);
            start.X += width + style.Gap.X;
        }
    }

    /// <summary>The share of what is left a child asks for along an axis, or 0.</summary>
    private static float GetShare(in LayoutStyle style, int axis)
    {
        StyleSizeType type = style.WidthType;
        float share = style.Width;
        if (axis == 1)
        {
            type = style.HeightType;
            share = style.Height;
        }

        if (type != StyleSizeType.Fill)
        {
            return 0;
        }

        return MathF.Max(share, 0.0001f);
    }

    // Whether its length is a part of the whole room, however much of that others have taken.
    private static bool IsPart(in LayoutStyle style, int axis)
    {
        if (axis == 0)
        {
            return style.WidthType == StyleSizeType.Percent;
        }

        return style.HeightType == StyleSizeType.Percent;
    }

    // A width or height the style says outright; false when the content says it.
    private static bool FindLength(StyleSizeType type, float length, float room, ref float inside)
    {
        if (type == StyleSizeType.Number)
        {
            inside = length;
            return true;
        }

        if (type == StyleSizeType.Percent && float.IsFinite(room))
        {
            inside = room * length;
            return true;
        }

        return false;
    }

    // Where along an axis an element lies in its slot, and how long it is.
    private static float FindPlace(float slot, float room, float wanted, StyleSizeType type, float length, float before, float after, float least, float most, StyleAlignType align, out float size)
    {
        float free = room - before - after;
        size = wanted - before - after;
        switch (type)
        {
            case StyleSizeType.Number:
                size = length;
                break;
            case StyleSizeType.Percent:
                size = room * length;
                break;
            case StyleSizeType.Fill:
                size = free;
                break;
            case StyleSizeType.Auto:
                if (align == StyleAlignType.Auto || align == StyleAlignType.Stretch)
                {
                    size = free;
                }

                break;
        }

        size = MathF.Max(Limit(size, least, most), 0);
        switch (align)
        {
            case StyleAlignType.Center:
                return slot + before + ((free - size) * 0.5f);
            case StyleAlignType.End:
                return slot + before + free - size;
            default:
                return slot + before;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float Limit(float length, float least, float most)
    {
        return MathF.Max(MathF.Min(length, most), least);
    }
}
