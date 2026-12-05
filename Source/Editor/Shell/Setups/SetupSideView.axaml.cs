using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

using FlickerVoid.Editor.Core.Setups;

namespace FlickerVoid.Editor.Setups;

/// <summary>The setup editor's side column: the buttons and menus of its cards, each handing its row to the view models.</summary>
public partial class SetupSideView : UserControl
{
    public SetupSideView()
    {
        InitializeComponent();
    }

    private SetupEditorViewModel? Editor => DataContext as SetupEditorViewModel;

    private SetupStatesViewModel? States => Editor?.States;

    private void HandleStartHereClick(object? sender, RoutedEventArgs e)
    {
        if (States is { SelectedState: { } state } states)
        {
            states.SetEntry(state);
        }
    }

    private void HandleDeleteStateClick(object? sender, RoutedEventArgs e)
    {
        if (States is { SelectedState: { } state } states)
        {
            states.Remove(state);
        }
    }

    /// <summary>A variation picked opens it in the motion map, where its tags and file are edited.</summary>
    private void HandleVariationChosen(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is ListBox { SelectedItem: SetupStateRow row } list && Editor is { } editor)
        {
            list.SelectedItem = null;
            editor.ShowVariation(row.Name);
        }
    }

    private void HandleAddVariationClick(object? sender, RoutedEventArgs e)
    {
        Editor?.AddVariation();
    }

    private void HandleTransitionChosen(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is ListBox { SelectedItem: SetupTransitionRow row } && States is { } states && states.SelectedTransition != row)
        {
            states.SelectTransition(row);
        }
    }

    private void HandleDeleteTransitionClick(object? sender, RoutedEventArgs e)
    {
        if (States is { SelectedTransition: { } row } states)
        {
            states.Remove(row.Transition);
        }
    }

    private void HandleRemoveConditionClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: SetupConditionRow condition })
        {
            States?.RemoveCondition(condition);
        }
    }

    private void HandleAddConditionClick(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: SetupConditionKind kind })
        {
            States?.AddCondition(kind);
        }
    }

    private void HandleRemoveScopeClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: string scope })
        {
            Editor?.RemoveScope(scope);
        }
    }

    private void HandleNewScopeKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && sender is TextBox { Text: { } text } box)
        {
            Editor?.AddScope(text);
            box.Text = "";
            e.Handled = true;
        }
    }

    private void HandleAddMachineClick(object? sender, RoutedEventArgs e) => States?.AddMachine();

    private void HandleDeleteMachineClick(object? sender, RoutedEventArgs e) => States?.RemoveMachine();

    /// <summary>The dock's plus: a parameter on the Parameters tab, the caret in the tag box on the Tags tab.</summary>
    private void HandleDockAddClick(object? sender, RoutedEventArgs e)
    {
        if (DockTabs.SelectedIndex == 1)
        {
            NewTag.Focus();
            return;
        }

        Editor?.Parameters.Add();
    }

    private void HandleAddParameterClick(object? sender, RoutedEventArgs e) => Editor?.Parameters.Add();

    private void HandleFreeClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: SetupParameterRow row })
        {
            Editor?.Parameters.Free(row);
        }
    }

    private void HandleDeleteParameterClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: SetupParameterRow row })
        {
            Editor?.Parameters.Remove(row);
        }
    }

    private void HandleRemoveTagClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: string tag })
        {
            Editor?.Parameters.RemoveTag(tag);
        }
    }

    private void HandleNewTagKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && sender is TextBox { Text: { } text } box)
        {
            Editor?.Parameters.AddTag(text);
            box.Text = "";
            e.Handled = true;
        }
    }
}
