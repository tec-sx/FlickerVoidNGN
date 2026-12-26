using System;
using System.Globalization;
using System.Numerics;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Elements.Templates;
using Straylight.Framework.Elements.Tree;

namespace Straylight.Framework.Elements.Controls;

/// <summary>
/// Shows a part of what is larger than its room both ways, such as a map, at a scale: dragged it moves, and the wheel scales it about
/// the pointer. The point of the content at the middle and the scale can be the model's, which is told of them as they change.
/// </summary>
internal sealed class PanZoomControl : ActingControl
{
    // What a notch of the wheel scales it by.
    private const float NotchScale = 1.2f;
    private const float LeastScale = 0.01f;

    // The part of the room kept free around what has to be seen.
    private const float RevealedPart = 0.125f;

    private float _zoom = 1;
    private float _least = 0.5f;
    private float _most = 4;

    // The middle of the content until something else is said.
    private Vector2 _center = new Vector2(float.NaN);
    private Vector2 _start;
    private Vector2 _room;
    private Vector2 _content;
    private Vector2 _from;

    public PanZoomControl(ElementControls controls, int node)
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

    public override void Say(ElementAttributeType attribute, in ViewValue value)
    {
        switch (attribute)
        {
            case ElementAttributeType.Zoom:
                _zoom = (float)ReadNumber(value);
                break;
            case ElementAttributeType.LeastZoom:
                _least = (float)ReadNumber(value);
                break;
            case ElementAttributeType.MostZoom:
                _most = (float)ReadNumber(value);
                break;
            case ElementAttributeType.Center:
                _center = ReadPoint(value);
                break;
        }

        Controls.MarkStale(this);
    }

    public override Vector2 Measure(in LayoutStyle style, Vector2 room)
    {
        _content = Vector2.Zero;
        for (int child = Tree.GetFirst(Node); child != ElementTree.None; child = Tree.GetNext(child))
        {
            Vector2 wanted = Controls.Layout.Measure(child, new Vector2(float.PositiveInfinity));
            _content = Vector2.Max(_content, wanted);
        }

        return Vector2.Min(_content, room);
    }

    public override void Place(in LayoutStyle style, Vector2 start, Vector2 room)
    {
        _start = start;
        _room = room;
        for (int child = Tree.GetFirst(Node); child != ElementTree.None; child = Tree.GetNext(child))
        {
            Controls.Layout.PlaceInside(child, start, _content, style.ItemsAcross, style.ItemsDown);
        }

        Controls.MarkStale(this);
    }

    // Holds the scale within its limits and the middle on the content, and tells the model when that is not what it said.
    public override void Fit()
    {
        // Out of sight its content is not measured, so there is nothing yet to hold the middle on; it is placed as it shows.
        if (!Tree.IsVisible(Node))
        {
            return;
        }

        if (float.IsNaN(_center.X + _center.Y))
        {
            _center = _content * 0.5f;
        }

        float zoom = _zoom;
        Vector2 center = _center;
        _zoom = Hold(zoom);
        _center = Vector2.Clamp(center, Vector2.Zero, _content);
        Tree.IsPlaceStale = true;
        Tell(zoom, center);
    }

    public override int FindGroup(int child)
    {
        return Content;
    }

    public override Matrix3x2 FindPlace(int group)
    {
        Vector2 offset = _start + (_room * 0.5f) - ((_center + _start) * _zoom);
        return Matrix3x2.CreateScale(_zoom) * Matrix3x2.CreateTranslation(offset);
    }

    public override bool Press(Vector2 at)
    {
        _from = at;
        return true;
    }

    public override void Drag(Vector2 at)
    {
        Go(_zoom, _center - ((at - _from) / _zoom));
        _from = at;
    }

    public override bool Wheel(Vector2 at, float notches)
    {
        // The point under the pointer stays under it.
        Vector2 aside = at - _start - (_room * 0.5f);
        Vector2 held = _center + (aside / _zoom);
        float zoom = Hold(_zoom * MathF.Pow(NotchScale, notches));
        Go(zoom, held - (aside / zoom));
        return true;
    }

    public override void Reveal(int node, bool isAtOnce)
    {
        // What the focus is on as a page opens nobody went to: the model says what is seen first.
        if (isAtOnce)
        {
            return;
        }

        Vector2 half = _room * (0.5f - RevealedPart) / _zoom;
        Vector2 least = FindPosition(node) - _start;
        Vector2 most = least + Tree.Sizes[node];
        Vector2 center = Vector2.Min(Vector2.Max(_center, most - half), least + half);
        Go(_zoom, center);
    }

    private void Go(float zoom, Vector2 center)
    {
        center = Vector2.Clamp(center, Vector2.Zero, _content);
        float zoomBefore = _zoom;
        Vector2 centerBefore = _center;
        _zoom = zoom;
        _center = center;
        Tree.IsPlaceStale = true;
        Tell(zoomBefore, centerBefore);
    }

    private void Tell(float zoom, Vector2 center)
    {
        PlanNode plan = Tree.Plans[Node];
        ViewValue value = default;
        if (_zoom != zoom && IsBound(plan.Zoom))
        {
            value.Set(_zoom);
            Controls.Calls.Write(Node, plan.Zoom!, value);
        }

        if (_center != center && IsBound(plan.Center))
        {
            value.Set(_center);
            Controls.Calls.Write(Node, plan.Center!, value);
        }
    }

    private float Hold(float zoom)
    {
        float least = MathF.Max(MathF.Min(_least, _most), LeastScale);
        float most = MathF.Max(MathF.Max(_least, _most), least);
        if (!float.IsFinite(zoom))
        {
            zoom = 1;
        }

        return Math.Clamp(zoom, least, most);
    }

    private static Vector2 ReadPoint(in ViewValue value)
    {
        if (value.Type == ViewValueType.Point)
        {
            return new Vector2((float)value.Number, value.Second);
        }

        // The file's own words, such as 200 100.
        Vector2 point = new Vector2(float.NaN);
        string? words = value.Object as string;
        int space = -1;
        if (words != null)
        {
            space = words.IndexOf(' ');
        }

        if (space > 0)
        {
            float.TryParse(words.AsSpan(0, space), NumberStyles.Float, CultureInfo.InvariantCulture, out point.X);
            float.TryParse(words.AsSpan(space + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out point.Y);
        }

        return point;
    }
}
