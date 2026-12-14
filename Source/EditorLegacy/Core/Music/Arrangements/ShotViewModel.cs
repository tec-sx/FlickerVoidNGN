using System.Text.Json.Serialization.Metadata;

using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.EditorLegacy.Core.Data;
using FlickerVoid.EditorLegacy.Core.Inspector;
using FlickerVoid.EngineLegacy.Audio.Mixing;
using FlickerVoid.EngineLegacy.Audio.Music;

namespace FlickerVoid.EditorLegacy.Core.Music.Arrangements;

/// <summary>
/// A shot layer: its header on the lanes (name, trigger tags, gain and meter) and its Shot, Triggered by and Routing cards in the
/// Layer tab. A new sound renames it after the file when it was named after the old one.
/// </summary>
public sealed partial class ShotViewModel : ObservableObject
{
    private static readonly string[] AllNames = ["name", "sound", "blocks", "gain", "bus", "triggers"];

    private static readonly AudioBusType[] Buses = [AudioBusType.Music, AudioBusType.Ambience, AudioBusType.Effects, AudioBusType.Dialogue, AudioBusType.Interface];

    private readonly MusicArrangement _arrangement;
    private readonly Action _edited;
    private readonly Action _gainEdited;
    private string _sound;

    /// <summary>The loudest sample the shot put out lately, 0 to 1, falling away between ticks; drawn as its meter.</summary>
    [ObservableProperty]
    private double _level;

    public ShotViewModel(MusicShot shot, MusicArrangement arrangement, JsonTypeInfo shotType, Action edited, FindContentFiles? files = null, Action? gainEdited = null)
    {
        Shot = shot;
        _arrangement = arrangement;
        _edited = edited;
        _gainEdited = gainEdited ?? edited;
        _sound = shot.Sound;
        string[] notSound = AllNames.Where(name => name != "sound").ToArray();
        string[] notTriggers = AllNames.Where(name => name != "triggers").ToArray();
        Sound = new DataObjectViewModel("Shot", shot, shotType, Edited, files, notSound) { Icon = "Layers" };
        Triggers = new DataObjectViewModel("Triggered by", shot, shotType, Edited, files, notTriggers) { Icon = "Tag" };
    }

    public MusicShot Shot { get; }

    /// <summary>The Shot card: the sound it plays.</summary>
    public DataObjectViewModel Sound { get; }

    /// <summary>The Triggered by card: the tags that queue its next block.</summary>
    public DataObjectViewModel Triggers { get; }

    public string Title => Shot.Name;

    /// <summary>Its trigger tags, as its header's chip shows them; empty without any.</summary>
    public string TriggersText => string.Join(", ", Shot.Triggers.Select(tag => tag.ToString()));

    public bool HasTriggers => Shot.Triggers.Count > 0;

    public IReadOnlyList<string> BusChoices { get; } = Buses.Select(bus => bus.ToString()).ToArray();

    /// <summary>The bus it goes to. The arrangement's own is not written to the shot, so it follows the arrangement.</summary>
    public string BusChoice
    {
        get => (Shot.Bus ?? _arrangement.Bus).ToString();
        set
        {
            if (!Enum.TryParse(value, out AudioBusType named) || !Buses.Contains(named))
            {
                return;
            }

            AudioBusType? bus = named == _arrangement.Bus ? null : named;
            if (bus == Shot.Bus)
            {
                return;
            }

            Shot.Bus = bus;
            Edited();
        }
    }

    /// <summary>Where the shot is mixed, as its panel's chip says it.</summary>
    public string BusText => $"to {BusChoice} bus";

    public double GainDb
    {
        get => Math.Round(MusicLayerViewModel.ToDecibels(Shot.Gain), 1);
        set
        {
            double clamped = Math.Clamp(value, -60, 6);
            float gain = MusicLayerViewModel.FromDecibels(clamped);
            if (Math.Abs(gain - Shot.Gain) < 1e-6)
            {
                return;
            }

            Shot.Gain = gain;
            OnPropertyChanged();
            OnPropertyChanged(nameof(GainText));
            _gainEdited();
        }
    }

    public string GainText => $"{GainDb:0.0}";

    public void Refresh()
    {
        _sound = Shot.Sound;
        OnPropertyChanged(string.Empty);
    }

    private void Edited()
    {
        if (!string.Equals(Shot.Sound, _sound, StringComparison.OrdinalIgnoreCase))
        {
            Rename();
        }

        _sound = Shot.Sound;
        _edited();
        OnPropertyChanged(string.Empty);
    }

    /// <summary>Names the shot after its new sound when it was named after the old one, unless another shot has that name.</summary>
    private void Rename()
    {
        string old = Path.GetFileNameWithoutExtension(_sound);
        string name = Path.GetFileNameWithoutExtension(Shot.Sound);
        bool taken = _arrangement.Shots.Any(other => other != Shot && string.Equals(other.Name, name, StringComparison.OrdinalIgnoreCase));
        if (name.Length > 0 && !taken && string.Equals(Shot.Name, old, StringComparison.OrdinalIgnoreCase))
        {
            Shot.Name = name;
        }
    }
}
