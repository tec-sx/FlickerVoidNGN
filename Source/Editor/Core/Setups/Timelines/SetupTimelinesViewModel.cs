using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.Editor.Core.Inspector;
using FlickerVoid.Editor.Core.Timelines;
using FlickerVoid.Engine.Animation.Graphs;
using FlickerVoid.Engine.Animation.Timelines;
using FlickerVoid.Engine.Runtime.Data;

using KitLane = FlickerVoid.Editor.Core.Timelines.TimelineLane;
using TimelineLane = FlickerVoid.Engine.Animation.Timelines.TimelineLane;

namespace FlickerVoid.Editor.Core.Setups.Timelines;

/// <summary>
/// The setup editor's Timelines view (board 12): the timelines open in tabs, the chosen one's bindings over their lanes on the
/// editor's timeline kit, its clips and events moved, stretched, added and deleted there, the transport, the Clip tab of what is
/// selected with the timeline's own values and bindings, the dock listing every timeline, and the preview that plays it on the
/// level's entities. Each edit changes <paramref name="setup"/> in place and is reported to <paramref name="edited"/>.
/// </summary>
public sealed partial class SetupTimelinesViewModel : ObservableObject, ITimelineEditor
{
    public const double FramesPerSecond = 30;

    public const double BindingHeight = 24;

    public const double LaneHeight = 28;

    /// <summary>A play lane's height with its overlapping clips stacked in two rows.</summary>
    public const double StackedHeight = 38;

    private const double NewClipLength = 0.5;

    private readonly string _path;
    private readonly PoseGraphFile _setup;
    private readonly Action _edited;
    private readonly DataTypes _types;
    private readonly FindContentFiles? _files;
    private readonly ITimelinePreview? _preview;
    private readonly AnimationScale _scale = new(FramesPerSecond);
    private readonly HashSet<string> _folded = new(StringComparer.Ordinal);
    private readonly HashSet<string> _closedFolders = new(StringComparer.Ordinal);
    private bool _changed;
    private bool _removed;

    /// <param name="path">The setup file's path in the content.</param>
    /// <param name="setup">The setup file, edited in place.</param>
    /// <param name="edited">Told after each edit.</param>
    /// <param name="types">The data types the setup's clips are registered in, for the Clip tab's form and copies.</param>
    /// <param name="files">The content's files of the given extensions, for the form's file pickers.</param>
    /// <param name="preview">Plays the timeline on the level's entities; none in tests of the view alone.</param>
    public SetupTimelinesViewModel(string path, PoseGraphFile setup, Action edited, DataTypes types, FindContentFiles? files = null, ITimelinePreview? preview = null)
    {
        _path = path;
        _setup = setup;
        _edited = edited;
        _types = types;
        _files = files;
        _preview = preview;
        Timeline = new TimelineViewModel(_scale) { Editor = this, FitInset = 12 };
        Timeline.SelectionChanged += HandleSelectionChanged;
        Timeline.PropertyChanged += HandleTimelineChanged;
        ShowList();
        string? first = setup.Timelines.Keys.FirstOrDefault();
        if (first is not null)
        {
            Open(first);
        }
    }

    /// <summary>The name of the timeline shown, or empty for none.</summary>
    [ObservableProperty]
    public partial string Chosen { get; private set; } = "";

    /// <summary>The timeline shown, or null.</summary>
    public TimelineFile? File => _setup.Timelines.GetValueOrDefault(Chosen);

    public bool HasTimeline => File is not null;

    /// <summary>The setup's timelines by name, for the picker over the view.</summary>
    public IReadOnlyList<string> Names => [.. _setup.Timelines.Keys.Order(StringComparer.Ordinal)];

    /// <summary>The timeline picked over the view, which opens it in a tab; a picker letting go of its choice changes nothing.</summary>
    public string? PickedTimeline
    {
        get => Chosen;
        set
        {
            if (!string.IsNullOrEmpty(value))
            {
                Open(value);
            }
        }
    }

    public ObservableCollection<TimelineTab> Tabs { get; } = [];

    /// <summary>The tab of the timeline shown; picking another shows its timeline.</summary>
    public TimelineTab? ChosenTab
    {
        get => Tabs.FirstOrDefault(tab => tab.IsChosen);
        set
        {
            if (value is not null)
            {
                Open(value.Name);
            }
        }
    }

    /// <summary>The panel's height under the stage, which its grip drags.</summary>
    [ObservableProperty]
    public partial double PanelHeight { get; set; } = 332;

    /// <summary>The kit's timeline the lanes, the ruler and the overlay draw.</summary>
    public TimelineViewModel Timeline { get; }

    /// <summary>The headers beside the lanes: each binding's, then its lanes' unless it is folded.</summary>
    public ObservableCollection<TimelineHeaderRow> Rows { get; } = [];

    /// <summary>Raised with a line for the editor's status bar.</summary>
    public event Action<string>? StatusChanged;

    /// <summary>Shows a timeline of the setup in its tab, opening one for it.</summary>
    public void Open(string name)
    {
        if (!_setup.Timelines.ContainsKey(name))
        {
            return;
        }

        if (Tabs.All(tab => tab.Name != name))
        {
            Tabs.Add(new TimelineTab(name));
        }

        if (Chosen == name)
        {
            return;
        }

        Chosen = name;
        Show();
    }

    /// <summary>Closes a tab; the tab beside it is shown in its place when it was the one shown.</summary>
    public void CloseTab(TimelineTab tab)
    {
        int index = Tabs.IndexOf(tab);
        if (index < 0)
        {
            return;
        }

        Tabs.RemoveAt(index);
        if (tab.Name != Chosen)
        {
            return;
        }

        if (Tabs.Count == 0)
        {
            Chosen = "";
            Show();
            return;
        }

        TimelineTab next = Tabs[Math.Min(index, Tabs.Count - 1)];
        Chosen = next.Name;
        Show();
    }

    /// <summary>Folds a binding's lanes under its header, or opens them again.</summary>
    public void ToggleFold(TimelineHeaderRow row)
    {
        if (!row.IsBinding)
        {
            return;
        }

        if (!_folded.Remove(row.Binding))
        {
            _folded.Add(row.Binding);
        }

        ShowLanes();
    }

    /// <summary>Picks a lane by its header, where a new clip goes; a binding's header picks its first lane.</summary>
    public void SelectHeader(TimelineHeaderRow row)
    {
        TimelineLane? lane = row.Lane ?? File?.Lanes.FirstOrDefault(lane => lane.Binding == row.Binding);
        Timeline.Select(null);
        SelectedLane = lane;
        MarkHeaders();
    }

    /// <summary>Adds a clip of the picked lane's kind, or an event on an events lane, at the time shown.</summary>
    public void AddClip()
    {
        TimelineLane? lane = SelectedLane ?? File?.Lanes.FirstOrDefault(static lane => lane.Kind != TimelineLaneKind.Events);
        if (lane is not null)
        {
            AddAt(lane, Time);
        }
    }

    /// <summary>Adds a clip of the lane's kind, or an event on an events lane, at the time, and selects it.</summary>
    public void AddAt(TimelineLane lane, double time)
    {
        float start = (float)Math.Max(time, 0);
        if (lane.Kind == TimelineLaneKind.Events)
        {
            TimelineEvent added = new() { Name = MakeEventName(), Time = start };
            lane.Events.Add(added);
            ShowLanes();
            SelectSource(lane, null, added);
            Edited();
            return;
        }

        TimelineClip clip = CreateClip(lane);
        clip.Start = start;
        clip.Length = (float)NewClipLength;
        lane.Clips.Add(clip);
        ShowLanes();
        SelectSource(lane, clip, null);
        Edited();
    }

    /// <summary>Adds a lane of the kind under the picked lane's binding, after its last lane; a play lane plays into the setup's first scope.</summary>
    public void AddLane(TimelineLaneKind kind)
    {
        if (File is not { } file)
        {
            return;
        }

        string? binding = SelectedLane?.Binding ?? file.Bindings.FirstOrDefault()?.Name;
        if (binding is null)
        {
            return;
        }

        string scope = kind == TimelineLaneKind.Play ? _setup.Scopes.FirstOrDefault() ?? "" : "";
        TimelineLane lane = new() { Binding = binding, Kind = kind, Scope = scope };
        int last = file.Lanes.FindLastIndex(found => found.Binding == binding);
        file.Lanes.Insert(last + 1, lane);
        _folded.Remove(binding);
        Timeline.Select(null);
        SelectedLane = lane;
        ShowLanes();
        Edited();
    }

    /// <summary>Takes a lane off the timeline with its clips.</summary>
    public void RemoveLane(TimelineLane lane)
    {
        if (File is not { } file || !file.Lanes.Remove(lane))
        {
            return;
        }

        Timeline.Select(null);
        SelectedLane = null;
        ShowLanes();
        Edited();
    }

    /// <summary>Sets the scope a play lane plays into.</summary>
    public void SetScope(TimelineLane lane, string scope)
    {
        if (lane.Scope == scope)
        {
            return;
        }

        lane.Scope = scope;
        ShowLanes();
        Edited();
    }

    /// <summary>The scopes a play lane may play into: the setup's.</summary>
    public IReadOnlyList<string> Scopes => [.. _setup.Scopes];

    /// <summary>Reads the file again after a change made elsewhere, such as an undo: tabs of timelines gone close, the selection goes.</summary>
    public void Reload()
    {
        foreach (TimelineTab tab in Tabs.ToList())
        {
            if (!_setup.Timelines.ContainsKey(tab.Name))
            {
                Tabs.Remove(tab);
            }
        }

        if (!_setup.Timelines.ContainsKey(Chosen))
        {
            Chosen = Tabs.FirstOrDefault()?.Name ?? "";
        }

        _revision++;
        OnPropertyChanged(nameof(Names));
        ShowList();
        Show();
    }

    /// <summary>Clears the tabs' unsaved marks once the setup is saved.</summary>
    public void MarkSaved()
    {
        foreach (TimelineTab tab in Tabs)
        {
            tab.IsUnsaved = false;
        }
    }

    public void Apply(TimelineChange change)
    {
        if (change.Item?.Source is not TimelineClipSource source)
        {
            return;
        }

        TimelineItem item = change.Item;
        switch (change.Kind)
        {
            case TimelineChangeKind.MoveItem:
                Move(source, item, change.Start);
                break;
            case TimelineChangeKind.ResizeItem:
                Resize(source, item, change.Start, change.Length);
                break;
            case TimelineChangeKind.DeleteItem:
            case TimelineChangeKind.DeleteWhole:
                Remove(source);
                break;
            default:
                return;
        }

        _changed = true;
        _revision++;
        if (!_removed)
        {
            Restack();
            Timeline.Invalidate();
            ShowTimes();
            Refresh();
        }
    }

    public void Complete()
    {
        if (!_changed)
        {
            return;
        }

        _changed = false;
        if (_removed)
        {
            _removed = false;
            ShowLanes();
            Timeline.Select(null);
        }

        Edited();
    }

    /// <summary>Shows the chosen timeline: its tabs and dock marked, its lanes, bindings and Clip tab, from its start and whole.</summary>
    private void Show()
    {
        foreach (TimelineTab tab in Tabs)
        {
            tab.IsChosen = tab.Name == Chosen;
        }

        MarkList();
        SelectedLane = null;
        Timeline.Select(null);
        Time = 0;
        IsPlaying = false;
        ShowPreviewBindings();
        ShowLanes();
        ShowBindings();
        ShowTimeline();
        OnPropertyChanged(nameof(File));
        OnPropertyChanged(nameof(HasTimeline));
        OnPropertyChanged(nameof(PickedTimeline));
        OnPropertyChanged(nameof(ChosenTab));
        double end = File is { } file ? TimelineLabels.Measure(file) : 0;
        Timeline.Range.Frame(0, Math.Max(end, 1), inset: Timeline.FitInset);
        Refresh();
    }

    /// <summary>Lays the bindings and their lanes out again from the file, keeping the selection.</summary>
    private void ShowLanes()
    {
        Rows.Clear();
        Timeline.Lanes.Clear();
        if (File is not { } file)
        {
            Timeline.Invalidate();
            return;
        }

        List<string> bindings = [.. file.Bindings.Select(static binding => binding.Name)];
        foreach (TimelineLane lane in file.Lanes)
        {
            if (!bindings.Contains(lane.Binding))
            {
                bindings.Add(lane.Binding);
            }
        }

        foreach (string binding in bindings)
        {
            AddBindingRow(file, binding);
            if (_folded.Contains(binding))
            {
                continue;
            }

            foreach (TimelineLane lane in file.Lanes.Where(lane => lane.Binding == binding))
            {
                AddLaneRow(lane);
            }
        }

        MarkHeaders();
        Restack();
        Timeline.Invalidate();
    }

    private void AddBindingRow(TimelineFile file, string binding)
    {
        TimelineBinding? declared = file.Bindings.FirstOrDefault(found => found.Name == binding);
        TimelineBindingSource source = declared?.Source ?? TimelineBindingSource.Given;
        KitLane row = new() { Name = binding, Height = BindingHeight, IsRaised = true, Tint = "EditorHintBrush" };
        Timeline.Lanes.Add(row);
        TimelineHeaderRow header = new(row, binding, null)
        {
            Title = binding,
            Icon = TimelineLabels.Icon(source),
            Tint = "EditorHintBrush",
            Note = PreviewEntity(binding),
            Height = BindingHeight,
            IsFolded = _folded.Contains(binding),
        };
        Rows.Add(header);
    }

    private void AddLaneRow(TimelineLane lane)
    {
        string tint = TimelineLabels.Tint(lane.Kind);
        KitLane row = new() { Source = lane, Name = TimelineLabels.Lane(lane), Height = LaneHeight, Tint = tint };
        foreach (TimelineClip clip in lane.Clips)
        {
            TimelineItem item = new()
            {
                Source = new TimelineClipSource(lane, clip, null),
                Kind = TimelineKinds.Shot,
                Start = clip.Start,
                Length = clip.Length,
                Label = TimelineLabels.Title(clip),
                CanResize = true,
                IsSelected = clip == SelectedClip,
            };
            row.Items.Add(item);
        }

        foreach (TimelineEvent moment in lane.Events)
        {
            TimelineItem item = new()
            {
                Source = new TimelineClipSource(lane, null, moment),
                Kind = TimelineKinds.Key,
                Start = moment.Time,
                Label = moment.Name,
                IsSelected = moment == SelectedEvent,
            };
            row.Items.Add(item);
        }

        Timeline.Lanes.Add(row);
        TimelineHeaderRow header = new(row, lane.Binding, lane)
        {
            Title = TimelineLabels.Lane(lane),
            Icon = TimelineLabels.Icon(lane.Kind),
            Tint = tint,
            Note = TimelineLabels.Count(lane),
            Height = LaneHeight,
        };
        Rows.Add(header);
    }

    /// <summary>Stacks the overlapping clips of each lane in rows, each in the first row free at its start, and makes lanes with two rows taller.</summary>
    private void Restack()
    {
        foreach (TimelineHeaderRow header in Rows)
        {
            if (header.IsBinding)
            {
                continue;
            }

            List<TimelineItem> spans = [.. header.Row.Items.Where(static item => !item.IsPoint).OrderBy(static item => item.Start)];
            List<double> ends = [];
            foreach (TimelineItem item in spans)
            {
                int row = ends.FindIndex(end => end <= item.Start + 1e-6);
                if (row < 0)
                {
                    row = ends.Count;
                    ends.Add(0);
                }

                ends[row] = item.End;
                item.Row = row;
            }

            int rows = Math.Max(ends.Count, 1);
            foreach (TimelineItem item in spans)
            {
                item.Rows = rows;
            }

            double height = rows > 1 ? StackedHeight : LaneHeight;
            header.Row.Height = height;
            header.Height = height;
            header.Note = TimelineLabels.Count(header.Lane!);
        }
    }

    private void MarkHeaders()
    {
        foreach (TimelineHeaderRow header in Rows)
        {
            header.IsSelected = header.Lane is not null && header.Lane == SelectedLane;
        }
    }

    private void Move(TimelineClipSource source, TimelineItem item, double start)
    {
        float at = (float)Math.Max(start, 0);
        if (source.Clip is { } clip)
        {
            clip.Start = at;
        }
        else if (source.Event is { } moment)
        {
            moment.Time = at;
        }

        item.Start = at;
    }

    private static void Resize(TimelineClipSource source, TimelineItem item, double start, double length)
    {
        if (source.Clip is not { } clip)
        {
            return;
        }

        double end = start + length;
        double from = Math.Max(start, 0);
        double shortest = 1 / FramesPerSecond;
        double span = Math.Max(end - from, shortest);
        clip.Start = (float)from;
        clip.Length = (float)span;
        item.Start = clip.Start;
        item.Length = clip.Length;
    }

    private void Remove(TimelineClipSource source)
    {
        if (source.Clip is { } clip)
        {
            source.Lane.Clips.Remove(clip);
        }
        else if (source.Event is { } moment)
        {
            source.Lane.Events.Remove(moment);
        }

        _removed = true;
    }

    /// <summary>Selects the kit's item standing for the clip or event.</summary>
    private void SelectSource(TimelineLane lane, TimelineClip? clip, TimelineEvent? moment)
    {
        foreach (KitLane row in Timeline.Lanes)
        {
            TimelineItem? found = row.Items.FirstOrDefault(item => item.Source is TimelineClipSource source && source.Lane == lane && source.Clip == clip && source.Event == moment);
            if (found is not null)
            {
                Timeline.Select(found);
                return;
            }
        }
    }

    private TimelineClip CreateClip(TimelineLane lane)
    {
        string other = File?.Bindings.Select(static binding => binding.Name).FirstOrDefault(name => name != lane.Binding) ?? "";
        return lane.Kind switch
        {
            TimelineLaneKind.Warp => new WarpClip { Target = new TimelinePlace { Binding = other } },
            TimelineLaneKind.Look => new LookClip { Target = new TimelinePlace { Binding = other } },
            TimelineLaneKind.Reach => new ReachClip { Target = new TimelinePlace { Binding = other } },
            TimelineLaneKind.Attach => new AttachClip { Item = other },
            TimelineLaneKind.Sound => new SoundClip(),
            _ => new PlayClip(),
        };
    }

    private string MakeEventName()
    {
        HashSet<string> taken = File?.Lanes.SelectMany(static lane => lane.Events).Select(static moment => moment.Name).ToHashSet(StringComparer.Ordinal) ?? [];
        return MakeName("Event", taken);
    }

    /// <summary>The name, or the name with the first number after it that nothing takes (<c>Event 2</c>).</summary>
    private static string MakeName(string name, IReadOnlySet<string> taken)
    {
        if (!taken.Contains(name))
        {
            return name;
        }

        int number = 2;
        while (taken.Contains($"{name} {number}"))
        {
            number++;
        }

        return $"{name} {number}";
    }

    /// <summary>A copy of a timeline, through its file form, sharing nothing with it.</summary>
    private TimelineFile Copy(TimelineFile timeline)
    {
        JsonTypeInfo typeInfo = _types.Options.GetTypeInfo(typeof(TimelineFile));
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(timeline, typeInfo);
        return (TimelineFile)JsonSerializer.Deserialize(bytes, typeInfo)!;
    }

    /// <summary>After an edit: the preview plays the edited setup, the tab is marked unsaved and the file is kept unsaved.</summary>
    private void Edited()
    {
        _revision++;
        foreach (TimelineTab tab in Tabs)
        {
            if (tab.Name == Chosen)
            {
                tab.IsUnsaved = true;
            }
        }

        ShowList();
        ShowTimeline();
        ShowSelection();
        _edited();
        Refresh();
    }

    private void HandleTimelineChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TimelineViewModel.Cursor) && Math.Abs(Timeline.Cursor - Time) > 1e-9)
        {
            Time = Timeline.Cursor;
        }
    }
}
