using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Controls.Timelines;
using Straylight.Editor.Persistence.Layout;

namespace Straylight.Editor;

/// <summary>Fits the open docks below the scene, keeping each editor alive when only one fits.</summary>
public sealed partial class DockLayout : ObservableObject
{
    private const double SceneMinimum = 300;
    private readonly List<DockPane> _recent = new List<DockPane>();
    private bool _temporary;

    public DockPane Day { get; } = new DockPane("Day");
    public DockPane Music { get; } = new DockPane("Music");
    public DockPane Clip { get; } = new DockPane("Clip");
    public DockPane Phases { get; } = new DockPane("Phases");
    public DockPane Lanes { get; } = new DockPane("Lanes");
    public DockPane Content { get; } = new DockPane("Content");

    public ObservableCollection<DockPane> Open { get; } = new ObservableCollection<DockPane>();

    [ObservableProperty]
    public partial double AvailableHeight { get; set; }

    [ObservableProperty]
    public partial bool IsTabbed { get; private set; }

    [ObservableProperty]
    public partial double ReservedHeight { get; private set; }

    public DockPane? Selected
    {
        get
        {
            if (_recent.Count == 0)
            {
                return null;
            }

            return _recent[_recent.Count - 1];
        }
        set
        {
            if (value is not null && value != Selected && _recent.Remove(value))
            {
                _recent.Add(value);
                OnPropertyChanged();
                Arrange();
            }
        }
    }

    internal void Update(DockPane pane, bool open, double preferred, bool temporary = false)
    {
        if (pane == Content)
        {
            _temporary = open && temporary;
        }

        bool wasOpen = _recent.Contains(pane);
        bool resized = pane.PreferredHeight != preferred;
        pane.PreferredHeight = preferred;
        if (open && !wasOpen)
        {
            _recent.Add(pane);
            Open.Add(pane);
            OnPropertyChanged(nameof(Selected));
        }
        else if (!open && wasOpen)
        {
            _recent.Remove(pane);
            Open.Remove(pane);
            pane.Height = 0;
            OnPropertyChanged(nameof(Selected));
        }
        else if (open && resized && pane.IsShown)
        {
            Selected = pane;
        }

        Arrange();
    }

    partial void OnAvailableHeightChanged(double value)
    {
        Arrange();
    }

    private void Arrange()
    {
        double wanted = 0;
        foreach (DockPane pane in Open)
        {
            if (!_temporary || pane != Content)
            {
                wanted += pane.PreferredHeight;
            }
        }

        double budget = Math.Max(AvailableHeight - SceneMinimum, 0);
        int persistent = _temporary ? Open.Count - 1 : Open.Count;
        bool needsTabs = persistent > 1 && wanted > budget;
        IsTabbed = !_temporary && needsTabs;
        if (needsTabs)
        {
            budget -= ButtonGroup.TabHeight;
        }

        // When even the minimum dock and scene cannot fit, keep the grip and tabs reachable.
        double height = Math.Max(budget, EditorLayout.MinimumSize);
        ReservedHeight = 0;
        if (_temporary && persistent > 0)
        {
            // Cover the current dock area without resizing the game's render target.
            DockPane previous = _recent[_recent.Count - 1];
            if (previous == Content)
            {
                previous = _recent[_recent.Count - 2];
            }

            ReservedHeight = needsTabs ? ButtonGroup.TabHeight + Math.Min(previous.PreferredHeight, height) : Math.Min(wanted, height);
        }

        foreach (DockPane pane in Open)
        {
            bool shown = _temporary ? pane == Content : !IsTabbed || pane == Selected;
            pane.Height = shown ? Math.Min(pane.PreferredHeight, height) : 0;
        }

        if (_temporary)
        {
            Content.Height = Math.Max(Content.Height, ReservedHeight);
        }
        else
        {
            ReservedHeight = Content.Height;
        }
    }
}
