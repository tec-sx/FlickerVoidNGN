using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;

using Straylight.Editor.Core.Setups;
using Straylight.Editor.Core.Setups.Graphs;
using Straylight.Editor.Core.Setups.Motions;
using Straylight.Editor.Core.Setups.Timelines;
using Straylight.Editor.Core.Tags;
using Straylight.Editor.Core.Timelines;
using Straylight.Editor.Music;
using Straylight.Editor.Tags;

namespace Straylight.Editor.Setups;

/// <summary>The setup editor's side column: the buttons and menus of its cards, each handing its row to the view models.</summary>
public partial class SetupSideView : UserControl
{
    private const int TimelinesTab = 3;

    private SetupEditorViewModel? _editor;

    public SetupSideView()
    {
        InitializeComponent();
    }

    private SetupEditorViewModel? Editor => DataContext as SetupEditorViewModel;

    private SetupGraphViewModel? Graph => Editor?.Graph;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_editor is not null)
        {
            _editor.PropertyChanged -= HandleEditorChanged;
            _editor.Timelines.PropertyChanged -= HandleTimelinesChanged;
        }

        _editor = Editor;
        if (_editor is not null)
        {
            _editor.PropertyChanged += HandleEditorChanged;
            _editor.Timelines.PropertyChanged += HandleTimelinesChanged;
            ShowDockFor(_editor);
        }

        FitDock();
    }

    /// <summary>In the Timelines view the dock is as tall as the panel under the stage, so their top lines meet.</summary>
    private void FitDock()
    {
        if (_editor is { IsTimelines: true } editor)
        {
            Dock.Height = editor.Timelines.PanelHeight - 1;
        }
        else
        {
            Dock.Height = double.NaN;
        }
    }

    private void HandleTimelinesChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SetupTimelinesViewModel.PanelHeight))
        {
            FitDock();
        }
    }

    /// <summary>
    /// The dock opens on Nodes as the Pose graph view shows and on Timelines as the Timelines view does, and leaves either for
    /// Parameters as another view shows.
    /// </summary>
    private void HandleEditorChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(SetupEditorViewModel.View) || _editor is not { } editor)
        {
            return;
        }

        FitDock();
        ShowDockFor(editor);
    }

    private void ShowDockFor(SetupEditorViewModel editor)
    {
        if (editor.IsPoseGraph)
        {
            DockTabs.SelectedIndex = 0;
        }
        else if (editor.IsTimelines)
        {
            DockTabs.SelectedIndex = TimelinesTab;
        }
        else if (DockTabs.SelectedIndex is 0 or TimelinesTab)
        {
            DockTabs.SelectedIndex = 1;
        }
    }

    private void HandleCategoryClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: SetupNodeCategoryChip chip } && Graph is { } graph)
        {
            graph.NodeSearch = "";
            graph.Category = chip.Category;
            if (sender is ToggleButton toggle)
            {
                toggle.IsChecked = true;
            }
        }
    }

    private void HandleNodeTypeDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (Graph is { ChosenType: { } chosen } graph)
        {
            graph.AddInView(chosen.Type);
        }
    }

    private void HandlePinPoseClick(object? sender, RoutedEventArgs e)
    {
        if (Graph is { Selected: { } node } graph)
        {
            graph.Watch(node);
        }
    }

    private void HandleDeleteNodeClick(object? sender, RoutedEventArgs e) => Graph?.RemoveSelected();

    private SetupStatesViewModel? States => Editor?.States;

    private SetupMotionMapViewModel? MotionMap => Editor?.MotionMap;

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

    /// <summary>The dock's plus: a parameter on the Parameters tab, the caret in the tag box on the Tags tab, a timeline on the Timelines tab.</summary>
    private void HandleDockAddClick(object? sender, RoutedEventArgs e)
    {
        if (DockTabs.SelectedIndex == TimelinesTab)
        {
            Timelines?.AddTimeline();
            return;
        }

        if (DockTabs.SelectedIndex == 2)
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

    private void HandleDeleteEntryClick(object? sender, RoutedEventArgs e)
    {
        if (MotionMap is { SelectedEntry: { } row } map)
        {
            map.RemoveEntry(row);
        }
    }

    private void HandleRemoveEntryTagClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: string tag })
        {
            MotionMap?.RemoveEntryTag(tag);
        }
    }

    private void HandleNewEntryTagKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && sender is TextBox box)
        {
            MotionMap?.AddEntryTag(box.Text ?? "");
            box.Text = "";
            e.Handled = true;
        }
    }

    /// <summary>A rival picked is selected in the table, as the entry the side column shows.</summary>
    private void HandleCandidateChosen(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is ListBox { SelectedItem: MotionCandidateRow candidate } list && MotionMap is { SelectedEntry: { } row } map)
        {
            list.SelectedItem = null;
            map.Select(row.Motion, candidate.Name);
        }
    }

    private void HandleMapUpClick(object? sender, RoutedEventArgs e) => MoveMap(sender, -1);

    private void HandleMapDownClick(object? sender, RoutedEventArgs e) => MoveMap(sender, 1);

    private void MoveMap(object? sender, int step)
    {
        if (sender is Control { DataContext: MotionMapRow row } && MotionMap is { } map)
        {
            int index = map.Maps.IndexOf(row);
            map.MoveMap(row, index + step);
        }
    }

    private void HandleRemoveMapClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: MotionMapRow row })
        {
            MotionMap?.RemoveMap(row);
        }
    }

    private void HandleAddMapClick(object? sender, RoutedEventArgs e)
    {
        if (MotionMap is { } map)
        {
            map.MapPicker.IsOpen = true;
        }
    }

    private void HandleMapChosen(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is ListBox { SelectedItem: string path } list && MotionMap is { } map)
        {
            list.SelectedItem = null;
            map.MapPicker.Choose(path);
        }
    }

    private SetupTimelinesViewModel? Timelines => Editor?.Timelines;

    private void HandleDeleteClipClick(object? sender, RoutedEventArgs e)
    {
        if (Timelines is { } timelines)
        {
            TimelineEdit.DeleteSelected(timelines.Timeline);
        }
    }

    private void HandleRemoveBindingClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: TimelineBindingRow row })
        {
            Timelines?.RemoveBinding(row);
        }
    }

    private void HandleAddBindingClick(object? sender, RoutedEventArgs e) => Timelines?.AddBinding();

    /// <summary>Gives the Accepts picker the project's tags each time it opens, the chosen binding's kind picked, one at most.</summary>
    private void HandleAcceptsOpening(object? sender, EventArgs e)
    {
        if (sender is not Flyout { Content: TagPickerView picker } || Timelines is not { } timelines)
        {
            return;
        }

        TagCatalog catalog = TagCatalog.Current;
        string accepts = timelines.BindingAccepts;
        if (accepts.Length > 0 && !catalog.Contains(accepts))
        {
            catalog.Add(accepts);
        }

        picker.DataContext = new TagPickerViewModel(catalog, () => PickedAccepts(timelines), picked => timelines.BindingAccepts = picked.Count > 0 ? picked[0] : "", single: true);
    }

    private static IReadOnlyList<string> PickedAccepts(SetupTimelinesViewModel timelines)
    {
        string accepts = timelines.BindingAccepts;
        if (accepts.Length == 0)
        {
            return [];
        }

        return [accepts];
    }

    private void HandleAddStanceClick(object? sender, RoutedEventArgs e) => Timelines?.AddStance();

    private void HandleRemoveStanceClick(object? sender, RoutedEventArgs e) => Timelines?.RemoveStance();

    private void HandleTimelineFolderClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: TimelineFolderRow folder })
        {
            Timelines?.ToggleFolder(folder);
        }
    }

    private void HandleTimelineTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Control { DataContext: TimelineListItem item })
        {
            Timelines?.Open(item.Name);
        }
    }

    private async void HandleRenameTimelineClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { DataContext: TimelineListItem item } || Timelines is not { } timelines || TopLevel.GetTopLevel(this) is not Window window)
        {
            return;
        }

        string? name = await NamePrompt.Ask(window, "Rename timeline", item.Name);
        if (name is not null)
        {
            timelines.Rename(item.Name, name);
        }
    }

    private async void HandleRenameShownTimelineClick(object? sender, RoutedEventArgs e)
    {
        if (Timelines is not { HasTimeline: true } timelines || TopLevel.GetTopLevel(this) is not Window window)
        {
            return;
        }

        string shown = timelines.Chosen;
        string? name = await NamePrompt.Ask(window, "Rename timeline", shown);
        if (name is not null)
        {
            timelines.Rename(shown, name);
        }
    }

    private void HandleDuplicateShownTimelineClick(object? sender, RoutedEventArgs e)
    {
        if (Timelines is { HasTimeline: true } timelines)
        {
            timelines.Duplicate(timelines.Chosen);
        }
    }

    private void HandleDeleteShownTimelineClick(object? sender, RoutedEventArgs e)
    {
        if (Timelines is { HasTimeline: true } timelines)
        {
            timelines.Delete(timelines.Chosen);
        }
    }

    private void HandleSnapToFramesClick(object? sender, RoutedEventArgs e) => Timelines?.SnapToFrames();

    /// <summary>The dock's plus adds on every tab but Nodes, which adds by a double-click on a type.</summary>
    private void HandleDockTabChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (DockAdd is not null && DockTabs is not null)
        {
            DockAdd.IsVisible = DockTabs.SelectedIndex != 0;
        }
    }

    private void HandleDuplicateTimelineClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: TimelineListItem item })
        {
            Timelines?.Duplicate(item.Name);
        }
    }

    private void HandleDeleteTimelineClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: TimelineListItem item })
        {
            Timelines?.Delete(item.Name);
        }
    }
}
