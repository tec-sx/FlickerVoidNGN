using System.Collections.Generic;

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

    // This and all round it when its picker opened.
    private readonly List<Interactive> _route = new List<Interactive>();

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
        _route.Clear();
        Visual? parent = this;
        while (parent is not null)
        {
            Interactive? listener = parent as Interactive;
            if (listener is not null)
            {
                _route.Add(listener);
            }

            parent = parent.GetVisualParent();
        }

        RoutedEventArgs started = new RoutedEventArgs(DragNumberBox.DragStartedEvent);
        RaiseEvent(started);
    }

    // The field may be gone from its panel by now, but the step has to end: the nearest thing round it that is still there tells.
    private void EndPicking(object? sender, EventArgs args)
    {
        for (int i = 0; i < _route.Count; i++)
        {
            if (TopLevel.GetTopLevel(_route[i]) is not null)
            {
                RoutedEventArgs completed = new RoutedEventArgs(DragNumberBox.DragCompletedEvent);
                _route[i].RaiseEvent(completed);
                break;
            }
        }

        _route.Clear();
    }
}
