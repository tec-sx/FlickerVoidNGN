using System;
using System.Numerics;
using Straylight.Framework.Elements.Input;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Elements.Templates;
using Straylight.Framework.Elements.Tree;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Elements.Controls;

/// <summary>
/// A value between two others. Its fill and its thumb show it, and the keys, a press along its track and its less and more change it;
/// a switch is one whose steps are all there is between the two.
/// </summary>
internal sealed class SliderControl : ActingControl
{
    // Held on less or more, it goes on after a while, and how fast.
    private const float HoldSeconds = 0.4f;
    private const float RepeatSeconds = 0.08f;

    // The steps from end to end for the keys where the file says none.
    private const int KeySteps = 20;

    private double _value;
    private double _least;
    private double _most = 1;
    private double _step;

    // How far the thumb can go, and where along it the pointer took it.
    private float _run;
    private float _thumbAt;
    private float _grab;
    private bool _isDragged;
    private int _held;
    private float _wait;

    public SliderControl(ElementControls controls, int node)
        : base(controls, node)
    {
        controls.MarkStale(this);
    }

    public override void Say(ElementAttributeType attribute, in ViewValue value)
    {
        double number = ReadNumber(value);
        switch (attribute)
        {
            case ElementAttributeType.Value:
                _value = number;
                break;
            case ElementAttributeType.Least:
                _least = number;
                break;
            case ElementAttributeType.Most:
                _most = number;
                break;
            case ElementAttributeType.Step:
                _step = number;
                break;
        }

        Controls.MarkStale(this);
    }

    public override void Place(in LayoutStyle style, Vector2 start, Vector2 room)
    {
        base.Place(style, start, room);
        Controls.MarkStale(this);
    }

    public override void Fit()
    {
        int track = GetTrack();
        ref PaintSides padding = ref GetStyle(track).Padding;
        Vector2 room = GetInside(Tree.Sizes[track], padding);
        float part = GetPart();
        int thumb = FindPart(ElementPartType.Thumb);
        float thumbWidth = 0;
        if (thumb != ElementTree.None)
        {
            thumbWidth = Tree.Sizes[thumb].X;
        }

        _run = MathF.Max(room.X - thumbWidth, 0);
        _thumbAt = padding.Left + (part * _run);
        int fill = FindPart(ElementPartType.Fill);
        if (fill != ElementTree.None)
        {
            Vector2 size = new Vector2((part * _run) + (thumbWidth * 0.5f), Tree.Sizes[fill].Y);
            Controls.Layout.Place(fill, new Vector2(padding.Left, Tree.Positions[fill].Y), size);
            Tree.IsPaintStale = true;
        }

        SetOff(FindPart(ElementPartType.Less), _value <= _least);
        SetOff(FindPart(ElementPartType.More), _value >= _most);
        Tree.IsPlaceStale = true;
    }

    public override Matrix3x2 FindPlace(int group)
    {
        int thumb = FindPart(ElementPartType.Thumb);
        return Matrix3x2.CreateTranslation(_thumbAt - Tree.Positions[thumb].X, 0);
    }

    public override bool Press(Vector2 at)
    {
        int less = FindPart(ElementPartType.Less);
        int more = FindPart(ElementPartType.More);
        if (IsOn(less, at))
        {
            Hold(-1);
        }
        else if (IsOn(more, at))
        {
            Hold(1);
        }
        else if (HasTrack() && IsOn(GetTrack(), at))
        {
            _isDragged = true;
            _grab = 0;
            int thumb = FindPart(ElementPartType.Thumb);
            if (thumb != ElementTree.None)
            {
                // Taken by the thumb it stays under the pointer where it was taken; elsewhere its middle comes there.
                float width = Tree.Sizes[thumb].X;
                float from = at.X - FindTrackStart() - (GetPart() * _run);
                _grab = width * 0.5f;
                if (from >= 0 && from < width)
                {
                    _grab = from;
                }
            }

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

        float part = Math.Clamp((at.X - FindTrackStart() - _grab) / _run, 0, 1);
        Change(_least + ((_most - _least) * part));
    }

    public override void LetGo()
    {
        _isDragged = false;
        _held = 0;
    }

    public override bool Advance(float seconds)
    {
        if (_held == 0)
        {
            return false;
        }

        _wait -= seconds;
        if (_wait <= 0)
        {
            _wait = RepeatSeconds;
            StepBy(_held);
        }

        return true;
    }

    public override bool Step(FocusDirectionType direction)
    {
        switch (direction)
        {
            case FocusDirectionType.Left:
                StepBy(-1);
                return true;
            case FocusDirectionType.Right:
                StepBy(1);
                return true;
            default:
                return false;
        }
    }

    // One with neither is stepped only, as a choice between names is.
    private bool HasTrack()
    {
        return FindPart(ElementPartType.Track) != ElementTree.None || FindPart(ElementPartType.Thumb) != ElementTree.None || FindPart(ElementPartType.Fill) != ElementTree.None;
    }

    private int GetTrack()
    {
        int track = FindPart(ElementPartType.Track);
        if (track == ElementTree.None)
        {
            return Node;
        }

        return track;
    }

    private float FindTrackStart()
    {
        int track = GetTrack();
        return FindPosition(track).X + GetStyle(track).Padding.Left;
    }

    // How far the value is from the least to the most.
    private float GetPart()
    {
        if (_most <= _least)
        {
            return 0;
        }

        return (float)Math.Clamp((_value - _least) / (_most - _least), 0, 1);
    }

    private void Hold(int way)
    {
        _held = way;
        _wait = HoldSeconds;
        Controls.Move(this);
        StepBy(way);
    }

    private void StepBy(int count)
    {
        double step = _step;
        if (step <= 0)
        {
            step = (_most - _least) / KeySteps;
        }

        Change(_value + (step * count));
    }

    private void Change(double to)
    {
        if (_step > 0)
        {
            to = _least + (Math.Round((to - _least) / _step) * _step);
        }

        to = Math.Max(Math.Min(to, _most), _least);
        if (to == _value)
        {
            return;
        }

        PlanBinding? binding = Tree.Plans[Node].Value;
        if (IsBound(binding))
        {
            ViewValue value = default;
            value.Set(to);
            Controls.Calls.Write(Node, binding!, value);
            return;
        }

        _value = to;
        Controls.MarkStale(this);
    }

    private void SetOff(int part, bool isOff)
    {
        if (part == ElementTree.None || isOff == ((Tree.Flags[part] & ElementFlags.Off) != 0))
        {
            return;
        }

        Tree.Flags[part] ^= ElementFlags.Off;
        Controls.Styler.RefreshEnabled(part);
    }
}
