using System.Collections.ObjectModel;
using System.Text.Json.Serialization.Metadata;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FlickerVoid.EditorLegacy.Core.Data;
using FlickerVoid.EditorLegacy.Core.Inspector;
using FlickerVoid.EngineLegacy.Audio.Music;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EditorLegacy.Core.Music.Arrangements;

/// <summary>
/// The Cue tab: a cue's name (renaming it renames its fills), colour, start and length, the tags that trigger it and which music
/// areas ask for them, how it comes in and goes out with the fills each layer plays there, Trigger now and Remove cue.
/// </summary>
public sealed partial class CueViewModel : ObservableObject
{
    private readonly MusicArrangement _arrangement;
    private readonly string _title;
    private readonly Action _edited;
    private readonly Action<MusicCue> _trigger;
    private readonly Func<MusicCue, Task> _remove;
    private readonly IReadOnlyList<MusicAreaAsks> _areas;

    public CueViewModel(MusicCue cue, MusicArrangement arrangement, string title, JsonTypeInfo cueType, Action edited, Action<MusicCue> trigger, Func<MusicCue, Task> remove, IReadOnlyList<MusicAreaAsks> areas, FindContentFiles? files = null)
    {
        Cue = cue;
        _arrangement = arrangement;
        _title = title;
        _edited = edited;
        _trigger = trigger;
        _remove = remove;
        _areas = areas;
        string[] hidden = ["name", "color", "bar", "bars", "leave", "enter"];
        Triggers = new DataObjectViewModel("Triggered by", cue, cueType, Edited, files, hidden) { Icon = "Tag" };
        Refresh();
    }

    public MusicCue Cue { get; }

    /// <summary>The cue's tags, as the inspector's tag field edits them.</summary>
    public DataObjectViewModel Triggers { get; }

    public ObservableCollection<CueFillToggle> FillIns { get; } = [];

    public ObservableCollection<CueFillToggle> FillOuts { get; } = [];

    public bool HasFillIns => FillIns.Count > 0;

    public bool HasFillOuts => FillOuts.Count > 0;

    public IReadOnlyList<CueColor> Colors => CuePalette.Colors;

    public IReadOnlyList<string> EnterChoices { get; } = ["Its first bar", "The same place"];

    public IReadOnlyList<string> LeaveChoices { get; } = ["On any bar", "On a phrase", "At the end of the pass"];

    /// <summary>Where the cue is, under its name in the panel's header: "Street / cue 2 / bars 10 to 13".</summary>
    public string Place
    {
        get
        {
            int index = _arrangement.Cues.IndexOf(Cue) + 1;
            int first = (int)Cue.Bar;
            int last = (int)Math.Ceiling(Cue.Bar + Cue.Bars) - 1;
            return $"{_title} / cue {index} / bars {first} to {last}";
        }
    }

    /// <summary>What the preview does with it now: "playing", "queued", or empty.</summary>
    [ObservableProperty]
    public partial string StateText { get; set; } = string.Empty;

    public string Name
    {
        get => Cue.Name;
        set
        {
            string name = value.Trim();
            if (name.Length == 0 || name == Cue.Name)
            {
                return;
            }

            foreach (MusicLayer layer in _arrangement.Layers)
            {
                foreach (MusicFill fill in layer.Fills.Where(fill => IsOwn(fill)))
                {
                    fill.Cue = name;
                }
            }

            Cue.Name = name;
            Edited();
        }
    }

    public CueColor Color
    {
        get => CuePalette.Nearest(Cue.Color);
        set
        {
            if (value is null || value == Color)
            {
                return;
            }

            Cue.Color = value.Value;
            Edited();
        }
    }

    /// <summary>The bar it starts on, from 1; it can't be moved onto another cue.</summary>
    public decimal StartsAt
    {
        get => (decimal)Cue.Bar;
        set
        {
            double bar = Math.Max(1, (double)value);
            if (bar == Cue.Bar || Overlaps(bar, Cue.Bars))
            {
                OnPropertyChanged();
                return;
            }

            Cue.Bar = bar;
            _arrangement.Cues.Sort((a, b) => a.Bar.CompareTo(b.Bar));
            Edited();
        }
    }

    public decimal Length
    {
        get => (decimal)Cue.Bars;
        set
        {
            double bars = Math.Max(0.25, (double)value);
            if (bars == Cue.Bars || Overlaps(Cue.Bar, bars))
            {
                OnPropertyChanged();
                return;
            }

            Cue.Bars = bars;
            Edited();
        }
    }

    public string Enter
    {
        get => EnterChoices[(int)Cue.Enter];
        set
        {
            int index = EnterChoices.ToList().IndexOf(value);
            if (index < 0 || index == (int)Cue.Enter)
            {
                return;
            }

            Cue.Enter = (MusicCueEnter)index;
            Edited();
        }
    }

    public string Leave
    {
        get => LeaveChoices[(int)Cue.Leave];
        set
        {
            int index = LeaveChoices.ToList().IndexOf(value);
            if (index < 0 || index == (int)Cue.Leave)
            {
                return;
            }

            Cue.Leave = (MusicCueLeave)index;
            Edited();
        }
    }

    /// <summary>What triggers it in the game: the music areas asking for its tags, and the cue it goes back to, their names in **bold**.</summary>
    public string TriggeredText
    {
        get
        {
            string back = _arrangement.Cues.Count > 0 && _arrangement.Cues[0] != Cue ? $"**{_arrangement.Cues[0].Name}**" : "the first cue";
            if (Cue.Triggers.Count == 0)
            {
                if (_arrangement.Cues.Count > 0 && _arrangement.Cues[0] == Cue)
                {
                    return "No tags: it plays when nothing asks for another cue, as the arrangement's first.";
                }

                return "No tags: only a trigger here or a script plays it.";
            }

            List<string> askers = [];
            foreach (MusicAreaAsks area in _areas)
            {
                if (area.Asks.Any(ask => Cue.IsAskedBy(new Tag(ask))))
                {
                    askers.Add(area.Scene.Length > 0 ? $"**{area.Name}** in {area.Scene}" : $"**{area.Name}**");
                }
            }

            string asked = askers.Count > 0 ? $" Asked by {string.Join(", ", askers)}." : " No music area of the open scene asks for it.";
            return $"An area or a script asks for the tag and this cue is queued.{asked} When nothing asks any more, the arrangement goes back to {back}.";
        }
    }

    public string FillInText => "A fill-in plays over the last bar of the cue being left, then this one starts on the beat.";

    public string FillOutText => "A fill-out plays over the first bar of the next cue, for layers that stop there.";

    /// <summary>Reads the cue again after the arrangement changed elsewhere.</summary>
    public void Refresh()
    {
        FillIns.Clear();
        FillOuts.Clear();
        foreach (MusicLayer layer in _arrangement.Layers)
        {
            AddToggle(layer, MusicFillKind.In, FillIns);
            AddToggle(layer, MusicFillKind.Out, FillOuts);
        }

        OnPropertyChanged(string.Empty);
    }

    public void Show(CuePlayState state)
    {
        if (IsNamed(state.Live))
        {
            StateText = "playing";
        }
        else if (IsNamed(state.Queued))
        {
            StateText = "queued";
        }
        else
        {
            StateText = string.Empty;
        }
    }

    [RelayCommand]
    private void TriggerNow() => _trigger(Cue);

    [RelayCommand]
    private Task Remove() => _remove(Cue);

    [RelayCommand]
    private void ToggleFill(CueFillToggle toggle)
    {
        MusicLayer layer = toggle.Layer;
        if (toggle.IsOn)
        {
            layer.Fills.RemoveAll(fill => IsOwn(fill) && fill.Kind == toggle.Kind);
        }
        else
        {
            layer.Fills.Add(new MusicFill { Cue = Cue.Name, Kind = toggle.Kind, Sound = toggle.Sound });
        }

        Edited();
    }

    /// <summary>
    /// A toggle for each layer with a fill of the kind: on when it plays one at this cue, off when it has one only elsewhere and
    /// clips in this cue; the first is labelled.
    /// </summary>
    private void AddToggle(MusicLayer layer, MusicFillKind kind, ObservableCollection<CueFillToggle> toggles)
    {
        MusicFill? own = layer.Fills.FirstOrDefault(fill => IsOwn(fill) && fill.Kind == kind);
        MusicFill? any = own ?? layer.Fills.LastOrDefault(fill => fill.Kind == kind);
        if (any is null || (own is null && !PlaysIn(layer)))
        {
            return;
        }

        string label = string.Empty;
        if (toggles.Count == 0)
        {
            label = kind == MusicFillKind.In ? "Fill-ins" : "Fill-outs";
        }

        toggles.Add(new CueFillToggle(layer, kind, any.Sound, own is not null) { Label = label });
    }

    private bool PlaysIn(MusicLayer layer) => layer.Clips.Any(clip => clip.Bar < Cue.Bar + Cue.Bars && Cue.Bar < clip.Bar + clip.Bars);

    private bool Overlaps(double bar, double bars)
    {
        foreach (MusicCue other in _arrangement.Cues)
        {
            if (other != Cue && bar < other.Bar + other.Bars && other.Bar < bar + bars)
            {
                return true;
            }
        }

        return false;
    }

    private bool IsOwn(MusicFill fill) => string.Equals(fill.Cue, Cue.Name, StringComparison.OrdinalIgnoreCase);

    private bool IsNamed(string? name) => name is not null && string.Equals(Cue.Name, name, StringComparison.OrdinalIgnoreCase);

    private void Edited()
    {
        _edited();
        Refresh();
    }
}
