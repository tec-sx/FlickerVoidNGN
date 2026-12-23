using System;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;

using Straylight.Editor.Controls.Timelines;

namespace Straylight.Editor.Inspector;

/// <summary>
/// A drawing in a card whose corners are taken and dragged: the values it shows change as they go, and a drag is one step to undo, as
/// a number field's. A drawing that is one has its handles in an order of its own, from 0.
/// </summary>
public abstract class HandleDiagram : Control
{
    private const double Reach = 9;
    private const double HandleRadius = 3.5;

    private int _hovered = -1;
    private int _dragged = -1;

    /// <summary>How many handles there are now, and where each is.</summary>
    protected abstract int HandleCount { get; }

    protected abstract Point GetHandle(int index);

    /// <summary>The handle was taken; what a drag starts from is kept here.</summary>
    protected virtual void Take(int index)
    {
    }

    protected abstract void DragTo(int index, Point point);

    protected bool IsDragging
    {
        get { return _dragged >= 0; }
    }

    private bool IsLit(int index)
    {
        return index == _hovered || index == _dragged;
    }

    protected void DrawHandles(DrawingContext context, Color line, Color fill)
    {
        for (int i = 0; i < HandleCount; i++)
        {
            Color inside = fill;
            double radius = HandleRadius;
            if (IsLit(i))
            {
                inside = line;
                radius++;
            }

            context.DrawEllipse(TimelineDrawing.Brush(inside), TimelineDrawing.Pen(line, 1.5), GetHandle(i), radius, radius);
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        int index = Find(e.GetPosition(this));
        if (index < 0 || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        Take(index);
        _dragged = index;
        e.Pointer.Capture(this);
        e.Handled = true;
        RaiseEvent(new RoutedEventArgs(DragNumberBox.DragStartedEvent));
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        Point point = e.GetPosition(this);
        if (_dragged >= 0)
        {
            DragTo(_dragged, point);
            InvalidateVisual();
            return;
        }

        int hovered = Find(point);
        if (hovered != _hovered)
        {
            _hovered = hovered;
            Cursor = hovered < 0 ? null : new Cursor(StandardCursorType.Hand);
            InvalidateVisual();
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        EndDrag(DragNumberBox.DragCompletedEvent);
        e.Pointer.Capture(null);
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        EndDrag(DragNumberBox.DragCancelledEvent);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        _hovered = -1;
        InvalidateVisual();
    }

    private void EndDrag(RoutedEvent<RoutedEventArgs> how)
    {
        if (_dragged < 0)
        {
            return;
        }

        _dragged = -1;
        RaiseEvent(new RoutedEventArgs(how));
        InvalidateVisual();
    }

    private int Find(Point point)
    {
        int found = -1;
        double nearest = Reach;
        for (int i = 0; i < HandleCount; i++)
        {
            Point handle = GetHandle(i);
            double distance = Math.Sqrt(((handle.X - point.X) * (handle.X - point.X)) + ((handle.Y - point.Y) * (handle.Y - point.Y)));
            if (distance < nearest)
            {
                nearest = distance;
                found = i;
            }
        }

        return found;
    }
}
