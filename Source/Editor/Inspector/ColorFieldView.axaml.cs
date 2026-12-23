using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Straylight.Editor.Inspector;

/// <summary>Expands a display swatch to edit linear channels without going through the byte picker.</summary>
public sealed partial class ColorFieldView : UserControl
{
    public static readonly StyledProperty<bool> IsExpandedProperty = AvaloniaProperty.Register<ColorFieldView, bool>(
        nameof(IsExpanded), defaultBindingMode: BindingMode.TwoWay);
    public static readonly StyledProperty<bool> ShowHexProperty = AvaloniaProperty.Register<ColorFieldView, bool>(nameof(ShowHex));

    public ColorFieldView()
    {
        InitializeComponent();
        Picker.TemplateApplied += FollowPicker;
    }

    public bool IsExpanded
    {
        get { return GetValue(IsExpandedProperty); }
        set { SetValue(IsExpandedProperty, value); }
    }

    public bool ShowHex
    {
        get { return GetValue(ShowHexProperty); }
        set { SetValue(ShowHexProperty, value); }
    }

    private void FollowPicker(object? sender, TemplateAppliedEventArgs args)
    {
        DropDownButton? button = Picker.FindDescendantOfType<DropDownButton>();
        if (button is not null && button.Flyout is not null)
        {
            button.Flyout.Opened += StartPicking;
            button.Flyout.Closed += EndPicking;
        }
    }

    // All that is tried while the picker is open is one undo step, as a dragged number is.
    private void StartPicking(object? sender, EventArgs args)
    {
        RoutedEventArgs started = new RoutedEventArgs(DragNumberBox.DragStartedEvent);
        RaiseEvent(started);
    }

    private void EndPicking(object? sender, EventArgs args)
    {
        RoutedEventArgs completed = new RoutedEventArgs(DragNumberBox.DragCompletedEvent);
        RaiseEvent(completed);
    }
}
