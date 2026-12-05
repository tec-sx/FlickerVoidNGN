using System.Collections.ObjectModel;
using System.Text.Json.Serialization.Metadata;

using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.Editor.Core.Data;
using FlickerVoid.Editor.Core.Timelines;
using FlickerVoid.Engine.Animation.Clips;
using FlickerVoid.Engine.Animation.Graphs;
using FlickerVoid.Engine.Animation.Logic;
using FlickerVoid.Engine.Animation.Timelines;
using FlickerVoid.Engine.Gameplay.Tags;

using TimelineLane = FlickerVoid.Engine.Animation.Timelines.TimelineLane;

namespace FlickerVoid.Editor.Core.Setups.Timelines;

/// <summary>
/// The Clip tab of the Timelines view: the selected clip's or event's own values, its target picked from the bound entities' places
/// and its times; the timeline's own values; and its bindings.
/// </summary>
public sealed partial class SetupTimelinesViewModel
{
    /// <summary>The clip's values the Clip tab shows apart from its form: its times and its target.</summary>
    private static readonly string[] s_shownApart = ["start", "length", "blendIn", "blendOut", "curve", "target", "time", "joint", "channels"];

    private readonly Dictionary<string, TimelinePlace> _targets = new(StringComparer.Ordinal);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasClip), nameof(HasSelection))]
    public partial TimelineClip? SelectedClip { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEvent), nameof(HasSelection))]
    public partial TimelineEvent? SelectedEvent { get; private set; }

    /// <summary>The lane of what is selected, or the lane picked by its header, where a new clip goes.</summary>
    [ObservableProperty]
    public partial TimelineLane? SelectedLane { get; private set; }

    public bool HasClip => SelectedClip is not null;

    public bool HasEvent => SelectedEvent is not null;

    public bool HasSelection => HasClip || HasEvent;

    /// <summary>The selected clip as the header names it (<c>Hand.Right to Handle</c>), or the event's name.</summary>
    public string SelectionTitle
    {
        get
        {
            if (SelectedClip is { } clip)
            {
                return TimelineLabels.Name(clip);
            }

            return SelectedEvent?.Name ?? "";
        }
    }

    /// <summary>The kind of what is selected and its lane's binding (<c>Warp · Actor</c>).</summary>
    public string SelectionKind => SelectedLane is { } lane && HasSelection ? $"{TimelineLabels.Kind(lane.Kind)} · {lane.Binding}" : "";

    public string SelectionIcon => TimelineLabels.Icon(SelectedLane?.Kind ?? TimelineLaneKind.Play);

    public string SelectionTint => TimelineLabels.Tint(SelectedLane?.Kind ?? TimelineLaneKind.Play);

    /// <summary>The selected clip's or event's own values but for its times and target.</summary>
    [ObservableProperty]
    public partial DataObjectViewModel? Form { get; private set; }

    /// <summary>Whether the selected clip goes to a place: a warp, a look or a reach.</summary>
    public bool HasTarget => TargetOf(SelectedClip) is not null;

    /// <summary>The places the selected clip may go to: each binding's entity, its use point and the places on the entity it is shown with.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> TargetChoices { get; private set; } = [];

    public string? Target
    {
        get => TargetOf(SelectedClip) is { } place ? TimelineLabels.Target(place) : null;
        set
        {
            if (value is null || TargetOf(SelectedClip) is not { } place || !_targets.TryGetValue(value, out TimelinePlace? picked))
            {
                return;
            }

            if (place.Binding == picked.Binding && place.Place == picked.Place)
            {
                return;
            }

            place.Binding = picked.Binding;
            place.Place = picked.Place;
            Changed();
        }
    }

    public bool IsWarp => SelectedClip is WarpClip;

    /// <summary>The joint the selected warp bends, named as the skeleton names it; empty for the character's root.</summary>
    public string Joint
    {
        get => (SelectedClip as WarpClip)?.Joint ?? "";
        set
        {
            string joint = (value ?? "").Trim();
            if (SelectedClip is WarpClip warp && warp.Joint != joint)
            {
                warp.Joint = joint;
                Changed();
                OnPropertyChanged(nameof(SelectionTitle));
            }
        }
    }

    /// <summary>Whether the next joint clicked on the stage becomes the selected warp's joint.</summary>
    [ObservableProperty]
    public partial bool IsPickingJoint { get; set; }

    public bool IsWarpPosition
    {
        get => (SelectedClip as WarpClip)?.Channels == WarpChannels.Position;
        set => SetChannels(value, WarpChannels.Position);
    }

    public bool IsWarpBoth
    {
        get => (SelectedClip as WarpClip)?.Channels == WarpChannels.Both;
        set => SetChannels(value, WarpChannels.Both);
    }

    public bool IsWarpRotation
    {
        get => (SelectedClip as WarpClip)?.Channels == WarpChannels.Rotation;
        set => SetChannels(value, WarpChannels.Rotation);
    }

    /// <summary>The selected clip's start, or the selected event's time, in seconds.</summary>
    public double ClipStart
    {
        get => SelectedClip?.Start ?? SelectedEvent?.Time ?? 0;
        set
        {
            float start = (float)Math.Max(value, 0);
            if (SelectedClip is { } clip && clip.Start != start)
            {
                clip.Start = start;
                Changed();
            }
            else if (SelectedEvent is { } moment && moment.Time != start)
            {
                moment.Time = start;
                Changed();
            }
        }
    }

    public double ClipLength
    {
        get => SelectedClip?.Length ?? 0;
        set => SetClip(clip => clip.Length, (clip, length) => clip.Length = length, Math.Max(value, 1 / FramesPerSecond));
    }

    public double ClipBlendIn
    {
        get => SelectedClip?.BlendIn ?? 0;
        set => SetClip(clip => clip.BlendIn, (clip, blend) => clip.BlendIn = blend, Math.Max(value, 0));
    }

    public double ClipBlendOut
    {
        get => SelectedClip?.BlendOut ?? 0;
        set => SetClip(clip => clip.BlendOut, (clip, blend) => clip.BlendOut = blend, Math.Max(value, 0));
    }

    public bool IsLinear
    {
        get => SelectedClip?.Curve == FadeCurve.Linear;
        set => SetCurve(value, FadeCurve.Linear);
    }

    public bool IsEase
    {
        get => SelectedClip?.Curve == FadeCurve.Ease;
        set => SetCurve(value, FadeCurve.Ease);
    }

    /// <summary>The timeline's length, from its start to its last clip's end or its last event.</summary>
    public string LengthText => File is { } file ? TimelineLabels.Seconds(TimelineLabels.Measure(file)) : "";

    /// <summary>The tag the player holds while the timeline plays.</summary>
    public string Motion
    {
        get => File?.Motion.Name ?? "";
        set
        {
            if (value is null)
            {
                return;
            }

            string name = value.Trim();
            if (File is not { } file || file.Motion.Name == name)
            {
                return;
            }

            file.Motion = name.Length == 0 ? Tag.None : new Tag(name);
            Edited();
        }
    }

    public bool IsReturn
    {
        get => File?.AtEnd == TimelineEnd.Return;
        set => SetEnd(value, TimelineEnd.Return);
    }

    public bool IsHold
    {
        get => File?.AtEnd == TimelineEnd.Hold;
        set => SetEnd(value, TimelineEnd.Hold);
    }

    public bool CanBeCut
    {
        get => File?.CanBeCut ?? false;
        set
        {
            if (File is { } file && file.CanBeCut != value)
            {
                file.CanBeCut = value;
                Edited();
            }
        }
    }

    /// <summary>The event after which the timeline can no longer be cut, or empty.</summary>
    public string CutUntil
    {
        get => File?.CutUntil ?? "";
        set
        {
            if (value is null)
            {
                return;
            }

            string name = value;
            if (File is { } file && file.CutUntil != name)
            {
                file.CutUntil = name;
                Edited();
            }
        }
    }

    /// <summary>
    /// Nothing, then the motions the timelines and the states play and the timelines' names, in order; a new list only when they
    /// change, as a new list clears a picker's choice.
    /// </summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> MotionChoices { get; private set; } = [""];

    /// <summary>Nothing, then the timeline's events in lane order; a new list only when they change.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> CutUntilChoices { get; private set; } = [""];

    public ObservableCollection<TimelineBindingRow> Bindings { get; } = [];

    /// <summary>Adds a binding given by whoever starts the timeline.</summary>
    public void AddBinding()
    {
        if (File is not { } file)
        {
            return;
        }

        HashSet<string> taken = file.Bindings.Select(static binding => binding.Name).ToHashSet(StringComparer.Ordinal);
        file.Bindings.Add(new TimelineBinding { Name = MakeName("Binding", taken), Source = TimelineBindingSource.Given });
        ShowBindings();
        ShowPreviewBindings();
        ShowLanes();
        Edited();
    }

    /// <summary>Makes the joint clicked on the stage the selected warp's, and stops picking.</summary>
    public void PickJoint(string joint)
    {
        IsPickingJoint = false;
        Joint = joint;
        OnPropertyChanged(nameof(Joint));
    }

    /// <summary>Puts the selected clip's start and length, or the event's time, on whole frames.</summary>
    public void SnapToFrames()
    {
        if (SelectedClip is { } clip)
        {
            float start = ToFrame(clip.Start);
            float length = MathF.Max(ToFrame(clip.Length), 1 / (float)FramesPerSecond);
            if (start == clip.Start && length == clip.Length)
            {
                return;
            }

            clip.Start = start;
            clip.Length = length;
            Changed();
        }
        else if (SelectedEvent is { } moment && ToFrame(moment.Time) != moment.Time)
        {
            moment.Time = ToFrame(moment.Time);
            Changed();
        }
    }

    /// <summary>Takes a binding off the timeline with its lanes.</summary>
    public void RemoveBinding(TimelineBindingRow row)
    {
        if (File is not { } file || !file.Bindings.Remove(row.Binding))
        {
            return;
        }

        file.Lanes.RemoveAll(lane => lane.Binding == row.Binding.Name);
        Timeline.Select(null);
        SelectedLane = null;
        ShowBindings();
        ShowPreviewBindings();
        ShowLanes();
        Edited();
    }

    private void HandleSelectionChanged()
    {
        TimelineItem? item = Timeline.SelectedItems.FirstOrDefault();
        if (item?.Source is TimelineClipSource source)
        {
            SelectedClip = source.Clip;
            SelectedEvent = source.Event;
            SelectedLane = source.Lane;
        }
        else
        {
            SelectedClip = null;
            SelectedEvent = null;
        }

        MarkHeaders();
        ShowForm();
        ShowSelection();
        Refresh();
    }

    private void ShowForm()
    {
        object? selected = (object?)SelectedClip ?? SelectedEvent;
        if (selected is null || SelectedLane is not { } lane)
        {
            Form = null;
            return;
        }

        JsonTypeInfo typeInfo = _types.Options.GetTypeInfo(selected.GetType());
        string title = TimelineLabels.Kind(lane.Kind);
        string icon = TimelineLabels.Icon(lane.Kind);
        Form = new DataObjectViewModel(title, selected, typeInfo, Changed, _files, s_shownApart) { Icon = icon };
    }

    /// <summary>Shows the selected clip's values, the places it may go to and its line in the status bar.</summary>
    private void ShowSelection()
    {
        ShowTargets();
        ShowTimes();
        OnPropertyChanged(nameof(SelectionTitle));
        OnPropertyChanged(nameof(SelectionKind));
        OnPropertyChanged(nameof(SelectionIcon));
        OnPropertyChanged(nameof(SelectionTint));
        OnPropertyChanged(nameof(HasTarget));
        OnPropertyChanged(nameof(Target));
        OnPropertyChanged(nameof(IsLinear));
        OnPropertyChanged(nameof(IsEase));
        OnPropertyChanged(nameof(IsWarp));
        OnPropertyChanged(nameof(Joint));
        OnPropertyChanged(nameof(IsWarpPosition));
        OnPropertyChanged(nameof(IsWarpBoth));
        OnPropertyChanged(nameof(IsWarpRotation));
        IsPickingJoint = false;
        string status = "";
        if (SelectedClip is { } clip)
        {
            status = $"{TimelineLabels.Name(clip)}, {TimelineLabels.Span(clip.Start, clip.End)}";
        }
        else if (SelectedEvent is { } moment)
        {
            status = $"{moment.Name}, {TimelineLabels.Seconds(moment.Time)}";
        }

        StatusChanged?.Invoke(status);
    }

    private void ShowTimes()
    {
        OnPropertyChanged(nameof(ClipStart));
        OnPropertyChanged(nameof(ClipLength));
        OnPropertyChanged(nameof(ClipBlendIn));
        OnPropertyChanged(nameof(ClipBlendOut));
        OnPropertyChanged(nameof(LengthText));
        OnPropertyChanged(nameof(PositionText));
        OnPropertyChanged(nameof(TimeText));
    }

    private void ShowTargets()
    {
        _targets.Clear();
        if (TargetOf(SelectedClip) is not { } current || File is not { } file)
        {
            TargetChoices = [];
            return;
        }

        foreach (TimelineBinding binding in file.Bindings)
        {
            AddTarget(binding.Name, "");
            AddTarget(binding.Name, TimelinePlace.UsePoint);
            string entity = PreviewEntity(binding.Name);
            IReadOnlyList<string> places = entity.Length > 0 && _preview is not null ? _preview.FindPlaces(entity) : [];
            foreach (string place in places)
            {
                AddTarget(binding.Name, place);
            }
        }

        AddTarget(current.Binding, current.Place);
        if (!TargetChoices.SequenceEqual(_targets.Keys, StringComparer.Ordinal))
        {
            TargetChoices = [.. _targets.Keys];
        }
    }

    private void AddTarget(string binding, string place)
    {
        TimelinePlace target = new() { Binding = binding, Place = place };
        _targets.TryAdd(TimelineLabels.Target(target), target);
    }

    /// <summary>Shows the timeline's own values and the Clip tab's Timeline card.</summary>
    private void ShowTimeline()
    {
        OnPropertyChanged(nameof(LengthText));
        ShowChoices();
        OnPropertyChanged(nameof(Motion));
        OnPropertyChanged(nameof(IsReturn));
        OnPropertyChanged(nameof(IsHold));
        OnPropertyChanged(nameof(CanBeCut));
        OnPropertyChanged(nameof(CutUntil));
        OnPropertyChanged(nameof(TimeText));
    }

    private void ShowChoices()
    {
        SortedSet<string> motions = new(StringComparer.Ordinal);
        foreach ((string name, TimelineFile timeline) in _setup.Timelines)
        {
            motions.Add(name);
            if (timeline.Motion.Name.Length > 0)
            {
                motions.Add(timeline.Motion.Name);
            }
        }

        foreach (SetupMachine machine in _setup.Machines.Values)
        {
            motions.UnionWith(machine.States.Keys);
        }

        string[] motionChoices = ["", .. motions];
        if (!MotionChoices.SequenceEqual(motionChoices, StringComparer.Ordinal))
        {
            MotionChoices = motionChoices;
        }

        IEnumerable<string> events = File?.Lanes.SelectMany(static lane => lane.Events).Select(static moment => moment.Name) ?? [];
        string[] cutChoices = ["", .. events.Distinct(StringComparer.Ordinal)];
        if (!CutUntilChoices.SequenceEqual(cutChoices, StringComparer.Ordinal))
        {
            CutUntilChoices = cutChoices;
        }
    }

    private void ShowBindings()
    {
        Bindings.Clear();
        if (File is not { } file)
        {
            return;
        }

        foreach (TimelineBinding binding in file.Bindings)
        {
            Bindings.Add(new TimelineBindingRow(binding));
        }
    }

    /// <summary>After the Clip tab changed the selected clip or event: its lane shows it anew.</summary>
    private void Changed()
    {
        ShowLanes();
        Edited();
    }

    private void SetClip(Func<TimelineClip, float> read, Action<TimelineClip, float> write, double value)
    {
        if (SelectedClip is not { } clip)
        {
            return;
        }

        float next = (float)value;
        if (read(clip) == next)
        {
            return;
        }

        write(clip, next);
        Changed();
    }

    private static float ToFrame(float seconds) => MathF.Round(seconds * (float)FramesPerSecond) / (float)FramesPerSecond;

    private void SetChannels(bool chosen, WarpChannels channels)
    {
        if (!chosen || SelectedClip is not WarpClip warp || warp.Channels == channels)
        {
            return;
        }

        warp.Channels = channels;
        Changed();
        OnPropertyChanged(nameof(IsWarpPosition));
        OnPropertyChanged(nameof(IsWarpBoth));
        OnPropertyChanged(nameof(IsWarpRotation));
    }

    private void SetCurve(bool chosen, FadeCurve curve)
    {
        if (!chosen || SelectedClip is not { } clip || clip.Curve == curve)
        {
            return;
        }

        clip.Curve = curve;
        Changed();
    }

    private void SetEnd(bool chosen, TimelineEnd end)
    {
        if (!chosen || File is not { } file || file.AtEnd == end)
        {
            return;
        }

        file.AtEnd = end;
        Edited();
    }

    private static TimelinePlace? TargetOf(TimelineClip? clip) => clip switch
    {
        WarpClip warp => warp.Target,
        LookClip look => look.Target,
        ReachClip reach => reach.Target,
        _ => null,
    };
}
