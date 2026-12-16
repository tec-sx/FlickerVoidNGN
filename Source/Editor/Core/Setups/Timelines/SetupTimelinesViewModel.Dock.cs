using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Framework.Gameplay.Animation.Timelines;

using TimelineLane = Straylight.Framework.Gameplay.Animation.Timelines.TimelineLane;

namespace Straylight.Editor.Core.Setups.Timelines;

/// <summary>The Timelines dock: every timeline of the setup in folders by the first part of its name, and its menu.</summary>
public sealed partial class SetupTimelinesViewModel
{
    /// <summary>The folders of the dock, with the timelines matching the filter.</summary>
    public ObservableCollection<TimelineFolderRow> Folders { get; } = [];

    /// <summary>The dock's filter: timelines whose names hold it.</summary>
    [ObservableProperty]
    public partial string Filter { get; set; } = "";

    /// <summary>Opens a folder of the dock, or closes it.</summary>
    public void ToggleFolder(TimelineFolderRow folder)
    {
        folder.IsExpanded = !folder.IsExpanded;
        if (folder.IsExpanded)
        {
            _closedFolders.Remove(folder.Name);
        }
        else
        {
            _closedFolders.Add(folder.Name);
        }
    }

    /// <summary>Adds a timeline with a player named after the setup's file (<c>Fox</c>) and a lane playing into its first scope, and opens it.</summary>
    public void AddTimeline()
    {
        string name = MakeName("Timeline", _setup.Timelines.Keys.ToHashSet(StringComparer.Ordinal));
        string player = System.IO.Path.GetFileNameWithoutExtension(_path);
        if (player.Length == 0)
        {
            player = "Player";
        }

        TimelineFile timeline = new();
        timeline.Bindings.Add(new TimelineBinding { Name = player, Source = TimelineBindingSource.Player });
        timeline.Lanes.Add(new TimelineLane { Binding = player, Kind = TimelineLaneKind.Play, Scope = _setup.Scopes.FirstOrDefault() ?? "" });
        _setup.Timelines[name] = timeline;
        OnPropertyChanged(nameof(Names));
        Open(name);
        Edited();
    }

    /// <summary>Renames a timeline, unless the new name is empty or taken; true when it did.</summary>
    public bool Rename(string name, string newName)
    {
        string trimmed = newName.Trim();
        if (trimmed.Length == 0 || _setup.Timelines.ContainsKey(trimmed) || !_setup.Timelines.Remove(name, out TimelineFile? timeline))
        {
            return false;
        }

        _setup.Timelines[trimmed] = timeline;
        foreach (TimelineTab tab in Tabs.Where(tab => tab.Name == name))
        {
            tab.Name = trimmed;
        }

        if (Chosen == name)
        {
            Chosen = trimmed;
            OnPropertyChanged(nameof(PickedTimeline));
        }

        OnPropertyChanged(nameof(Names));
        Edited();
        return true;
    }

    /// <summary>Adds a copy of a timeline under the next free name after its own (<c>Use.Door 2</c>), and opens it.</summary>
    public void Duplicate(string name)
    {
        if (!_setup.Timelines.TryGetValue(name, out TimelineFile? timeline))
        {
            return;
        }

        string copyName = MakeName(name, _setup.Timelines.Keys.ToHashSet(StringComparer.Ordinal));
        _setup.Timelines[copyName] = Copy(timeline);
        OnPropertyChanged(nameof(Names));
        Open(copyName);
        Edited();
    }

    /// <summary>Takes a timeline out of the setup, closing its tab.</summary>
    public void Delete(string name)
    {
        if (!_setup.Timelines.Remove(name))
        {
            return;
        }

        if (Tabs.FirstOrDefault(tab => tab.Name == name) is { } tab)
        {
            CloseTab(tab);
        }

        OnPropertyChanged(nameof(Names));
        Edited();
    }

    partial void OnFilterChanged(string value) => ShowList();

    /// <summary>Lists the timelines matching the filter in their folders, by name.</summary>
    private void ShowList()
    {
        Folders.Clear();
        string filter = Filter.Trim();
        IEnumerable<string> names = Names.Where(name => filter.Length == 0 || name.Contains(filter, StringComparison.OrdinalIgnoreCase));
        foreach (IGrouping<string, string> group in names.GroupBy(FolderOf, StringComparer.Ordinal))
        {
            List<TimelineListItem> items = [];
            foreach (string name in group)
            {
                TimelineFile timeline = _setup.Timelines[name];
                items.Add(new TimelineListItem(name, TimelineLabels.Length(timeline)) { IsChosen = name == Chosen });
            }

            bool expanded = filter.Length > 0 || !_closedFolders.Contains(group.Key);
            Folders.Add(new TimelineFolderRow(group.Key, items, expanded));
        }
    }

    private void MarkList()
    {
        foreach (TimelineListItem item in Folders.SelectMany(static folder => folder.Items))
        {
            item.IsChosen = item.Name == Chosen;
        }
    }

    /// <summary>The folder a timeline is listed in: its name up to the first dot, or its whole name.</summary>
    private static string FolderOf(string name)
    {
        int dot = name.IndexOf('.', StringComparison.Ordinal);
        if (dot > 0)
        {
            return name[..dot];
        }

        return name;
    }
}
