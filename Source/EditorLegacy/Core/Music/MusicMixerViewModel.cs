using System.Collections.ObjectModel;
using System.Globalization;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FlickerVoid.EditorLegacy.Core.Music.Arrangements;

using FlickerVoid.EngineLegacy.Audio.Mixing;
using FlickerVoid.EngineLegacy.Audio.Music;
using FlickerVoid.EngineLegacy.Audio.Sounds;

namespace FlickerVoid.EditorLegacy.Core.Music;

/// <summary>
/// The mixer dock: a strip per layer (from the layers' own view models) and per bus, the master's limiter, and the project's mix
/// states to hear. It sends what is set to the preview, and follows the preview's meters and what is heard each tick.
/// </summary>
public sealed partial class MusicMixerViewModel : ObservableObject
{
    public const double LimiterRange = 24;

    private readonly ObservableCollection<MusicLayerViewModel> _layers;
    private readonly MusicEditorServices _services;
    private readonly Func<AudioBusType> _bus;
    private MusicPreview? _preview;

    public MusicMixerViewModel(ObservableCollection<MusicLayerViewModel> layers, MusicEditorServices services, Func<AudioBusType> bus)
    {
        _layers = layers;
        _services = services;
        _bus = bus;
        foreach (AudioBusType each in Enum.GetValues<AudioBusType>().Where(each => each != AudioBusType.Master).Append(AudioBusType.Master))
        {
            Buses.Add(new BusStripViewModel(each, PushBuses));
        }

        Refresh();
    }

    public ObservableCollection<MusicLayerViewModel> Layers => _layers;

    public ObservableCollection<BusStripViewModel> Buses { get; } = [];

    /// <summary>The master strip, which the status bar's volume and the viewport's speaker turn.</summary>
    public BusStripViewModel Master => Buses.First(bus => bus.Bus == AudioBusType.Master);

    public ObservableCollection<MixStateViewModel> MixStates { get; } = [];

    public bool HasMixStates => MixStates.Count > 0;

    /// <summary>The tab beside the strips: 0 the master's limiter, 1 the mix states, shown first.</summary>
    [ObservableProperty]
    public partial int SideTab { get; set; } = 1;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LimiterInputText))]
    public partial double LimiterInput { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LimiterCeilingText))]
    public partial double LimiterCeiling { get; set; } = Math.Round(AudioSettings.DefaultCeilingDecibels, 2);

    /// <summary>How far the limiter turns the mix down now, from 0 to 1, falling as a meter does.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ReductionText))]
    public partial double Reduction { get; set; }

    public string LimiterInputText => FormatDecibels(LimiterInput);

    public string LimiterCeilingText => FormatDecibels(LimiterCeiling);

    /// <summary>The limiter's gain reduction in decibels.</summary>
    public string ReductionText
    {
        get
        {
            double gain = 1 - Reduction;
            if (gain >= 0.9999)
            {
                return "0.0 dB";
            }

            return FormatDecibels(20 * Math.Log10(gain));
        }
    }

    public string StateHint => "The game turns these on by itself: indoors, while talking, with the hub open, paused. Each changes some buses' volume or tone. Tick one to hear the arrangement as it will sound then.";

    public string StripHint => "Everything heard goes through here last. The input raises or lowers the whole mix; the limiter then turns down any peak that would pass the output, so the mix never clips. The game starts at the same values (audio.LimiterInput and audio.LimiterCeiling in the project's settings).";

    /// <summary>Starts sending to a preview just opened: the buses, the limiter, the mix states and each layer's mute and solo.</summary>
    public void Attach(MusicPreview preview)
    {
        _preview = preview;
        PushBuses();
        PushLimiter();
        foreach (MixStateViewModel state in MixStates)
        {
            PushMixState(state);
        }

        PushLayers();
    }

    /// <summary>Sends each layer's mute and solo, as after the music started again.</summary>
    public void PushLayers()
    {
        foreach (MusicLayerViewModel layer in _layers)
        {
            PushLayer(layer);
        }
    }

    public void PushLayer(MusicLayerViewModel layer)
    {
        if (_preview is null)
        {
            return;
        }

        string name = layer.Layer.Name;
        _preview.Music.SetLayerMuted(name, layer.Muted);
        _preview.Music.SetLayerSoloed(name, layer.Soloed);
    }

    /// <summary>Reads the project's mix states again, keeping those that are on.</summary>
    public void Refresh()
    {
        HashSet<string> on = [.. MixStates.Where(state => state.IsOn).Select(state => state.Name)];
        MixStates.Clear();
        MixSet mix = _services.Mix();
        foreach (MixState state in mix.States)
        {
            MixStateViewModel model = new(state, PushMixState) { IsOn = on.Contains(state.Name) };
            MixStates.Add(model);
        }

        OnPropertyChanged(nameof(HasMixStates));
    }

    /// <summary>The shot layers, whose headers' meters follow the preview too.</summary>
    public IReadOnlyList<ShotViewModel> Shots { get; set; } = [];

    /// <summary>Clears every strip's held peak, as clicking a meter or pressing Play does.</summary>
    [RelayCommand]
    public void ResetHolds()
    {
        foreach (MusicLayerViewModel layer in _layers)
        {
            layer.PeakHold = 0;
        }

        foreach (BusStripViewModel bus in Buses)
        {
            bus.PeakHold = 0;
        }
    }

    [RelayCommand]
    private void EditMix() => _services.OpenMix?.Invoke();

    /// <summary>Follows the preview's meters and limiter for the time passed, and marks the strips of what is heard; returns the limiter's gain.</summary>
    public float Follow(TimeSpan elapsed, bool playing)
    {
        if (_preview is null)
        {
            return 1;
        }

        AudioBusType own = _bus();
        foreach (MusicLayerViewModel layer in _layers)
        {
            double peak = _preview.Music.TakeLayerLevel(layer.Layer.Name, own);
            layer.Level = MeterBallistics.Follow(layer.Level, peak, elapsed);
            layer.PeakHold = Math.Max(layer.PeakHold, peak);
        }

        foreach (ShotViewModel shot in Shots)
        {
            double peak = _preview.Music.TakeShotLevel(shot.Shot.Name, own);
            shot.Level = MeterBallistics.Follow(shot.Level, peak, elapsed);
        }

        foreach (BusStripViewModel bus in Buses)
        {
            double peak = _preview.Mixer.TakeBusPeak(bus.Bus);
            bus.Level = MeterBallistics.Follow(bus.Level, peak, elapsed);
            bus.PeakHold = Math.Max(bus.PeakHold, peak);
        }

        float limit = _preview.Mixer.TakeLimit();
        Reduction = MeterBallistics.Follow(Reduction, 1 - limit, elapsed);
        MarkSounding(playing);
        return limit;
    }

    /// <summary>Whether the preview plays a layer now.</summary>
    public bool IsLayerOn(MusicLayerViewModel layer) => _preview?.Music.IsLayerOn(layer.Layer.Name, _bus()) == true;

    /// <summary>
    /// Marks the strips of the layers heard now and of the buses they reach, and the master while any bus is heard; the rest show
    /// faint. It follows what plays, not the meters, so a strip keeps still between the beats.
    /// </summary>
    private void MarkSounding(bool playing)
    {
        bool anySolo = _layers.Any(layer => layer.Soloed);
        foreach (MusicLayerViewModel layer in _layers)
        {
            bool soloedOut = anySolo && !layer.Soloed;
            layer.IsSounding = playing && !layer.Muted && !soloedOut && IsLayerOn(layer);
        }

        AudioBusType own = _bus();
        bool pushed = playing && _preview!.Music.GetStack(own).Count > 1;
        bool anyBusSolo = Buses.Any(bus => bus.Soloed);
        bool heard = false;
        BusStripViewModel? master = null;
        foreach (BusStripViewModel bus in Buses)
        {
            if (bus.Bus == AudioBusType.Master)
            {
                master = bus;
                continue;
            }

            bool soloedOut = anyBusSolo && !bus.Soloed;
            bool fed = (pushed && bus.Bus == own) || _layers.Any(layer => layer.IsSounding && layer.Bus == bus.Bus);
            bus.IsSounding = !bus.Muted && !soloedOut && fed;
            heard |= bus.IsSounding;
        }

        if (master is not null)
        {
            master.IsSounding = !master.Muted && heard;
        }
    }

    partial void OnLimiterInputChanged(double value)
    {
        double clamped = Math.Clamp(value, -LimiterRange, LimiterRange);
        if (clamped != value)
        {
            LimiterInput = clamped;
            return;
        }

        PushLimiter();
    }

    partial void OnLimiterCeilingChanged(double value)
    {
        double clamped = Math.Clamp(value, -LimiterRange, 0);
        if (clamped != value)
        {
            LimiterCeiling = clamped;
            return;
        }

        PushLimiter();
    }

    private static string FormatDecibels(double decibels) => string.Create(CultureInfo.InvariantCulture, $"{decibels:0.0} dB");

    private void PushLimiter()
    {
        if (_preview is null)
        {
            return;
        }

        _preview.Audio.Settings.LimiterInput.Value = (float)LimiterInput;
        _preview.Audio.Settings.LimiterCeiling.Value = (float)LimiterCeiling;
    }

    private void PushMixState(MixStateViewModel state)
    {
        if (_preview is null)
        {
            return;
        }

        _preview.Audio.Mix = new MixSet { States = MixStates.Select(model => model.State).ToList() };
        _preview.Audio.SetMixState(state.Name, state.IsOn);
    }

    private void PushBuses()
    {
        if (_preview is null)
        {
            return;
        }

        bool anySolo = Buses.Any(bus => bus.Soloed);
        foreach (BusStripViewModel bus in Buses)
        {
            bool silent = bus.Muted || (anySolo && !bus.Soloed && bus.Bus != AudioBusType.Master);
            float volume = silent ? 0 : (float)bus.Volume;
            _preview.Audio.Settings.Variables[(int)bus.Bus].Value = volume;
        }
    }
}
