using System.Globalization;
using System.Text.Json.Serialization.Metadata;

using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.Editor.Core.Data;
using FlickerVoid.Editor.Core.Inspector;
using FlickerVoid.Engine.Audio.Mixing;
using FlickerVoid.Engine.Audio.Music;
using FlickerVoid.Engine.Gameplay.Tags;

namespace FlickerVoid.Editor.Core.Music;

/// <summary>One layer of an arrangement: its header on the lanes (name, chips, gain, mute and solo), its strip in the mixer and its cards in the Layer tab.</summary>
public sealed partial class MusicLayerViewModel : ObservableObject
{
    private static readonly string[] AllNames = ["name", "icon", "group", "fillGroup", "clips", "fills", "tempo", "gain", "bus", "triggers", "when", "fadeIn", "fadeOut", "scatters", "scatterSounds", "scatterOrder", "scatterSeed", "everyMin", "everyMax", "nearDistance", "farDistance"];

    /// <summary>
    /// The cards of the Layer tab after its own Layer, Plays when asked for and Routing cards, each with its title, its icon and the
    /// values it holds; the gain, the bus and the icon are set elsewhere.
    /// </summary>
    private static readonly (string Title, string Icon, string[] Names)[] Cards =
    [
        ("Plays only when", "Branch", ["when"]),
        ("Timing", "Timer", ["tempo", "fadeIn", "fadeOut"]),
    ];

    /// <summary>The Scatter card's values under its switch; the seed only for a random order.</summary>
    private static readonly string[] ScatterNames = ["scatterSounds", "scatterOrder", "scatterSeed", "everyMin", "everyMax", "nearDistance", "farDistance"];

    /// <summary>The buses a layer can be mixed on; the master carries them all.</summary>
    private static readonly AudioBusType[] Buses = [AudioBusType.Music, AudioBusType.Ambience, AudioBusType.Effects, AudioBusType.Dialogue, AudioBusType.Interface];

    private const string LoopIcon = "Clip";

    private const string ScatterIcon = "Scatter";

    private const string NoGroup = SoundGroups.NoGroup;

    private static readonly IReadOnlyList<string> NoChoices = [NoGroup];

    private static readonly IReadOnlyList<string> BusNames = Buses.Select(bus => bus.ToString()).ToArray();

    private readonly Action _edited;

    /// <summary>Told of a gain change, which the playing music follows without starting again.</summary>
    private readonly Action _gainEdited;
    private readonly Func<float> _cueTempo;
    private readonly Func<AudioBusType> _cueBus;
    private readonly SoundGroups? _groups;
    private readonly JsonTypeInfo _typeInfo;
    private readonly FindContentFiles? _files;
    private MusicScatterOrder _formOrder;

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

    public MusicLayerViewModel(MusicLayer track, JsonTypeInfo typeInfo, Action edited, FindContentFiles? files, Func<float>? cueTempo = null, Func<AudioBusType>? cueBus = null, Action? gainEdited = null, SoundGroups? groups = null)
    {
        _groups = groups;
        _typeInfo = typeInfo;
        _files = files;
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
        string[] notTriggers = AllNames.Where(name => name != "triggers").ToArray();
        Triggers = new DataObjectViewModel("Plays when asked for", track, typeInfo, edited, files, notTriggers) { Icon = "Tag" };
        ScatterForm = MakeScatterForm();
    }

    /// <summary>Raised when the group its clips come from changed, so the editor can offer to add the clips outside it.</summary>
    public event Action<MusicLayerViewModel>? GroupChanged;

    public MusicLayer Layer { get; }

    public IReadOnlyList<DataObjectViewModel> Forms { get; }

    /// <summary>The Scatter card's values: its sounds, their order (and seed), the waits and the distances.</summary>
    [ObservableProperty]
    public partial DataObjectViewModel ScatterForm { get; private set; }

    /// <summary>Asks, with the number of loops, whether turning scatter on may take the layer's loops away; true for yes.</summary>
    public Func<int, Task<bool>>? ConfirmScatter { get; set; }

    /// <summary>Whether the layer throws single sounds in place of clips; turning it on over loops asks first, as they go.</summary>
    public bool Scatters
    {
        get => Layer.Scatters;
        set
        {
            if (value != Layer.Scatters)
            {
                _ = SetScatters(value);
            }
        }
    }

    /// <summary>The Scatter card's words while folded: off, or on with how many sounds.</summary>
    public string ScatterSummary
    {
        get
        {
            if (!Layer.Scatters)
            {
                return "Off";
            }

            int count = Layer.ScatterSounds.Count;
            string unit = count == 1 ? "sound" : "sounds";
            return $"On · {count} {unit}";
        }
    }

    /// <summary>What the scatter does, under its switch.</summary>
    public string ScatterText
    {
        get
        {
            if (!Layer.Scatters)
            {
                return "Turn it on to throw single sounds around the listener while the layer plays, in place of loops.";
            }

            int count = Layer.ScatterSounds.Count;
            string unit = count == 1 ? "sound" : "sounds";
            float longest = Math.Max(Layer.EveryMin, Layer.EveryMax);
            float farthest = Math.Max(Layer.NearDistance, Layer.FarDistance);
            string order = Layer.ScatterOrder switch
            {
                MusicScatterOrder.Forward => "first to last",
                MusicScatterOrder.Backward => "last to first",
                MusicScatterOrder.PingPong => "back and forth",
                _ => "at random",
            };
            return string.Create(CultureInfo.InvariantCulture, $"Every {Layer.EveryMin:0.#} to {longest:0.#} s one of its {count} {unit} plays {Layer.NearDistance:0.#} to {farthest:0.#} m away, {order}.");
        }
    }

    /// <summary>Turns scatter on or off; on over loops, it asks first and takes them away on a yes.</summary>
    public async Task SetScatters(bool on)
    {
        if (on == Layer.Scatters)
        {
            return;
        }

        int loops = Layer.Clips.Count;
        if (on && loops > 0 && ConfirmScatter is { } confirm)
        {
            bool yes = await confirm(loops);
            if (!yes)
            {
                OnPropertyChanged(nameof(Scatters));
                return;
            }
        }

        Layer.Scatters = on;
        if (on)
        {
            Layer.Clips.Clear();
        }

        OnPropertyChanged(nameof(Scatters));
        OnPropertyChanged(nameof(ScatterText));
        OnPropertyChanged(nameof(ScatterSummary));
        OnPropertyChanged(nameof(IsScatter));
        OnPropertyChanged(nameof(Icon));
        _edited();
    }

    /// <summary>The tags that ask for the layer, as the Plays when asked for card edits them.</summary>
    public DataObjectViewModel Triggers { get; }

    /// <summary>The layer's name, trimmed; an empty name is refused.</summary>
    public string Name
    {
        get => Layer.Name;
        set
        {
            string trimmed = value.Trim();
            if (trimmed.Length == 0 || trimmed == Layer.Name)
            {
                OnPropertyChanged();
                return;
            }

            Layer.Name = trimmed;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Title));
            _edited();
        }
    }

    /// <summary>
    /// The project's sound groups by name, after the choice of none: one list for every layer, so a field that shows another layer
    /// keeps its list and never carries the last layer's choice over.
    /// </summary>
    public IReadOnlyList<string> GroupChoices => _groups?.Choices ?? NoChoices;

    /// <summary>The group its clips' triangles list, by name.</summary>
    public string GroupChoice
    {
        get => DescribeGroup(Layer.Group);
        set
        {
            if (value is null)
            {
                return;
            }

            Tag group = FindGroup(value);
            if (group == Layer.Group)
            {
                return;
            }

            Layer.Group = group;
            OnPropertyChanged();
            OnPropertyChanged(nameof(GroupText));
            _edited();
            GroupChanged?.Invoke(this);
        }
    }

    /// <summary>The group its fills are picked from, apart from its clips'.</summary>
    public string FillGroupChoice
    {
        get => DescribeGroup(Layer.FillGroup);
        set
        {
            if (value is null)
            {
                return;
            }

            Tag group = FindGroup(value);
            if (group == Layer.FillGroup)
            {
                return;
            }

            Layer.FillGroup = group;
            OnPropertyChanged();
            _edited();
        }
    }

    /// <summary>What the group means for the layer, under its field: how many sounds it holds and how many clips pick from it.</summary>
    public string GroupText
    {
        get
        {
            if (!Layer.Group.IsValid || _groups is null)
            {
                return "Pick a group, and the triangle on each clip lists its sounds to swap between.";
            }

            int sounds = _groups.CountIn(Layer.Group);
            string soundUnit = sounds == 1 ? "sound" : "sounds";
            string clipUnit = Layer.Clips.Count == 1 ? "clip" : "clips";
            return $"Every clip on this layer picks its sound from the group: the triangle on a clip lists them. {sounds} {soundUnit}, {Layer.Clips.Count} {clipUnit}.";
        }
    }

    /// <summary>Whether it has fills, so the Layer tab shows the group they are picked from.</summary>
    public bool HasFills => Layer.Fills.Count > 0;

    /// <summary>What its triggers mean, under them.</summary>
    public string PlaysWhenText
    {
        get
        {
            if (Layer.Triggers.Count == 0)
            {
                return "No tags: the layer plays in every cue it has clips in.";
            }

            return "An area or a script asks for one of the tags and the layer comes in on the next bar; when nothing asks any more, it leaves.";
        }
    }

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
    public IReadOnlyList<string> BusChoices => BusNames;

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


    /// <summary>The name of the icon for when the layer plays: in some hours of the day, asked for, or always.</summary>
    public string PlaysIcon
    {
        get
        {
            if (Hours.Length > 0)
            {
                return "Clock";
            }

            return Layer.IsRequested ? "Tag" : "Always";
        }
    }

    /// <summary>When the layer plays: the hours it keeps, the tags that ask for it (its other chip says "on request"), or always.</summary>
    public string PlaysText
    {
        get
        {
            string hours = Hours;
            if (hours.Length > 0)
            {
                return hours;
            }

            if (Layer.Triggers.Count > 0)
            {
                return string.Join(", ", Layer.Triggers.Select(trigger => trigger.Name));
            }

            return "Always";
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

    public bool IsScatter => Layer.Scatters;

    /// <summary>Reads the layer again after the arrangement changed: its name, kind, routing, chips and gain.</summary>
    public void Refresh(MusicArrangement arrangement)
    {
        CuesText = DescribeCues(arrangement);
        OnPropertyChanged(nameof(CuesText));
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(GroupChoices));
        OnPropertyChanged(nameof(GroupChoice));
        OnPropertyChanged(nameof(FillGroupChoice));
        OnPropertyChanged(nameof(GroupText));
        OnPropertyChanged(nameof(PlaysWhenText));
        OnPropertyChanged(nameof(HasFills));
        OnPropertyChanged(nameof(ByRequest));
        OnPropertyChanged(nameof(IsScatter));
        OnPropertyChanged(nameof(Scatters));
        OnPropertyChanged(nameof(ScatterText));
        OnPropertyChanged(nameof(ScatterSummary));
        if (Layer.ScatterOrder != _formOrder)
        {
            ScatterForm = MakeScatterForm();
        }

        OnPropertyChanged(nameof(Icon));
        OnPropertyChanged(nameof(BusChoice));
        OnPropertyChanged(nameof(BusText));
        OnPropertyChanged(nameof(PlaysIcon));
        OnPropertyChanged(nameof(PlaysText));
        OnPropertyChanged(nameof(IsStretched));
        OnPropertyChanged(nameof(GainDb));
        OnPropertyChanged(nameof(GainText));
    }

    private DataObjectViewModel MakeScatterForm()
    {
        _formOrder = Layer.ScatterOrder;
        bool seeded = Layer.ScatterOrder == MusicScatterOrder.Random;
        string[] hidden = AllNames.Where(name => !ScatterNames.Contains(name) || (name == "scatterSeed" && !seeded)).ToArray();
        return new DataObjectViewModel("Scatter", Layer, _typeInfo, _edited, _files, hidden) { Icon = ScatterIcon };
    }

    private static string DescribeGroup(Tag group) => group.IsValid ? SoundGroups.NameOf(group) : NoGroup;

    private Tag FindGroup(string name)
    {
        if (_groups is null)
        {
            return Tag.None;
        }

        return _groups.All.FirstOrDefault(group => string.Equals(SoundGroups.NameOf(group), name, StringComparison.OrdinalIgnoreCase));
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
