using System.Text.Json.Serialization.Metadata;

using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.Editor.Core.Data;
using FlickerVoid.Editor.Core.Inspector;
using FlickerVoid.Engine.Audio.Mixing;
using FlickerVoid.Engine.Audio.Music;

namespace FlickerVoid.Editor.Core.Music;

/// <summary>One layer of an arrangement as a lane: its clips on the grid, and its values in cards for the side panel.</summary>
public sealed partial class MusicTrackViewModel : ObservableObject
{
    private static readonly string[] AllNames = ["name", "icon", "group", "clips", "fills", "tempo", "gain", "bus", "triggers", "when", "fadeIn", "fadeOut", "scatter", "everyMin", "everyMax", "nearDistance", "farDistance"];

    /// <summary>The cards of the Layer tab, each with its title, its icon and the values it holds; the gain, the bus and the icon are set elsewhere.</summary>
    private static readonly (string Title, string Icon, string[] Names)[] Cards =
    [
        ("Layer", "Layers", ["name"]),
        ("Plays when asked for", "Tag", ["triggers", "when"]),
        ("Clips", "Clip", ["clips", "fills", "tempo", "group"]),
        ("Timing", "Timer", ["fadeIn", "fadeOut"]),
        ("Scatter", "Scatter", ["scatter", "everyMin", "everyMax"]),
        ("Where", "Where", ["nearDistance", "farDistance"]),
    ];

    /// <summary>The buses a layer can be mixed on; the master carries them all.</summary>
    private static readonly AudioBusType[] Buses = [AudioBusType.Music, AudioBusType.Ambience, AudioBusType.Effects, AudioBusType.Dialogue, AudioBusType.Interface];

    private const string LoopIcon = "Clip";

    private const string ScatterIcon = "Scatter";

    private readonly Action _edited;

    /// <summary>Told of a gain change, which the playing music follows without starting again.</summary>
    private readonly Action _gainEdited;
    private readonly Func<float> _cueTempo;
    private readonly Func<AudioBusType> _cueBus;
    private readonly Func<string> _firstCue;

    [ObservableProperty]
    private bool _muted;

    [ObservableProperty]
    private bool _soloed;

    /// <summary>The loudest sample the track put out lately, 0 to 1, falling away between ticks; drawn as its meter.</summary>
    [ObservableProperty]
    private double _level;

    /// <summary>The loudest sample since the holds were last cleared, drawn as a line over the meter.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsClipped))]
    private double _peakHold;

    [ObservableProperty]
    private IReadOnlyList<ArrangementClip> _clips = [];

    [ObservableProperty]
    private TrackLengths _lengths;

    /// <summary>Its place among the arrangement's layers, from 0, which gives it its colour.</summary>
    [ObservableProperty]
    private int _index;

    /// <summary>Whether it is the layer the side panel shows.</summary>
    [ObservableProperty]
    private bool _isSelected;

    /// <summary>Whether the layer is heard now: playing, on, not muted and not soloed out. Its strip is faint otherwise.</summary>
    [ObservableProperty]
    private bool _isSounding;

    public MusicTrackViewModel(MusicLayer track, JsonTypeInfo typeInfo, Action edited, FindContentFiles? files, Func<float>? cueTempo = null, Func<AudioBusType>? cueBus = null, Action? gainEdited = null, Func<string>? firstCue = null)
    {
        Track = track;
        _firstCue = firstCue ?? (() => string.Empty);
        _edited = edited;
        _gainEdited = gainEdited ?? edited;
        _cueTempo = cueTempo ?? (() => 0);
        _cueBus = cueBus ?? (() => AudioBusType.Music);
        List<DataObjectViewModel> forms = [];
        foreach ((string title, string icon, string[] names) in Cards)
        {
            string[] hidden = AllNames.Where(name => !names.Contains(name)).ToArray();
            forms.Add(new DataObjectViewModel(title, track, typeInfo, edited, files, hidden) { Icon = icon });
        }

        Forms = forms;
    }

    public MusicLayer Track { get; }

    /// <summary>The sound of the layer's first clip, which the lanes loop; setting it makes the clip when there is none, and empty removes the clips.</summary>
    public string Loop
    {
        get => Track.Clips.Count > 0 ? Track.Clips[0].Sound : string.Empty;
        set
        {
            if (value.Length == 0)
            {
                Track.Clips.Clear();
            }
            else if (Track.Clips.Count == 0)
            {
                Track.Clips.Add(new MusicClip { Sound = value });
            }
            else
            {
                Track.Clips[0].Sound = value;
            }
        }
    }

    /// <summary>The bars the first clip fills, its file repeating through them.</summary>
    public double LoopBars
    {
        get => Track.Clips.Count > 0 ? Track.Clips[0].Bars : 0;
        set
        {
            if (Track.Clips.Count > 0)
            {
                Track.Clips[0].Bars = value;
            }
        }
    }

    /// <summary>The sound of the layer's fill of a kind at the arrangement's first cue, the one the lanes show; empty for none.</summary>
    public string GetFill(MusicFillKind kind) => Track.FindFill(_firstCue(), kind)?.Sound ?? string.Empty;

    /// <summary>Sets the layer's fill of a kind at the arrangement's first cue; empty removes it.</summary>
    public void SetFill(MusicFillKind kind, string sound)
    {
        string cue = _firstCue();
        Track.Fills.RemoveAll(fill => fill.Kind == kind && string.Equals(fill.Cue, cue, StringComparison.OrdinalIgnoreCase));
        if (sound.Length > 0)
        {
            Track.Fills.Add(new MusicFill { Cue = cue, Kind = kind, Sound = sound });
        }
    }

    public IReadOnlyList<DataObjectViewModel> Forms { get; }

    public string Title => Track.Name.Length > 0 ? Track.Name : "Layer";

    /// <summary>The icons a layer can be shown with, the one of its kind first.</summary>
    public IReadOnlyList<string> IconChoices { get; } = [LoopIcon, "Waveform", "Drum", "Guitar", "Piano", "Trigger", "Dog", "Wind", "Music", "Bell", ScatterIcon];

    /// <summary>The name of the icon the lanes and the panel show the layer with: its own, or the one of its kind.</summary>
    public string Icon
    {
        get
        {
            if (Track.Icon.Length > 0)
            {
                return Track.Icon;
            }

            return IsScatter ? ScatterIcon : LoopIcon;
        }

        set
        {
            string kind = IsScatter ? ScatterIcon : LoopIcon;
            string own = value == kind ? string.Empty : value;
            if (own == Track.Icon)
            {
                return;
            }

            Track.Icon = own;
            OnPropertyChanged();
            _edited();
        }
    }

    /// <summary>The buses the layer can go to, by name.</summary>
    public IReadOnlyList<string> BusChoices { get; } = Buses.Select(bus => bus.ToString()).ToArray();

    /// <summary>The bus the layer goes to: its own, or the arrangement's.</summary>
    public AudioBusType Bus => Track.Bus ?? _cueBus();

    /// <summary>The bus the layer goes to. The arrangement's own is not written to the layer, so it follows the arrangement.</summary>
    public string BusChoice
    {
        get => Bus.ToString();
        set
        {
            if (!Enum.TryParse(value, out AudioBusType named) || !Buses.Contains(named))
            {
                return;
            }

            AudioBusType? bus = named == _cueBus() ? null : named;
            if (bus == Track.Bus)
            {
                return;
            }

            Track.Bus = bus;
            OnPropertyChanged();
            OnPropertyChanged(nameof(BusText));
            _edited();
        }
    }

    /// <summary>Where the layer is mixed, as its panel's chip says it.</summary>
    public string BusText => $"to {BusChoice} bus";

    public bool ByRequest => Track.IsRequested;

    /// <summary>Raised when mute or solo changes, so the editor tells the preview.</summary>
    public event Action<MusicTrackViewModel>? MixChanged;

    partial void OnMutedChanged(bool value) => MixChanged?.Invoke(this);

    partial void OnSoloedChanged(bool value) => MixChanged?.Invoke(this);

    public static double ToDecibels(float gain) => gain <= 0.0001f ? -60 : 20 * Math.Log10(gain);

    public static float FromDecibels(double decibels) => decibels <= -60 ? 0 : (float)Math.Pow(10, decibels / 20);

    /// <summary>The track's own gain in decibels, which the header's bar and the mixer's fader set.</summary>
    public double GainDb
    {
        get => ToDecibels(Track.Gain);
        set
        {
            double clamped = Math.Clamp(value, -60, 6);
            Track.Gain = FromDecibels(clamped);
            OnPropertyChanged();
            OnPropertyChanged(nameof(GainText));
            _gainEdited();
        }
    }

    public string GainText => $"{GainDb:0.0}";

    /// <summary>Whether the held peak reached full scale, which turns the hold's line red.</summary>
    public bool IsClipped => PeakHold >= 1;


    /// <summary>The name of the icon for when the layer plays: asked for, in some hours of the day, or always.</summary>
    public string PlaysIcon
    {
        get
        {
            if (Track.IsRequested)
            {
                return "Tag";
            }

            return Hours.Length > 0 ? "Clock" : "Always";
        }
    }

    /// <summary>When the layer plays: the tags that ask for it, the hours it keeps, or always.</summary>
    public string PlaysText
    {
        get
        {
            if (Track.Triggers.Count > 0)
            {
                return string.Join(", ", Track.Triggers.Select(trigger => trigger.Name));
            }

            string hours = Hours;
            return hours.Length > 0 ? hours : "Always";
        }
    }

    /// <summary>How the layer comes in: thrown about, with nothing to loop, or on a line of the grid; empty where the arrangement has no grid.</summary>
    public string StartText
    {
        get
        {
            if (IsScatter)
            {
                return "scattered";
            }

            if (Track.Clips.Count == 0)
            {
                return "no clips";
            }

            if (_cueTempo() <= 0)
            {
                return string.Empty;
            }

            return "Bar";
        }
    }

    private string Hours
    {
        get
        {
            IReadOnlyList<RehearsalSpan> spans = MusicPlan.GetHours(Track.When);
            return DescribeHours(spans);
        }
    }

    /// <summary>The hours of the day a layer keeps, in words; empty for the whole day.</summary>
    public static string DescribeHours(IReadOnlyList<RehearsalSpan> spans)
    {
        double day = MusicPlan.DayHours;
        if (spans.Count == 0)
        {
            return "Never";
        }

        if (spans.Count == 1)
        {
            RehearsalSpan span = spans[0];
            if (span.On <= 0 && span.Off >= day)
            {
                return string.Empty;
            }

            if (span.Off >= day)
            {
                return $"From {WordHour(span.On)}";
            }

            if (span.On <= 0)
            {
                return $"Until {WordHour(span.Off)}";
            }

            return $"{WordHour(span.On)} to {WordHour(span.Off)}";
        }

        if (spans.Count == 2 && spans[0].On <= 0 && spans[1].Off >= day)
        {
            return $"{WordHour(spans[1].On)} to {WordHour(spans[0].Off)}";
        }

        return "Some hours";
    }

    private static string WordHour(double hour) => $"{(int)hour:00}:00";

    /// <summary>Whether its clips are played at another tempo than the arrangement's, so they are stretched.</summary>
    public bool IsStretched => Track.Tempo > 0 && _cueTempo() > 0 && Math.Abs(Track.Tempo - _cueTempo()) > 0.01f;

    public bool IsScatter => Track.Scatter.Length > 0;

    public void Refresh(MusicArrangement cue, ClipCatalog catalog, IReadOnlyList<RehearsalSpan> spans, double totalBars)
    {
        Lengths = MusicPlan.Measure(cue, Track, catalog);
        Clips = MusicPlan.Plan(cue, Track, Lengths, spans, totalBars);
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(ByRequest));
        OnPropertyChanged(nameof(IsScatter));
        OnPropertyChanged(nameof(Icon));
        OnPropertyChanged(nameof(BusChoice));
        OnPropertyChanged(nameof(BusText));
        OnPropertyChanged(nameof(PlaysIcon));
        OnPropertyChanged(nameof(PlaysText));
        OnPropertyChanged(nameof(StartText));
        OnPropertyChanged(nameof(IsStretched));
        OnPropertyChanged(nameof(GainDb));
        OnPropertyChanged(nameof(GainText));
    }
}
