using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Straylight.Editor.Inspector;

/// <summary>The only draggable part of a number field; a named axis or a six-dot scalar grip.</summary>
internal sealed class NumberGrip : Control
{
    private readonly DragNumberBox _box;

    public NumberGrip(DragNumberBox box)
    {
        _box = box;
        MinWidth = 24;
        MinHeight = 21;
        Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.SizeWestEast);
        ToolTip.SetTip(this, "Drag horizontally. Shift: fine. Ctrl: coarse. Esc: cancel.");
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsPointerOverProperty)
        {
            InvalidateVisual();
        }
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        IBrush? brush = _box.AxisBrush;
        if (brush is null)
        {
            string key = "EditorValueBrush";
            switch (_box.Axis)
            {
                case "X":
                    key = "EditorAxisXBrush";
                    break;
                case "Y":
                    key = "EditorAxisYBrush";
                    break;
                case "Z":
                    key = "EditorAxisZBrush";
                    break;
            }

            brush = this.FindResource(key) as IBrush ?? _box.Foreground;
        }

        if (brush is null)
        {
            return;
        }

        double height = Bounds.Height;
        using (context.PushOpacity(IsPointerOver ? 0.21 : 0.08))
        {
            context.FillRectangle(brush, new Rect(Bounds.Size));
        }

        context.FillRectangle(brush, new Rect(2, 3, 3, Math.Max(0, height - 6)), 1.5f);
        if (string.IsNullOrEmpty(_box.Axis))
        {
            for (int row = -1; row <= 1; row++)
            {
                double y = height / 2 + row * 4;
                context.DrawEllipse(brush, null, new Point(12, y), 1.1, 1.1);
                context.DrawEllipse(brush, null, new Point(16, y), 1.1, 1.1);
            }
        }
        else
        {
            Typeface face = new Typeface(_box.FontFamily, FontStyle.Normal, FontWeight.Bold);
            FormattedText text = new FormattedText(_box.Axis, System.Globalization.CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight, face, 12, brush);
            Point start = new Point((Bounds.Width + 4 - text.Width) / 2, (height - text.Height) / 2);
            context.DrawText(text, start);
        }
    }
}
