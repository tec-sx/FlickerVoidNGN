using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;

using FlickerVoid.EditorLegacy.Core.Setups.Motions;

namespace FlickerVoid.EditorLegacy.Setups;

/// <summary>The setup editor's Motion map view: a press selects an entry or folds a motion, a menu deletes an entry, the last row adds a motion.</summary>
public sealed partial class SetupMotionMapView : UserControl
{
    public SetupMotionMapView()
    {
        InitializeComponent();
    }

    private SetupMotionMapViewModel? Map => DataContext as SetupMotionMapViewModel;

    private void HandleEntryPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Control { DataContext: MotionEntryRow row } && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            Map?.SelectEntry(row);
        }
    }

    private void HandleMotionPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Control { DataContext: MotionGroupRow group })
        {
            group.IsExpanded = !group.IsExpanded;
            e.Handled = true;
        }
    }

    private void HandleDeleteEntryClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: MotionEntryRow row })
        {
            Map?.RemoveEntry(row);
        }
    }

    private void HandleNewMotionKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || sender is not TextBox box)
        {
            return;
        }

        Map?.AddMotion(box.Text ?? "");
        box.Text = "";
        if (box.FindLogicalAncestorOfType<Popup>() is { } popup)
        {
            popup.IsOpen = false;
        }

        e.Handled = true;
    }
}
