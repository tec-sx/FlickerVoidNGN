using System.Text.Json.Serialization.Metadata;

using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.Editor.Core.Data;
using FlickerVoid.Editor.Core.Inspector;
using FlickerVoid.Engine.Audio.Mixing;
using FlickerVoid.Engine.Audio.Music;

namespace FlickerVoid.Editor.Core.Music;

/// <summary>One layer of an arrangement: its header on the lanes (name, chips, gain, mute and solo), its strip in the mixer and its cards in the Layer tab.</summary>
public sealed partial class MusicLayerViewModel : ObservableObject
{
    private static readonly string[] AllNames = ["name", "icon", "group", "clips", "fills", "tempo", "gain", "bus", "triggers", "when", "fadeIn", "fadeOut", "scatter", "everyMin", "everyMax", "nearDistance", "farDistance"];

    /// <summary>The cards of the Layer tab, each with its title, its icon and the values it holds; the gain, the bus and the icon are set elsewhere.</summary>
    private static readonly (string Title, string Icon, string[] Names)[] Cards =
    [
        ("Layer", "Layers", ["name", "group"]),
        ("Plays when asked for", "Tag", ["triggers", "when"]),
        ("Timing", "Timer", ["tempo", "fadeIn", "fadeOut"]),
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

    /// <summary>Its place among the arrangement's layers, from 0, which gives it its colour.</summary>
    [ObservableProperty]
    private int _index;

    /// <summary>Whether it is the layer the side panel shows.</summary>
    [ObservableProperty]
    private bool _isSelected;

    /// <summary>Whether the layer is heard now: playing, on, not muted and not soloed out. Its strip is faint otherwise.</summary>
    [ObservableProperty]
    private bool _isSounding;

    public MusicLayerViewModel(MusicLayer track, JsonTypeInfo typeInfo, Action edited, FindContentFiles? files, Func<float>? cueTempo = null, Func<AudioBusType>? cueBus = null, Action? gainEdited = null)
    {
        Layer = track;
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

    public MusicLayer Layer { get; }

    public IReadOnlyList<DataObjectViewModel> Forms { get; }

    public string Title => Layer.Name.Length > 0 ? Layer.Name : "Layer";

    /// <summary>The icons a layer can be shown with, the one of its kind first.</summary>
    public IReadOnlyList<string> IconChoices { get; } = [LoopIcon, "Waveform", "Drum", "Guitar", "Piano", "Trigger", "Dog", "Wind", "Music", "Bell", ScatterIcon];

    /// <summary>The name of the icon the lanes and the panel show the layer with: its own, or the one of its kind.</summary>
    public string Icon
    {
        get
        {
            if (Layer.Icon.Length > 0)
            {
                return Layer.Icon;
            }

            return IsScatter ? ScatterIcon : LoopIcon;
        }

        set
        {
            string kind = IsScatter ? ScatterIcon : LoopIcon;
            string own = value == kind ? string.Empty : value;
            if (own == Layer.Icon)
            {
                return;
            }

            Layer.Icon = own;
            OnPropertyChanged();
            _edited();
        }
    }

    /// <summary>The buses the layer can go to, by name.</summary>
    public IReadOnlyList<string> BusChoices { get; } = Buses.Select(bus => bus.ToString()).ToArray();

    /// <summary>The bus the layer goes to: its own, or the arrangement's.</summary>
    public AudioBusType Bus => Layer.Bus ?? _cueBus();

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
            if (bus == Layer.Bus)
            {
                return;
            }

            Layer.Bus = bus;
            OnPropertyChanged();
            OnPropertyChanged(nameof(BusText));
            _edited();
        }
    }

    /// <summary>Where the layer is mixed, as its panel's chip says it.</summary>
    public string BusText => $"to {BusChoice} bus";

    public bool ByRequest => Layer.IsRequested;

    /// <summary>Raised when mute or solo changes, so the editor tells the preview.</summary>
    public event Action<MusicLayerViewModel>? MixChanged;

    partial void OnMutedChanged(bool value) => MixChanged?.Invoke(this);

    partial void OnSoloedChanged(bool value) => MixChanged?.Invoke(this);

    public static double ToDecibels(float gain) => gain <= 0.0001f ? -60 : 20 * Math.Log10(gain);

    public static float FromDecibels(double decibels) => decibels <= -60 ? 0 : (float)Math.Pow(10, decibels / 20);

    /// <summary>The track's own gain in decibels, which the header's bar and the mixer's fader set.</summary>
    public double GainDb
    {
        get => ToDecibels(Layer.Gain);
        set
        {
            double clamped = Math.Clamp(value, -60, 6);
            Layer.Gain = FromDecibels(clamped);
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
            if (Layer.IsRequested)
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
            if (Layer.Triggers.Count > 0)
            {
                return string.Join(", ", Layer.Triggers.Select(trigger => trigger.Name));
            }

            string hours = Hours;
            return hours.Length > 0 ? hours : "Always";
        }
    }

    /// <summary>Where the layer plays: "on request", the cues it has clips in, "in every cue", or "no clips".</summary>
    public string CuesText { get; private set; } = string.Empty;

    private string Hours
    {
        get
        {
            IReadOnlyList<HourSpan> spans = LayerHours.GetHours(Layer.When);
            return LayerHours.Describe(spans);
        }
    }

    /// <summary>Whether its clips are played at another tempo than the arrangement's, so they are stretched.</summary>
    public bool IsStretched => Layer.Tempo > 0 && _cueTempo() > 0 && Math.Abs(Layer.Tempo - _cueTempo()) > 0.01f;

    public bool IsScatter => Layer.Scatter.Length > 0;

    /// <summary>Reads the layer again after the arrangement changed: its name, kind, routing, chips and gain.</summary>
    public void Refresh(MusicArrangement arrangement)
    {
        CuesText = DescribeCues(arrangement);
        OnPropertyChanged(nameof(CuesText));
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(ByRequest));
        OnPropertyChanged(nameof(IsScatter));
        OnPropertyChanged(nameof(Icon));
        OnPropertyChanged(nameof(BusChoice));
        OnPropertyChanged(nameof(BusText));
        OnPropertyChanged(nameof(PlaysIcon));
        OnPropertyChanged(nameof(PlaysText));
        OnPropertyChanged(nameof(IsStretched));
        OnPropertyChanged(nameof(GainDb));
        OnPropertyChanged(nameof(GainText));
    }

    private string DescribeCues(MusicArrangement arrangement)
    {
        if (Layer.IsRequested)
        {
            return "on request";
        }

        if (IsScatter)
        {
            return "scattered";
        }

        if (Layer.Clips.Count == 0)
        {
            return "no clips";
        }

        if (arrangement.Cues.Count == 0)
        {
            return string.Empty;
        }

        List<string> cues = [.. arrangement.Cues.Where(cue => Arrangements.ArrangementTimeline.SoundsIn(Layer, cue)).Select(cue => cue.Name)];
        if (cues.Count == arrangement.Cues.Count)
        {
            return "in every cue";
        }

        return string.Join(", ", cues);
    }
}
