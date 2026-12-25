using System;

using Avalonia.Controls;
using Avalonia.Input;

using Straylight.Editor.Core.Inspector;

namespace Straylight.Editor.Inspector;

/// <summary>An entity field's picker: the searchable list of the scene's entities and the eyedropper.</summary>
public sealed partial class EntityPickerView : UserControl
{
    public EntityPickerView()
    {
        InitializeComponent();
    }

    private void HandlePopupOpened(object? sender, EventArgs e)
    {
        Search.Focus();
    }

    private void HandleRowChosen(object? sender, SelectionChangedEventArgs e)
    {
        EntityChoice? choice = Rows.SelectedItem as EntityChoice;
        EntityFieldViewModel? field = DataContext as EntityFieldViewModel;
        if (choice is null || field is null)
        {
            return;
        }

        Rows.SelectedItem = null;
        field.Choose(choice);
    }

    /// <summary>Enter takes the first match, as in the searchable menus.</summary>
    private void HandleSearchKeyDown(object? sender, KeyEventArgs e)
    {
        EntityFieldViewModel? field = DataContext as EntityFieldViewModel;
        if (e.Key != Key.Enter || field is null || field.Matches.Count == 0)
        {
            return;
        }

        EntityChoice first = field.Matches[0];
        field.Choose(first);
        e.Handled = true;
    }
}
