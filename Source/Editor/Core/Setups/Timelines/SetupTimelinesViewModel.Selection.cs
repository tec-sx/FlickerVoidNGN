using Straylight.Editor.Core.Setups.Files;
using System.Collections.ObjectModel;
using System.Text.Json.Serialization.Metadata;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Core.Data;
using Straylight.Editor.Core.Timelines;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Graphs.Nodes;
using Straylight.Framework.Gameplay.Animation.Logic;
using Straylight.Extensions.Gameplay.Character;
using Straylight.Framework.Gameplay.Animation.Timelines;
using Straylight.Framework.Rules;

using TimelineLane = Straylight.Framework.Gameplay.Animation.Timelines.TimelineLane;

namespace Straylight.Editor.Core.Setups.Timelines;

/// <summary>
/// The Clip tab of the Timelines view: the selected clip's or event's own values, its target picked from the bound entities' places
/// and its times; the timeline's own values; and its bindings.
/// </summary>
public sealed partial class SetupTimelinesViewModel
{
    /// <summary>The clip's values the Clip tab shows apart from its form: its times and its target.</summary>
    private static readonly string[] s_shownApart = ["start", "length", "blendIn", "blendOut", "curve", "target", "time", "joint", "channels", "limb", "turn"];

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

    /// <summary>
    /// The places the selected clip may go to: each binding's roles (its reach, where the stance stands, the entity itself), targets
    /// first and the player last, then the joints of the bindings shown as characters, then the entities nested under the stand-ins.
    /// </summary>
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

    public bool IsReach => SelectedClip is ReachClip;

    /// <summary>The limb the selected reach reaches with.</summary>
    public string ReachLimb
    {
        get => (SelectedClip as ReachClip)?.Limb ?? "";
        set
        {
            string limb = (value ?? "").Trim();
            if (SelectedClip is ReachClip reach && value is not null && reach.Limb != limb)
            {
                reach.Limb = limb;
                Changed();
            }
        }
    }

    /// <summary>Whether the selected reach turns the limb's end with its place, or keeps the end's own angle.</summary>
    public bool Turn
    {
        get => (SelectedClip as ReachClip)?.Turn ?? false;
        set
        {
            if (SelectedClip is ReachClip reach && reach.Turn != value)
            {
                reach.Turn = value;
                Changed();
            }
        }
    }

    /// <summary>The limbs a reach may reach with: those the setup has a limbIk node for first, then the rest of the player's.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> LimbChoices { get; private set; } = [];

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
        get => File is null ? "" : SetupTags.Name(File.Motion);
        set
        {
            if (value is null)
            {
                return;
            }

            string name = value.Trim();
            if (File is not { } file || SetupTags.Name(file.Motion) == name)
            {
                return;
            }

            file.Motion = name.Length == 0 ? Tag.None : SetupTags.Get(name);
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

    /// <summary>The Bindings card's chosen row, whose name, source and what it takes are edited under the list.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBinding), nameof(BindingName), nameof(BindingSource), nameof(IsPlayerBinding), nameof(IsTargetBinding), nameof(IsNamedBinding), nameof(BindingAccepts), nameof(BindingEntity))]
    public partial TimelineBindingRow? SelectedBinding { get; set; }

    public bool HasBinding => SelectedBinding is not null;

    /// <summary>The chosen binding's name; a new one, unless empty or taken, renames it in every lane, place, attach clip and the stance.</summary>
    public string BindingName
    {
        get => SelectedBinding?.Name ?? "";
        set
        {
            string name = (value ?? "").Trim();
            if (SelectedBinding is not { } row || File is not { } file || name.Length == 0 || file.Bindings.Any(binding => binding.Name == name))
            {
                OnPropertyChanged();
                return;
            }

            RenameBinding(file, row.Binding, name);
        }
    }

    public TimelineBindingSource BindingSource
    {
        get => SelectedBinding?.Binding.Source ?? TimelineBindingSource.Named;
        set
        {
            if (SelectedBinding is not { } row || row.Binding.Source == value)
            {
                return;
            }

            TimelineBinding binding = row.Binding;
            binding.Source = value;
            if (value != TimelineBindingSource.Target)
            {
                binding.Accepts = Tag.None;
            }

            if (value != TimelineBindingSource.Named)
            {
                binding.Entity = "";
            }

            BindingsEdited(binding);
        }
    }

    public bool IsPlayerBinding
    {
        get => BindingSource == TimelineBindingSource.Player && HasBinding;
        set => SetSource(value, TimelineBindingSource.Player);
    }

    public bool IsTargetBinding
    {
        get => BindingSource == TimelineBindingSource.Target && HasBinding;
        set => SetSource(value, TimelineBindingSource.Target);
    }

    public bool IsNamedBinding
    {
        get => BindingSource == TimelineBindingSource.Named && HasBinding;
        set => SetSource(value, TimelineBindingSource.Named);
    }

    /// <summary>The kind of interactable a target binding accepts (<c>Interactable.Door</c>); empty for any.</summary>
    public string BindingAccepts
    {
        get => SelectedBinding is null ? "" : SetupTags.Name(SelectedBinding.Binding.Accepts);
        set
        {
            if (value is null || SelectedBinding is not { } row)
            {
                return;
            }

            string name = value.Trim();
            if (SetupTags.Name(row.Binding.Accepts) == name)
            {
                return;
            }

            row.Binding.Accepts = name.Length == 0 ? Tag.None : SetupTags.Get(name);
            BindingsEdited(row.Binding);
        }
    }

    /// <summary>The level's entity a named binding names.</summary>
    public string BindingEntity
    {
        get => SelectedBinding?.Binding.Entity ?? "";
        set
        {
            if (value is null || SelectedBinding is not { } row)
            {
                return;
            }

            string name = value.Trim();
            if (row.Binding.Entity == name)
            {
                return;
            }

            row.Binding.Entity = name;
            BindingsEdited(row.Binding);
        }
    }

    /// <summary>Adds a binding: what the timeline is played toward when it has none, else an entity of the level found by name.</summary>
    public void AddBinding()
    {
        if (File is not { } file)
        {
            return;
        }

        HashSet<string> taken = file.Bindings.Select(static binding => binding.Name).ToHashSet(StringComparer.Ordinal);
        bool hasTarget = file.Bindings.Any(static binding => binding.Source == TimelineBindingSource.Target);
        TimelineBindingSource source = hasTarget ? TimelineBindingSource.Named : TimelineBindingSource.Target;
        TimelineBinding added = new() { Name = MakeName("Binding", taken), Source = source };
        file.Bindings.Add(added);
        BindingsEdited(added);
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
        BindingsEdited(null);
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
        OnPropertyChanged(nameof(IsReach));
        OnPropertyChanged(nameof(ReachLimb));
        OnPropertyChanged(nameof(Turn));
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

        List<TimelineBinding> bindings = [.. file.Bindings.OrderBy(static binding => RankOf(binding.Source))];
        foreach (TimelineBinding binding in bindings)
        {
            AddRoles(file, binding);
        }

        foreach (TimelineBinding binding in bindings)
        {
            IReadOnlyList<string> joints = _figures.GetValueOrDefault(binding.Name) ?? [];
            foreach (string joint in joints)
            {
                AddTarget(binding.Name, joint);
            }
        }

        foreach (TimelineBinding binding in bindings)
        {
            foreach (string place in FindPlaces(binding.Name))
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

    /// <summary>Lists a binding's roles: its reach (but the player's), where the stance stands when it stands before it, and the entity itself.</summary>
    private void AddRoles(TimelineFile file, TimelineBinding binding)
    {
        if (binding.Source != TimelineBindingSource.Player)
        {
            AddTarget(binding.Name, TimelinePlace.Reach);
        }

        if (TimelineStances.Get(file)?.At.Binding == binding.Name)
        {
            AddTarget(binding.Name, TimelineStances.Stand);
        }

        AddTarget(binding.Name, "");
    }

    /// <summary>Targets first, named entities next, the player last.</summary>
    private static int RankOf(TimelineBindingSource source) => source switch
    {
        TimelineBindingSource.Target => 0,
        TimelineBindingSource.Named => 1,
        _ => 2,
    };

    /// <summary>The names of the entities nested under the binding's stand-in.</summary>
    private IReadOnlyList<string> FindPlaces(string binding)
    {
        if (_preview is null || PreviewEntity(binding) is not { } entity)
        {
            return [];
        }

        return _preview.FindPlaces(entity);
    }

    private void AddTarget(string binding, string place)
    {
        TimelinePlace target = new() { Binding = binding, Place = place };
        _targets.TryAdd(TimelineLabels.Target(target), target);
    }

    /// <summary>The limbs the setup has a limbIk node for, then the rest of the player's, in a new list only when they change.</summary>
    private void ShowLimbs()
    {
        IEnumerable<string> reached = _setup.Nodes.OfType<LimbIkNode>().Select(static node => node.Limb).Where(static limb => limb.Length > 0);
        string[] limbs = [.. reached.Concat(_limbs).Distinct(StringComparer.Ordinal)];
        if (!LimbChoices.SequenceEqual(limbs, StringComparer.Ordinal))
        {
            LimbChoices = limbs;
        }
    }

    /// <summary>Renames a binding in the timeline's bindings, lanes, places, attach clips, stance and stand-ins.</summary>
    private void RenameBinding(TimelineFile file, TimelineBinding binding, string name)
    {
        string old = binding.Name;
        binding.Name = name;
        foreach (TimelineLane lane in file.Lanes)
        {
            if (lane.Binding == old)
            {
                lane.Binding = name;
            }

            foreach (TimelineClip clip in lane.Clips)
            {
                if (TargetOf(clip) is { } place && place.Binding == old)
                {
                    place.Binding = name;
                }

                if (clip is AttachClip attach && attach.Item == old)
                {
                    attach.Item = name;
                }
            }
        }

        if (TimelineStances.Get(file)?.At is { } at && at.Binding == old)
        {
            at.Binding = name;
        }

        if (_folded.Remove(old))
        {
            _folded.Add(name);
        }

        if (_standIns.Get(_path, Chosen, old) is { } kept)
        {
            _standIns.Set(_path, Chosen, name, kept);
        }

        BindingsEdited(binding);
    }

    /// <summary>After the Bindings card changed the bindings: they, the preview's pickers and the lanes show anew, the binding chosen.</summary>
    private void BindingsEdited(TimelineBinding? chosen)
    {
        ShowBindings();
        SelectedBinding = Bindings.FirstOrDefault(row => row.Binding == chosen);
        ShowPreviewBindings();
        ShowLanes();
        Edited();
    }

    private void SetSource(bool chosen, TimelineBindingSource source)
    {
        if (chosen)
        {
            BindingSource = source;
        }
    }

    /// <summary>Shows the timeline's own values and the Clip tab's Timeline card.</summary>
    private void ShowTimeline()
    {
        OnPropertyChanged(nameof(LengthText));
        ShowChoices();
        ShowStance();
        ShowLimbs();
        OnPropertyChanged(nameof(CanAddUse));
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
            if (SetupTags.Name(timeline.Motion).Length > 0)
            {
                motions.Add(SetupTags.Name(timeline.Motion));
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

    /// <summary>Lists the timeline's bindings in the Bindings card, keeping the chosen one chosen.</summary>
    private void ShowBindings()
    {
        TimelineBinding? chosen = SelectedBinding?.Binding;
        Bindings.Clear();
        if (File is not { } file)
        {
            SelectedBinding = null;
            return;
        }

        foreach (TimelineBinding binding in file.Bindings)
        {
            Bindings.Add(new TimelineBindingRow(binding));
        }

        SelectedBinding = Bindings.FirstOrDefault(row => row.Binding == chosen);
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
