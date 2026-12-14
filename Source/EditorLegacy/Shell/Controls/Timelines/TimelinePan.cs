using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

using FlickerVoid.EditorLegacy.Core.Timelines;

namespace FlickerVoid.EditorLegacy.Controls.Timelines;

/// <summary>
/// A drag with the middle button over a timeline: the time follows the pointer sideways, and the scroller around the control, when
/// there is one, follows it up and down. It reads the pointer against the window, so the scrolling it does never moves it.
/// </summary>
public sealed class TimelinePan
{
    private readonly ScrollViewer? _scroller;
    private Point _last;

    private TimelinePan(Point at, ScrollViewer? scroller)
    {
        _last = at;
        _scroller = scroller;
    }

    /// <summary>Starts a pan for a press of the middle button on a control, or returns null for any other press.</summary>
    public static TimelinePan? Press(Control control, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(control).Properties.IsMiddleButtonPressed)
        {
            return null;
        }

        Point at = e.GetPosition(null);
        ScrollViewer? scroller = control.FindAncestorOfType<ScrollViewer>();
        e.Pointer.Capture(control);
        e.Handled = true;
        return new TimelinePan(at, scroller);
    }

    public void Move(TimelineViewModel timeline, PointerEventArgs e)
    {
        Point at = e.GetPosition(null);
        Vector moved = at - _last;
        _last = at;
        timeline.Range.Pan(moved.X);
        if (_scroller is { } scroller)
        {
            scroller.Offset = new Vector(scroller.Offset.X, scroller.Offset.Y - moved.Y);
        }
    }
}
