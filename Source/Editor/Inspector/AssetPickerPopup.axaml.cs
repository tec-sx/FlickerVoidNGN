using System;

using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;

using Straylight.Editor.Core.Inspector;

namespace Straylight.Editor.Inspector;

/// <summary>The list an asset picker opens under the button that is its placement target, a field's or a palette's.</summary>
public sealed partial class AssetPickerPopup : Popup
{
    public AssetPickerPopup()
    {
        InitializeComponent();
    }

    private void HandleOpened(object? sender, EventArgs e)
    {
        Search.Focus();
    }

    private void HandleRowChosen(object? sender, SelectionChangedEventArgs e)
    {
        if (Rows.SelectedItem is not string path || DataContext is not AssetPickerViewModel picker)
        {
            return;
        }

        Rows.SelectedItem = null;
        picker.Choose(path);
    }

    /// <summary>Enter takes the first match, as in the searchable menus.</summary>
    private void HandleSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || DataContext is not AssetPickerViewModel { Matches.Count: > 0 } picker)
        {
            return;
        }

        string first = picker.Matches[0];
        picker.Choose(first);
        e.Handled = true;
    }
}
