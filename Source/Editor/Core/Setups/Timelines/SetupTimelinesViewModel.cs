using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using CommunityToolkit.Mvvm.ComponentModel;
using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Menus;
using Straylight.Editor.Core.Timelines;
using Straylight.Framework.Animation.Graphs;
using Straylight.Framework.Animation.Graphs.Nodes;
using Straylight.Framework.Animation.Timelines;
using Straylight.Editor.Core.Setups.Files;
using CompiledTimeline = Straylight.Framework.Animation.Timelines.Timeline;
using KitLane = Straylight.Editor.Core.Timelines.TimelineLane;
using TimelineLane = Straylight.Framework.Animation.Timelines.TimelineLane;

namespace Straylight.Editor.Core.Setups.Timelines;

/// <summary>
/// The setup editor's Timelines view (board 12): the timelines open in tabs, the chosen one's bindings over their lanes on the
/// editor's timeline kit, its clips and events moved, stretched, added and deleted there, the transport, the Clip tab of what is
/// selected with the timeline's own values, stance and bindings, the dock listing every timeline, and the preview that plays it on
/// the level's entities; a clip that can do nothing is marked on its lane with the reason. Each edit changes <paramref name="setup"/>
/// in place and is reported to <paramref name="edited"/>.
/// </summary>
public sealed partial class SetupTimelinesViewModel : ObservableObject, ITimelineEditor
{
    public const double FramesPerSecond = 30;

    public const double BindingHeight = 24;

    public const double LaneHeight = 28;

    /// <summary>A play lane's height with its overlapping clips stacked in two rows.</summary>
    public const double StackedHeight = 38;

    private const double NewClipLength = 0.5;

    private const string PaletteGroup = "Timeline";

    private readonly string _path;
    private readonly PoseGraphFile _setup;
    private readonly Action _edited;
    private readonly SetupTypes _types;
    private readonly FindContentFiles? _files;
    private readonly ITimelinePreview? _preview;
    private readonly ITimelineStandIns _standIns;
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
    /// <param name="standIns">Keeps the entities the bindings are previewed with; kept only while the editor runs when none is given.</param>
    public SetupTimelinesViewModel(
        string path,
        PoseGraphFile setup,
        Action edited,
        SetupTypes types,
        FindContentFiles? files = null,
        ITimelinePreview? preview = null,
        ITimelineStandIns? standIns = null)
    {
        _path = path;
        _setup = setup;
        _edited = edited;
        _types = types;
        _files = files;
        _preview = preview;
        _standIns = standIns ?? new MemoryStandIns();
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

    /// <summary>Whether what the lanes play is held against the setup's scopes and nodes; an act's roles have a setup each.</summary>
    public bool ChecksSetup { get; init; } = true;

    /// <summary>The theme's colour of a binding's header by its name, for an act's roles; none is as plain as a setup's.</summary>
    public IReadOnlyDictionary<string, string> Tints { get; set; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>The icon of a binding's header by its name, where it is another than its source's.</summary>
    public IReadOnlyDictionary<string, string> Icons { get; set; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>The binding picked by its header, which a new lane goes under.</summary>
    public string PickedBinding { get; private set; } = "";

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

    /// <summary>Folds the lanes of all but the binding, or opens all again when it is alone already.</summary>
    public void ToggleAlone(string binding)
    {
        HashSet<string> others = new HashSet<string>(StringComparer.Ordinal);
        foreach (TimelineHeaderRow row in Rows)
        {
            if (row.IsBinding && row.Binding != binding)
            {
                others.Add(row.Binding);
            }
        }

        bool isAlone = _folded.SetEquals(others);
        _folded.Clear();
        if (!isAlone)
        {
            _folded.UnionWith(others);
        }

        ShowLanes();
    }

    /// <summary>Draws the lanes again where the clips were moved in the file by its owner, keeping what is picked.</summary>
    public void ShowMoved()
    {
        ShowLanes();
        ShowTimes();
    }

    /// <summary>Picks a binding, which a new lane goes under.</summary>
    public void PickBinding(string binding)
    {
        PickedBinding = binding;
        SelectedLane = null;
        Timeline.Select(null);
        MarkHeaders();
    }

    /// <summary>Picks a lane by its header, where a new clip goes; a binding's header picks its first lane.</summary>
    public void SelectHeader(TimelineHeaderRow row)
    {
        TimelineLane? lane = row.Lane ?? File?.Lanes.FirstOrDefault(lane => lane.Binding == row.Binding);
        Timeline.Select(null);
        SelectedLane = lane;
        PickedBinding = row.Binding;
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

        string? binding = SelectedLane?.Binding ?? file.Bindings.FirstOrDefault(found => found.Name == PickedBinding)?.Name ?? file.Bindings.FirstOrDefault()?.Name;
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

    /// <summary>
    /// What the command palette offers for the timeline shown (rule R18): adding or removing its stance, adding its Use event, and
    /// previewing it from the other side of a two-sided target.
    /// </summary>
    public IReadOnlyList<MenuChoice> PaletteChoices
    {
        get
        {
            List<MenuChoice> choices = [];
            if (File is null)
            {
                return choices;
            }

            if (HasStance)
            {
                choices.Add(new MenuChoice("Remove stance", RemoveStance, PaletteGroup, "Delete"));
            }
            else
            {
                choices.Add(new MenuChoice("Add stance", AddStance, PaletteGroup, "Where"));
            }

            if (CanAddUse)
            {
                choices.Add(new MenuChoice("Add Use event", AddUse, PaletteGroup, "Hand"));
            }

            if (HasOtherSide)
            {
                choices.Add(new MenuChoice("Other side", () => OtherSide = !OtherSide, PaletteGroup, "Mirror"));
            }

            return choices;
        }
    }

    /// <summary>Whether the timeline has a player and no Use event yet, so one can be added.</summary>
    public bool CanAddUse => File is { } file
        && file.Bindings.Any(static binding => binding.Source == TimelineBindingSource.Player)
        && !file.Lanes.Any(static lane => lane.Events.Any(static moment => moment.Name == CompiledTimeline.UseEvent));

    /// <summary>Adds the Use event at the time shown on the player's events lane, making the lane when there is none, and selects it.</summary>
    public void AddUse()
    {
        if (!CanAddUse || File is not { } file)
        {
            return;
        }

        string player = file.Bindings.First(static binding => binding.Source == TimelineBindingSource.Player).Name;
        TimelineLane? lane = file.Lanes.FirstOrDefault(found => found.Binding == player && found.Kind == TimelineLaneKind.Events);
        if (lane is null)
        {
            lane = new TimelineLane { Binding = player, Kind = TimelineLaneKind.Events };
            int last = file.Lanes.FindLastIndex(found => found.Binding == player);
            file.Lanes.Insert(last + 1, lane);
        }

        TimelineEvent use = new() { Name = CompiledTimeline.UseEvent, Time = (float)Math.Max(Time, 0) };
        lane.Events.Add(use);
        ShowLanes();
        SelectSource(lane, null, use);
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

        LaneWarnings warnings = new(FindProblems(file), []);
        foreach (string binding in bindings)
        {
            AddBindingRow(file, binding);
            if (_folded.Contains(binding))
            {
                continue;
            }

            foreach (TimelineLane lane in file.Lanes.Where(lane => lane.Binding == binding))
            {
                AddLaneRow(lane, file.Lanes.IndexOf(lane), warnings);
            }
        }

        MarkHeaders();
        Restack();
        Timeline.Invalidate();
    }

    private void AddBindingRow(TimelineFile file, string binding)
    {
        TimelineBinding? declared = file.Bindings.FirstOrDefault(found => found.Name == binding);
        TimelineBindingSource source = declared?.Source ?? TimelineBindingSource.Named;
        KitLane row = new() { Name = binding, Height = BindingHeight, IsRaised = true, Tint = "EditorHintBrush" };
        Timeline.Lanes.Add(row);
        TimelineHeaderRow header = new(row, binding, null)
        {
            Title = binding,
            Icon = Icons.GetValueOrDefault(binding) ?? TimelineLabels.Icon(source),
            Tint = Tints.GetValueOrDefault(binding) ?? "EditorHintBrush",
            Height = BindingHeight,
            IsFolded = _folded.Contains(binding),
        };
        Rows.Add(header);
    }

    private void AddLaneRow(TimelineLane lane, int index, LaneWarnings warnings)
    {
        string tint = TimelineLabels.Tint(lane.Kind);
        KitLane row = new() { Source = lane, Name = TimelineLabels.Lane(lane), Height = LaneHeight, Tint = tint };
        string laneWarning = WarnOfLane(lane);
        for (int clipIndex = 0; clipIndex < lane.Clips.Count; clipIndex++)
        {
            TimelineClip clip = lane.Clips[clipIndex];
            TimelineItem item = new()
            {
                Source = new TimelineClipSource(lane, clip, null),
                Kind = TimelineKinds.Shot,
                Start = clip.Start,
                Length = clip.Length,
                Label = TimelineLabels.Title(clip),
                CanResize = true,
                IsSelected = clip == SelectedClip,
                Warning = WarnOf(index, clipIndex, clip, laneWarning, warnings),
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
                Icon = moment.Name == CompiledTimeline.UseEvent ? "Hand" : null,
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
            bool isPicked = header.Lane is null && SelectedLane is null && header.Binding == PickedBinding;
            header.IsSelected = isPicked || (header.Lane is not null && header.Lane == SelectedLane);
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

    /// <summary>
    /// A new clip for the lane: a look or a reach goes to the reach of what the timeline is played toward, a reach with the stance's
    /// limb, else the first the setup has a limbIk node for; a warp or an attach takes another binding.
    /// </summary>
    private TimelineClip CreateClip(TimelineLane lane)
    {
        string other = File?.Bindings.Select(static binding => binding.Name).FirstOrDefault(name => name != lane.Binding) ?? "";
        return lane.Kind switch
        {
            TimelineLaneKind.Warp => new WarpClip { Target = new TimelinePlace { Binding = other } },
            TimelineLaneKind.Look => new LookClip { Target = CreateReach(lane.Binding, other) },
            TimelineLaneKind.Reach => new ReachClip { Limb = FindNewLimb(), Target = CreateReach(lane.Binding, other) },
            TimelineLaneKind.Attach => new AttachClip { Item = other },
            TimelineLaneKind.Sound => new SoundClip(),
            _ => new PlayClip(),
        };
    }

    /// <summary>The reach of the binding the timeline is played toward, else of <paramref name="other"/>, from a lane of <paramref name="binding"/>.</summary>
    private TimelinePlace CreateReach(string binding, string other)
    {
        string target = File is { } file ? FindTarget(file, binding) ?? other : other;
        string place = target.Length > 0 ? TimelinePlace.Reach : "";
        return new TimelinePlace { Binding = target, Place = place };
    }

    private string FindNewLimb()
    {
        if (TimelineStances.Get(File) is { Limb.Length: > 0 } stance)
        {
            return stance.Limb;
        }

        string limb = FindIkLimb();
        return limb.Length == 0 && _limbs.Count > 0 ? _limbs[0] : limb;
    }

    /// <summary>What the setup reports its timeline can't do, without refusing it; nothing for a timeline it refuses, which the preview says.</summary>
    private IReadOnlyList<TimelineProblem> FindProblems(TimelineFile file)
    {
        try
        {
            CompiledTimeline compiled = CompiledTimeline.Compile(Chosen, file, ChecksSetup ? _setup.Scopes : null, ChecksSetup ? _setup.Nodes : null);
            return compiled.Problems;
        }
        catch (Exception exception) when (exception is InvalidDataException or KeyNotFoundException)
        {
            return [];
        }
    }

    /// <summary>Why a look, a reach or a warp lane moves nothing in the preview: its binding's stand-in is not a character; else empty.</summary>
    private string WarnOfLane(TimelineLane lane)
    {
        bool moves = lane.Kind is TimelineLaneKind.Look or TimelineLaneKind.Reach or TimelineLaneKind.Warp;
        if (!moves || !_figuresKnown || PreviewEntity(lane.Binding) is not { } standIn || _figures.ContainsKey(lane.Binding))
        {
            return "";
        }

        return $"{standIn.Label} is not a character, so nothing on this lane moves it.";
    }

    /// <summary>Why the clip can do nothing: what the setup reports, its lane's warning, and a nested place its binding's stand-in lacks.</summary>
    private string WarnOf(int lane, int clip, TimelineClip found, string laneWarning, LaneWarnings warnings)
    {
        List<string> reasons = [.. warnings.Problems.Where(problem => problem.Lane == lane && problem.Clip == clip).Select(static problem => problem.Text)];
        if (laneWarning.Length > 0)
        {
            reasons.Add(laneWarning);
        }

        if (TargetOf(found) is { } place && IsShown && LacksPlace(place, warnings.Places))
        {
            string standIn = PreviewEntity(place.Binding)!.Label;
            reasons.Add($"{standIn} has no {place.Place}, so the clip goes to its Reach.");
        }

        return string.Join('\n', reasons);
    }

    /// <summary>Whether the place names an entity nested under the binding's stand-in that it lacks; roles and joints are never lacked.</summary>
    private bool LacksPlace(TimelinePlace place, Dictionary<string, IReadOnlyList<string>> places)
    {
        if (place.Place.Length == 0 || place.Place == TimelinePlace.Reach || place.Place == TimelineStances.Stand || PreviewEntity(place.Binding) is null)
        {
            return false;
        }

        if (_figures.TryGetValue(place.Binding, out IReadOnlyList<string>? joints) && joints.Contains(place.Place))
        {
            return false;
        }

        if (!places.TryGetValue(place.Binding, out IReadOnlyList<string>? nested))
        {
            nested = FindPlaces(place.Binding);
            places[place.Binding] = nested;
        }

        return !nested.Contains(place.Place);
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
        return _types.Copy(timeline);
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
