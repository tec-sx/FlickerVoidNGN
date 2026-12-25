using System.Globalization;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;

namespace Straylight.Editor.Inspector;

/// <summary>A numeric text field with a separate leading grip, an optional unit and a range track.</summary>
public sealed class DragNumberBox : TextBox
{
    public static readonly StyledProperty<double> ValueProperty =
        AvaloniaProperty.Register<DragNumberBox, double>(nameof(Value), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<double> StepProperty = AvaloniaProperty.Register<DragNumberBox, double>(nameof(Step), 0.05);

    public static readonly StyledProperty<double> MinimumProperty =
        AvaloniaProperty.Register<DragNumberBox, double>(nameof(Minimum), double.NegativeInfinity);

    public static readonly StyledProperty<double> MaximumProperty =
        AvaloniaProperty.Register<DragNumberBox, double>(nameof(Maximum), double.PositiveInfinity);

    public static readonly StyledProperty<IBrush?> AxisBrushProperty = AvaloniaProperty.Register<DragNumberBox, IBrush?>(nameof(AxisBrush));

    public static readonly StyledProperty<string?> AxisProperty = AvaloniaProperty.Register<DragNumberBox, string?>(nameof(Axis));

    public static readonly StyledProperty<string?> UnitProperty = AvaloniaProperty.Register<DragNumberBox, string?>(nameof(Unit));

    /// <summary>How the value is written (<c>0.00</c> for two places always); three places at most by default.</summary>
    public static readonly StyledProperty<string> FormatProperty = AvaloniaProperty.Register<DragNumberBox, string>(nameof(Format), "0.###");

    /// <summary>Raised when a drag starts changing the value, so the window can record the drag as one undo step.</summary>
    public static readonly RoutedEvent<RoutedEventArgs> DragStartedEvent =
        RoutedEvent.Register<DragNumberBox, RoutedEventArgs>("DragStarted", RoutingStrategies.Bubble);

    public static readonly RoutedEvent<RoutedEventArgs> DragCompletedEvent =
        RoutedEvent.Register<DragNumberBox, RoutedEventArgs>("DragCompleted", RoutingStrategies.Bubble);

    public static readonly RoutedEvent<RoutedEventArgs> DragCancelledEvent =
        RoutedEvent.Register<DragNumberBox, RoutedEventArgs>("DragCancelled", RoutingStrategies.Bubble);

    private const double DragThreshold = 3;
    private const double FineFactor = 0.1;
    private const double CoarseFactor = 10;

    private readonly NumberGrip _grip;
    private readonly TextBlock _unit = new TextBlock { Classes = { "unit" }, IsVisible = false };
    private Point? _pressedAt;
    private double _pressedValue;
    private double _dragValue;
    private IPointer? _pointer;
    private bool _dragging;
    private string _shownText = string.Empty;
    private bool _selectOnClick;

    public DragNumberBox()
    {
        Classes.Add("drag");
        _grip = new NumberGrip(this);
        InnerLeftContent = _grip;
        InnerRightContent = _unit;
        TextAlignment = TextAlignment.Right;
        ShowValue();
    }

    public double Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    /// <summary>How much the value changes for each pixel the mouse drags.</summary>
    public double Step
    {
        get => GetValue(StepProperty);
        set => SetValue(StepProperty, value);
    }

    public double Minimum
    {
        get => GetValue(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }

    public double Maximum
    {
        get => GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    public IBrush? AxisBrush
    {
        get => GetValue(AxisBrushProperty);
        set => SetValue(AxisBrushProperty, value);
    }

    /// <summary>The letter of the axis it edits (X, Y, Z), drawn in <see cref="AxisBrush"/> before the number.</summary>
    public string? Axis
    {
        get => GetValue(AxisProperty);
        set => SetValue(AxisProperty, value);
    }

    public string Format
    {
        get => GetValue(FormatProperty);
        set => SetValue(FormatProperty, value);
    }

    public string? Unit
    {
        get { return GetValue(UnitProperty); }
        set { SetValue(UnitProperty, value); }
    }

    internal bool IsScrubbing
    {
        get { return _pressedAt.HasValue; }
    }

    internal bool HasPendingText
    {
        get { return Text != _shownText; }
    }

    protected override Type StyleKeyOverride => typeof(TextBox);

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ShowFill();
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        ShowFill();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TextProperty)
        {
            double number;
            bool invalid = HasPendingText && (!double.TryParse(Text, NumberStyles.Float, CultureInfo.InvariantCulture, out number)
                || !double.IsFinite(number));
            Classes.Set("invalid", invalid);
        }
        else if (change.Property == ValueProperty)
        {
            ShowValue();
            ShowFill();
        }
        else if (change.Property == FormatProperty)
        {
            ShowValue();
        }
        else if (change.Property == AxisBrushProperty || change.Property == AxisProperty)
        {
            _grip.Width = 24 + 7 * Math.Max(0, (Axis?.Length ?? 0) - 1);
            _grip.InvalidateVisual();
        }
        else if (change.Property == UnitProperty)
        {
            _unit.Text = Unit;
            _unit.IsVisible = !string.IsNullOrEmpty(Unit);
        }
        else if (change.Property == MinimumProperty || change.Property == MaximumProperty)
        {
            ShowFill();
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        PointerPoint point = e.GetCurrentPoint(this);
        Point local = e.GetPosition(_grip);
        if (IsReadOnly || !point.Properties.IsLeftButtonPressed || local.X < 0 || local.X >= _grip.Bounds.Width)
        {
            _selectOnClick = !IsFocused && point.Properties.IsLeftButtonPressed;
            base.OnPointerPressed(e);
            return;
        }

        if (IsFocused)
        {
            Commit();
        }

        _pressedAt = e.GetPosition(null);
        _pressedValue = Value;
        _dragValue = double.IsNaN(Value) ? Math.Clamp(0, Minimum, Maximum) : Value;
        _pointer = e.Pointer;
        _dragging = false;
        Focus();
        ShowValue();
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        if (!_pressedAt.HasValue)
        {
            base.OnPointerMoved(e);
            return;
        }

        Point start = _pressedAt.Value;
        Point now = e.GetPosition(null);
        double moved = now.X - start.X;
        if (!_dragging && Math.Abs(moved) < DragThreshold)
        {
            return;
        }

        if (!_dragging)
        {
            _dragging = true;
            Classes.Add("scrubbing");
            RoutedEventArgs started = new RoutedEventArgs(DragStartedEvent);
            RaiseEvent(started);
        }

        double step = Step * GetStepFactor(e.KeyModifiers);
        _pressedAt = now;
        _dragValue += moved * step;
        double next = Math.Clamp(_dragValue, Minimum, Maximum);
        SetCurrentValue(ValueProperty, next);
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        if (_pressedAt is null)
        {
            base.OnPointerReleased(e);
            if (_selectOnClick && string.IsNullOrEmpty(SelectedText))
            {
                SelectAll();
            }

            _selectOnClick = false;
            return;
        }

        EndDrag(false);
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (IsScrubbing)
        {
            if (e.Key == Key.Escape)
            {
                EndDrag(true);
            }

            e.Handled = true;
            return;
        }

        if (e.Key == Key.C && e.KeyModifiers == KeyModifiers.Control && string.IsNullOrEmpty(SelectedText))
        {
            SelectAll();
        }

        switch (e.Key)
        {
            case Key.Enter:
                Commit();
                e.Handled = true;
                return;
            case Key.Escape:
                ShowValue();
                e.Handled = true;
                return;
            case Key.Up:
            case Key.Down:
                if (!IsReadOnly)
                {
                    double amount = Step * GetStepFactor(e.KeyModifiers);
                    if (e.Key == Key.Down)
                    {
                        amount = -amount;
                    }

                    double current;
                    if (!double.TryParse(Text, NumberStyles.Float, CultureInfo.InvariantCulture, out current))
                    {
                        current = double.IsNaN(Value) ? 0 : Value;
                    }

                    double next = Math.Clamp(current + amount, Minimum, Maximum);
                    Text = next.ToString("G", CultureInfo.InvariantCulture);
                    SelectAll();
                    e.Handled = true;
                    return;
                }

                break;
        }

        base.OnKeyDown(e);
    }

    protected override void OnGotFocus(FocusChangedEventArgs e)
    {
        base.OnGotFocus(e);
        if (!IsScrubbing && Text == _shownText && !double.IsNaN(Value))
        {
            _shownText = Value.ToString("G", CultureInfo.InvariantCulture);
            Text = _shownText;
            if (e.NavigationMethod != NavigationMethod.Pointer)
            {
                SelectAll();
            }
        }
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        EndDrag(true);
        base.OnLostFocus(e);
        Commit();
        ShowValue();
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        EndDrag(true);
    }

    private void ShowFill()
    {
        double width = Bounds.Width;
        bool ranged = double.IsFinite(Minimum) && double.IsFinite(Maximum) && Maximum > Minimum;
        if (!ranged || width <= 0 || double.IsNaN(Value))
        {
            ClearValue(BorderBrushProperty);
            return;
        }

        if (!TryFindColor("EditorPropertyEdgeBrush", out Color track) || !TryFindColor("EditorAccentLineBrush", out Color fill))
        {
            return;
        }

        double share = Math.Clamp((Value - Minimum) / (Maximum - Minimum), 0, 1);
        LinearGradientBrush brush = new()
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
        };
        brush.GradientStops.Add(new GradientStop(fill, 0));
        brush.GradientStops.Add(new GradientStop(fill, share));
        brush.GradientStops.Add(new GradientStop(track, share));
        brush.GradientStops.Add(new GradientStop(track, 1));
        BorderBrush = brush;
    }

    private bool TryFindColor(string key, out Color color)
    {
        if (this.TryFindResource(key, out object? found) && found is ISolidColorBrush brush)
        {
            color = brush.Color;
            return true;
        }

        color = default;
        return false;
    }

    private void EndDrag(bool cancel)
    {
        if (_pressedAt is null)
        {
            return;
        }

        _pressedAt = null;
        _pointer?.Capture(null);
        _pointer = null;
        if (!_dragging)
        {
            return;
        }

        _dragging = false;
        Classes.Remove("scrubbing");
        if (cancel && !double.IsNaN(_pressedValue))
        {
            SetCurrentValue(ValueProperty, _pressedValue);
        }

        RoutedEventArgs completed = new RoutedEventArgs(cancel ? DragCancelledEvent : DragCompletedEvent);
        RaiseEvent(completed);
    }

    private static double GetStepFactor(KeyModifiers modifiers)
    {
        if (modifiers.HasFlag(KeyModifiers.Shift))
        {
            return FineFactor;
        }

        if (modifiers.HasFlag(KeyModifiers.Control))
        {
            return CoarseFactor;
        }

        return 1;
    }

    /// <summary>Takes the typed number, or shows the value again when the text isn't one.</summary>
    private void Commit()
    {
        // Leaving a field without typing must not write its rounded display as a new value or key.
        if (IsReadOnly || !HasPendingText)
        {
            return;
        }

        if (double.TryParse(Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double typed) && double.IsFinite(typed))
        {
            double next = Math.Clamp(typed, Minimum, Maximum);
            SetCurrentValue(ValueProperty, next);
        }

        ShowValue();
    }

    private void ShowValue()
    {
        _shownText = double.IsNaN(Value) ? string.Empty : Value.ToString(Format, CultureInfo.InvariantCulture);
        Text = _shownText;
    }
}
