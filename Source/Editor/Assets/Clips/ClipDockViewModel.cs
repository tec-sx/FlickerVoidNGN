using System.ComponentModel;
using System.Globalization;
using Straylight.Extensions.Gameplay.Character.Feet;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Core.Timelines;
using Straylight.Editor.Core.Undo;
using FlickerVoid.Tools.Builder.Formats;
using Straylight.Framework.Gameplay.Animation.Clips;

namespace Straylight.Editor.Assets.Clips;

/// <summary>
/// The playback dock under the viewport while a clip is chosen (board 1): the transport, and the clip's lanes on the timeline kit in
/// seconds: its events as markers, its warp windows as spans and a lane per curve with its keys over its line. Dragging an item
/// retimes it through the Clip tab, a drag being one undo step, and Delete removes it; what is picked on the lanes is picked in
/// the tab, and the other way round.
/// </summary>
public sealed partial class ClipDockViewModel : ObservableObject, ITransport, ITimelineEditor
{
    /// <summary>The kind of the item drawing a curve's line under its keys.</summary>
    public const string CurveKind = "curve";

    private const double LaneHeight = 30;

    private readonly ClipToolViewModel _clip;
    private readonly UndoHistory _history;
    private readonly List<object> _deleted = [];
    private bool _dragging;
    private bool _showing;
    private Clip? _measured;
    private IReadOnlyList<ClipFootstep> _footsteps = [];
    private readonly Func<ClipCompressionViewModel>? _makeCompression;

    public ClipDockViewModel(ClipToolViewModel clip, Func<ClipCompressionViewModel>? makeCompression = null)
    {
        _clip = clip;
        _makeCompression = makeCompression;
        _history = clip.Document.History;
        Timeline = new TimelineViewModel(new SecondScale()) { Editor = this, FitInset = 8 };
        Timeline.SelectionChanged += HandleTimelineSelectionChanged;
        Timeline.PropertyChanged += HandleTimelineChanged;
        clip.Document.Changed += Refresh;
        clip.PropertyChanged += HandleClipChanged;
        Timeline.Range.PropertyChanged += HandleRangeChanged;
        ErrorTimeline = new TimelineViewModel(new SecondScale()) { KeepsFit = true };
        ErrorTimeline.PropertyChanged += HandleTimelineChanged;
        ErrorTimeline.Range.PropertyChanged += HandleRangeChanged;
        Refresh();
        Frame();
    }

    public TimelineViewModel Timeline { get; }

    /// <summary>The Compression tab's ruler over the error lanes, which fill its width with the whole clip.</summary>
    public TimelineViewModel ErrorTimeline { get; }

    /// <summary>Whether the dock shows the Compression tab in place of the clip's lanes.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsLanes), nameof(Tab))]
    public partial bool ShowsCompression { get; set; }

    /// <summary>The dock's tab by index, as its tab row picks it: 0 the clip's lanes, 1 Compression.</summary>
    public int Tab
    {
        get => ShowsCompression ? 1 : 0;
        set => ShowsCompression = value == 1;
    }

    public bool ShowsLanes => !ShowsCompression;

    /// <summary>The Compression tab, made the first time it shows, as it compresses the source with every preset.</summary>
    [ObservableProperty]
    public partial ClipCompressionViewModel? Compression { get; private set; }

    /// <summary>Where the playhead stands across the clip, from 0 to 1, for the Compression tab's lanes.</summary>
    public double Progress => Duration > 0 ? Time / Duration : 0;

    public string Name => _clip.Name;

    /// <summary>The clip's length: the built clip's, else the latest event, window or key, at least a second.</summary>
    public double Duration { get; private set; } = 1;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PositionText), nameof(TimeText), nameof(FrameText), nameof(Progress))]
    public partial double Time { get; private set; }

    [ObservableProperty]
    public partial bool IsPlaying { get; private set; }

    [ObservableProperty]
    public partial bool IsLooping { get; set; }

    /// <summary>How many seconds of the clip play in a second.</summary>
    [ObservableProperty]
    public partial double Speed { get; set; } = 1;

    public string PositionText => string.Create(CultureInfo.InvariantCulture, $"{(int)(Time / 60)}:{Time % 60:00.00}");

    public string TimeText => "";

    /// <summary>The frame of the built clip at the time: "frame 31 of 54".</summary>
    public string FrameText
    {
        get
        {
            if (_clip.Document.Built is not { } built)
            {
                return "";
            }

            // Padded with figure spaces to the count's digits, so the text keeps its width as the frame grows.
            int frame = (int)Math.Round(Time * built.FrameRate);
            string count = built.FrameCount.ToString(CultureInfo.InvariantCulture);
            string shown = frame.ToString(CultureInfo.InvariantCulture);
            string padded = shown.PadLeft(count.Length, '\u2007');
            return $"frame {padded} of {count}";
        }
    }

    public void TogglePlay()
    {
        if (IsPlaying)
        {
            IsPlaying = false;
            return;
        }

        if (Time >= Duration)
        {
            MoveTo(0);
        }

        IsPlaying = true;
    }

    public void Stop()
    {
        IsPlaying = false;
        MoveTo(0);
    }

    /// <summary>Moves the time on by a frame of the window while playing, round at the end when looping, else stopping there.</summary>
    public void Tick(TimeSpan elapsed)
    {
        if (!IsPlaying)
        {
            return;
        }

        double time = Time + (elapsed.TotalSeconds * Speed);
        if (time >= Duration)
        {
            if (IsLooping && Duration > 0)
            {
                time %= Duration;
            }
            else
            {
                time = Duration;
                IsPlaying = false;
            }
        }

        MoveTo(time);
    }

    /// <summary>Moves the time where the ruler was scrubbed.</summary>
    public void MoveTo(double time)
    {
        double clamped = Math.Clamp(time, 0, Duration);
        Time = clamped;
        _clip.NewTime = (float)clamped;
        Timeline.Playhead = clamped;
        Timeline.Cursor = clamped;
        ErrorTimeline.Playhead = clamped;
        ErrorTimeline.Cursor = clamped;
    }

    public void Apply(TimelineChange change)
    {
        if (change.Item?.Source is not { } source)
        {
            return;
        }

        bool deletes = change.Kind is TimelineChangeKind.DeleteItem or TimelineChangeKind.DeleteWhole;
        if (!_dragging)
        {
            _history.BeginGroup(deletes ? "Delete on the timeline" : "Move on the timeline");
            _dragging = true;
            _clip.HoldsOrder = true;
        }

        // Deletes wait for the end, so each item's place still names it when the next is deleted.
        if (deletes)
        {
            _deleted.Add(source);
            return;
        }

        switch (source)
        {
            case EventSource found:
                ApplyEvent(found, change);
                break;
            case WarpSource found:
                ApplyWarp(found, change);
                break;
            case KeySource found:
                ApplyKey(found, change);
                break;
        }
    }

    /// <summary>Ends the move or delete: deletes what was asked, last places first, and puts the events and keys in time order, as one undo step.</summary>
    public void Complete()
    {
        if (!_dragging)
        {
            return;
        }

        DeleteAsked();
        _clip.HoldsOrder = false;
        _clip.SortHeld();
        _dragging = false;
        _history.EndGroup();
    }

    private void DeleteAsked()
    {
        List<object> deleted = [.. _deleted];
        _deleted.Clear();
        deleted.Sort(static (first, second) => PlaceOf(second).CompareTo(PlaceOf(first)));
        foreach (object source in deleted)
        {
            switch (source)
            {
                case EventSource found:
                    _clip.SelectedEvent = _clip.Events.FirstOrDefault(row => row.Index == found.Index);
                    _clip.RemoveEventCommand.Execute(null);
                    break;
                case WarpSource found:
                    _clip.SelectedWarp = _clip.Warps.FirstOrDefault(row => row.Index == found.Index);
                    _clip.RemoveWarpCommand.Execute(null);
                    break;
                case KeySource found:
                    _clip.SelectedCurve = _clip.Curves.FirstOrDefault(row => row.Name == found.Curve);
                    _clip.SelectedKey = found.Index;
                    _clip.RemoveKeyCommand.Execute(null);
                    break;
            }
        }
    }

    private static int PlaceOf(object source)
    {
        switch (source)
        {
            case EventSource found:
                return found.Index;
            case WarpSource found:
                return found.Index;
            case KeySource found:
                return found.Index;
            default:
                return 0;
        }
    }

    private void ApplyEvent(EventSource source, TimelineChange change)
    {
        _clip.SelectedEvent = _clip.Events.FirstOrDefault(row => row.Index == source.Index);
        _clip.EventTime = (float)change.Start;
    }

    private void ApplyWarp(WarpSource source, TimelineChange change)
    {
        _clip.SelectedWarp = _clip.Warps.FirstOrDefault(row => row.Index == source.Index);
        float from = (float)change.Start;
        float to = from + (float)Math.Max(change.Length, 0);
        _clip.SetWarp(from, to);
    }

    private void ApplyKey(KeySource source, TimelineChange change)
    {
        _clip.SelectedCurve = _clip.Curves.FirstOrDefault(row => row.Name == source.Curve);
        _clip.SelectedKey = source.Index;
        _clip.KeyTime = (float)change.Start;
    }

    /// <summary>Lays the lanes out again from the file, picking what the tab has picked.</summary>
    private void Refresh()
    {
        ClipFile file = _clip.Document.File;
        _showing = true;
        Timeline.Lanes.Clear();
        TimelineLane events = new() { Name = "Events", Icon = "Flag", Tint = "EditorTrack2", Height = LaneHeight, Detail = file.Events.Count.ToString(CultureInfo.InvariantCulture) };
        for (int index = 0; index < file.Events.Count; index++)
        {
            ClipFileEvent found = file.Events[index];
            TimelineItem item = new() { Source = new EventSource(index), Kind = TimelineKinds.Marker, Start = found.Time, Label = found.Name };
            item.IsSelected = _clip.SelectedEvent?.Index == index;
            events.Items.Add(item);
        }

        TimelineLane warps = new() { Name = "Warp windows", Icon = "Where", Tint = "EditorTrack5", Height = LaneHeight, Detail = file.Warps.Count.ToString(CultureInfo.InvariantCulture) };
        for (int index = 0; index < file.Warps.Count; index++)
        {
            ClipFileWarp found = file.Warps[index];
            double length = Math.Max(found.To - found.From, 0);
            TimelineItem item = new() { Source = new WarpSource(index), Kind = TimelineKinds.Clip, Start = found.From, Length = length, Label = $"{found.Joint} to {found.Target}", CanResize = true };
            item.IsSelected = _clip.SelectedWarp?.Index == index;
            warps.Items.Add(item);
        }

        Timeline.Lanes.Add(events);
        if (_clip.Document.Built is { } built)
        {
            TimelineLane footsteps = MakeFootstepsLane(built);
            Timeline.Lanes.Add(footsteps);
        }

        Timeline.Lanes.Add(warps);
        foreach (ClipListRow row in _clip.Curves)
        {
            TimelineLane curve = MakeCurveLane(row, file.Curves[row.Name]);
            Timeline.Lanes.Add(curve);
        }

        double duration = FindDuration(file);
        bool lengthened = duration != Duration;
        Duration = duration;
        if (lengthened)
        {
            Frame();
        }

        _showing = false;
        Timeline.Invalidate();
        OnPropertyChanged(nameof(Duration));
        OnPropertyChanged(nameof(FrameText));
    }

    partial void OnShowsCompressionChanged(bool value)
    {
        if (value && Compression is null && _makeCompression is not null)
        {
            Compression = _makeCompression();
        }
    }

    /// <summary>Whether the foot on the side ("Left" or "Right") is on the ground at the dock's time, as the built clip's footsteps measure it.</summary>
    public bool IsPlanted(string side)
    {
        foreach (ClipFootstep step in _footsteps)
        {
            if (step.Side == side && Time >= step.Start && Time <= step.End)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The feet's times on the ground, the left foot's above the right's, measured again only when the clip is built again.</summary>
    private TimelineLane MakeFootstepsLane(Clip built)
    {
        if (!ReferenceEquals(built, _measured))
        {
            _measured = built;
            _footsteps = ClipFootsteps.Measure(built);
        }

        TimelineLane lane = new() { Name = "Footsteps", Icon = "Walk", Tint = "EditorTrack4", Height = LaneHeight * 1.2, Detail = "planted" };
        foreach (ClipFootstep step in _footsteps)
        {
            int row = step.Side == "Left" ? 0 : 1;
            lane.Items.Add(new TimelineItem { Kind = TimelineKinds.Shot, Start = step.Start, Length = step.End - step.Start, Label = step.Side, Row = row, Rows = 2, CanMove = false });
        }

        return lane;
    }

    private TimelineLane MakeCurveLane(ClipListRow row, List<ClipFileKey> keys)
    {
        TimelineLane lane = new() { Name = row.Name, Icon = "Activity", Tint = "EditorTrack3", Height = LaneHeight * 1.4, Detail = row.Detail };
        double end = keys.Count > 0 ? keys[^1].Time : 0;
        CurveLook look = new([.. keys.Select(static key => new CurvePoint(key.Time, key.Value, key.Shape))]);
        lane.Items.Add(new TimelineItem { Kind = CurveKind, Start = 0, Length = Math.Max(end, 0), Look = look, CanMove = false });
        bool chosen = _clip.SelectedCurve?.Name == row.Name;
        for (int index = 0; index < keys.Count; index++)
        {
            TimelineItem item = new() { Source = new KeySource(row.Name, index), Kind = TimelineKinds.Key, Start = keys[index].Time };
            item.IsSelected = chosen && _clip.SelectedKey == index;
            lane.Items.Add(item);
        }

        return lane;
    }

    private double FindDuration(ClipFile file)
    {
        if (_clip.Document.Built is { } built)
        {
            return built.Duration;
        }

        double end = 1;
        foreach (ClipFileEvent found in file.Events)
        {
            end = Math.Max(end, found.Time);
        }

        foreach (ClipFileWarp found in file.Warps)
        {
            end = Math.Max(end, found.To);
        }

        foreach (List<ClipFileKey> keys in file.Curves.Values)
        {
            foreach (ClipFileKey key in keys)
            {
                end = Math.Max(end, key.Time);
            }
        }

        return end;
    }

    private void HandleClipChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_showing)
        {
            return;
        }

        switch (e.PropertyName)
        {
            case nameof(ClipToolViewModel.SelectedEvent):
            case nameof(ClipToolViewModel.SelectedWarp):
            case nameof(ClipToolViewModel.SelectedCurve):
            case nameof(ClipToolViewModel.SelectedKey):
                Refresh();
                break;
        }
    }

    /// <summary>Shows the clip's whole length across the lanes.</summary>
    public void Frame()
    {
        Timeline.Range.Frame(0, Duration, inset: Timeline.FitInset);
        ErrorTimeline.Range.Frame(0, Duration, inset: 0);
    }

    private void HandleRangeChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TimeRange.Width))
        {
            Frame();
        }
    }

    /// <summary>The ruler scrubbed: the time follows the cursor while nothing plays.</summary>
    private void HandleTimelineChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(TimelineViewModel.Cursor) || IsPlaying || sender is not TimelineViewModel { Cursor: var cursor } || cursor == Time)
        {
            return;
        }

        MoveTo(cursor);
    }

    private void HandleTimelineSelectionChanged()
    {
        if (_showing)
        {
            return;
        }

        TimelineItem? item = Timeline.SelectedItems.FirstOrDefault();
        _showing = true;
        switch (item?.Source)
        {
            case EventSource found:
                _clip.SelectedEvent = _clip.Events.FirstOrDefault(row => row.Index == found.Index);
                break;
            case WarpSource found:
                _clip.SelectedWarp = _clip.Warps.FirstOrDefault(row => row.Index == found.Index);
                break;
            case KeySource found:
                _clip.SelectedCurve = _clip.Curves.FirstOrDefault(row => row.Name == found.Curve);
                _clip.SelectedKey = found.Index;
                break;
        }

        _showing = false;
    }

    private sealed record EventSource(int Index);

    private sealed record WarpSource(int Index);

    private sealed record KeySource(string Curve, int Index);
}
