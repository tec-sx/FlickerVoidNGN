using System;
using System.Numerics;
using Straylight.Framework.Elements.Input;
using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Elements.Templates;
using Straylight.Framework.Elements.Tree;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Elements.Controls;

/// <summary>
/// Shows a part of what is higher than its room. The wheel, its bar and the focus move it; its bar takes room beside the content only
/// while not all of that fits.
/// </summary>
internal sealed class ScrollControl : ActingControl
{
    // How far a notch of the wheel goes, or a step of the keys.
    private const float NotchLength = 120;

    // The part of the room that is kept free around what has to be seen, so what comes next shows too.
    private const float RevealedPart = 0.125f;
    private const float Tolerance = 0.01f;

    private Glide _offset;
    private Vector2 _start;
    private Vector2 _room;
    private Vector2 _content;
    private float _most;
    private bool _hasBar;

    // Where the thumb begins and how far it can go, and where along it the pointer took it.
    private float _runStart;
    private float _run;
    private float _grab;
    private bool _isDragged;

    public ScrollControl(ElementControls controls, int node)
        : base(controls, node)
    {
    }

    public override bool IsCut
    {
        get
        {
            return true;
        }
    }

    public override Vector2 Measure(in LayoutStyle style, Vector2 room)
    {
        float width = FitContent(room);
        Vector2 wanted = _content;
        if (width < room.X)
        {
            wanted.X += room.X - width;
        }

        wanted.Y = MathF.Min(wanted.Y, room.Y);
        return wanted;
    }

    public override void Place(in LayoutStyle style, Vector2 start, Vector2 room)
    {
        float width = FitContent(room);
        _start = start;
        _room = new Vector2(width, room.Y);
        int bar = FindPart(ElementPartType.Bar);
        for (int child = Tree.GetFirst(Node); child != ElementTree.None; child = Tree.GetNext(child))
        {
            if (child == bar)
            {
                Vector2 beside = new Vector2(start.X + width, start.Y);
                Controls.Layout.PlaceInside(child, beside, new Vector2(room.X - width, room.Y), StyleAlignType.Stretch, StyleAlignType.Stretch);
                continue;
            }

            Vector2 slot = new Vector2(width, MathF.Max(room.Y, Tree.Wanted[child].Y));
            Controls.Layout.PlaceInside(child, start, slot, style.ItemsAcross, style.ItemsDown);
        }

        Controls.MarkStale(this);
    }

    public override void Fit()
    {
        _most = MathF.Max(_content.Y - _room.Y, 0);
        if (_offset.To > _most)
        {
            _offset.Set(_most);
        }

        Tree.IsPlaceStale = true;
        int bar = FindPart(ElementPartType.Bar);
        int thumb = FindPart(ElementPartType.Thumb);
        if (!_hasBar || thumb == ElementTree.None)
        {
            return;
        }

        ref PaintSides padding = ref GetStyle(bar).Padding;
        float run = GetInside(Tree.Sizes[bar], padding).Y;
        float length = MathF.Max(run * _room.Y / _content.Y, GetStyle(thumb).MinHeight);
        length = MathF.Min(length, run);
        _run = run - length;
        _runStart = FindPosition(bar).Y + padding.Top;
        Controls.Layout.Place(thumb, new Vector2(Tree.Positions[thumb].X, padding.Top), new Vector2(Tree.Sizes[thumb].X, length));
        Tree.IsPaintStale = true;
    }

    public override bool Advance(float seconds)
    {
        _offset.Advance(seconds);
        Tree.IsPlaceStale = true;
        return _offset.IsMoving;
    }

    public override int FindGroup(int child)
    {
        if (child != FindPart(ElementPartType.Bar))
        {
            return Content;
        }

        if (_hasBar)
        {
            return InPlace;
        }

        return NotShown;
    }

    public override Matrix3x2 FindPlace(int group)
    {
        if (group == Content)
        {
            return Matrix3x2.CreateTranslation(0, -_offset.Now);
        }

        return Matrix3x2.CreateTranslation(0, GetThumbOffset());
    }

    public override bool Press(Vector2 at)
    {
        int bar = FindPart(ElementPartType.Bar);
        if (!_hasBar || !IsOn(bar, at))
        {
            return false;
        }

        // Taken by the thumb it stays under the pointer where it was taken; elsewhere its middle comes there.
        int thumb = FindPart(ElementPartType.Thumb);
        if (thumb != ElementTree.None)
        {
            float length = Tree.Sizes[thumb].Y;
            float from = at.Y - _runStart - GetThumbOffset();
            _grab = length * 0.5f;
            if (from >= 0 && from < length)
            {
                _grab = from;
            }

            _isDragged = true;
            Drag(at);
        }

        return true;
    }

    public override void Drag(Vector2 at)
    {
        if (!_isDragged || _run <= 0)
        {
            return;
        }

        float part = Math.Clamp((at.Y - _runStart - _grab) / _run, 0, 1);
        _offset.Set(part * _most);
        Tree.IsPlaceStale = true;
    }

    public override void LetGo()
    {
        _isDragged = false;
    }

    public override bool Wheel(Vector2 at, float notches)
    {
        return Go(_offset.To - (notches * NotchLength), false);
    }

    public override bool Step(FocusDirectionType direction)
    {
        switch (direction)
        {
            case FocusDirectionType.Up:
                return Go(_offset.To - NotchLength, false);
            case FocusDirectionType.Down:
                return Go(_offset.To + NotchLength, false);
            default:
                return false;
        }
    }

    public override void Reveal(int node, bool isAtOnce)
    {
        if (_hasBar && Tree.IsInside(node, FindPart(ElementPartType.Bar)))
        {
            return;
        }

        float free = _room.Y * RevealedPart;
        float top = FindPosition(node).Y - _start.Y - free;
        float bottom = top + Tree.Sizes[node].Y + (2 * free);
        if (top < _offset.To || bottom - top > _room.Y)
        {
            Go(top, isAtOnce);
        }
        else if (bottom > _offset.To + _room.Y)
        {
            Go(bottom - _room.Y, isAtOnce);
        }
    }

    // False when it is there already, or as far as it goes that way.
    private bool Go(float offset, bool isAtOnce)
    {
        offset = Math.Clamp(offset, 0, _most);
        if (offset == _offset.To)
        {
            return false;
        }

        if (isAtOnce)
        {
            _offset.Set(offset);
        }
        else
        {
            _offset.Begin(offset, GetLook());
        }

        if (_offset.IsMoving)
        {
            Controls.Move(this);
        }

        Tree.IsPlaceStale = true;
        return true;
    }

    private float GetThumbOffset()
    {
        if (_most <= 0)
        {
            return 0;
        }

        return _run * _offset.Now / _most;
    }

    // Measures the content in what the bar leaves of the width, and returns that. What the bar was last is most often what it is, and
    // asking for both widths would measure all twice.
    private float FitContent(Vector2 room)
    {
        float width = room.X;
        int bar = FindPart(ElementPartType.Bar);
        if (bar != ElementTree.None)
        {
            Vector2 wanted = Controls.Layout.Measure(bar, room);
            width = MathF.Max(room.X - wanted.X, 0);
        }

        if (_hasBar)
        {
            _content = MeasureContent(width, bar);
            if (_content.Y > room.Y + Tolerance)
            {
                return width;
            }
        }

        _content = MeasureContent(room.X, bar);
        _hasBar = bar != ElementTree.None && _content.Y > room.Y + Tolerance;
        if (!_hasBar || width == room.X)
        {
            return room.X;
        }

        _content = MeasureContent(width, bar);
        return width;
    }

    private Vector2 MeasureContent(float width, int bar)
    {
        Vector2 most = Vector2.Zero;
        for (int child = Tree.GetFirst(Node); child != ElementTree.None; child = Tree.GetNext(child))
        {
            if (child != bar)
            {
                Vector2 wanted = Controls.Layout.Measure(child, new Vector2(width, float.PositiveInfinity));
                most = Vector2.Max(most, wanted);
            }
        }

        return most;
    }
}
