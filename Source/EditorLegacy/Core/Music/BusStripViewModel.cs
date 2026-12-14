using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.EngineLegacy.Audio.Mixing;

namespace FlickerVoid.EditorLegacy.Core.Music;

/// <summary>One bus of the mixer dock: its fader (the volume heard while editing), mute and solo, and its meter.</summary>
public sealed partial class BusStripViewModel(AudioBusType bus, Action changed) : ObservableObject
{
    public AudioBusType Bus { get; } = bus;

    public string Name => Bus.ToString();

    [ObservableProperty]
    private double _volume = 1;

    [ObservableProperty]
    private bool _muted;

    [ObservableProperty]
    private bool _soloed;

    [ObservableProperty]
    private double _level;

    /// <summary>The loudest sample since the holds were last cleared, drawn as a line over the meter.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsClipped))]
    private double _peakHold;

    /// <summary>Whether a layer that is heard goes to it (any, for the master) and it is not muted or soloed out. Its strip is faint otherwise.</summary>
    [ObservableProperty]
    private bool _isSounding;

    /// <summary>The fader in decibels, from -60 (silent) to +6; the volume it makes is capped at 1, as the settings' are.</summary>
    public double Decibels
    {
        get => MusicLayerViewModel.ToDecibels((float)Volume);
        set
        {
            float volume = MusicLayerViewModel.FromDecibels(Math.Clamp(value, -60, 0));
            Volume = volume;
        }
    }

    /// <summary>Whether the held peak reached full scale, which turns the hold's line red.</summary>
    public bool IsClipped => PeakHold >= 1;

    public string VolumeText => $"{MusicLayerViewModel.ToDecibels((float)Volume):0.0}";

    partial void OnVolumeChanged(double value)
    {
        OnPropertyChanged(nameof(VolumeText));
        OnPropertyChanged(nameof(Decibels));
        changed();
    }

    partial void OnMutedChanged(bool value) => changed();

    partial void OnSoloedChanged(bool value) => changed();
}
