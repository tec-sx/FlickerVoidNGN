using System.Text.Json.Serialization.Metadata;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FlickerVoid.Editor.Core.Data;
using FlickerVoid.Editor.Core.Inspector;
using FlickerVoid.Engine.Audio.Mixing;
using FlickerVoid.Engine.Audio.Music;

namespace FlickerVoid.Editor.Core.Music.Arrangements;

/// <summary>
/// A shot in the Shots card: its name, the sound it plays and the tags that fire it (as the inspector edits them), the line it waits
/// for, its gain in decibels and its bus, with Fire and Remove.
/// </summary>
public sealed partial class ShotViewModel : ObservableObject
{
    public const string OwnBus = "The arrangement's";

    private static readonly MusicQuantize[] Snaps = [MusicQuantize.None, MusicQuantize.Beat, MusicQuantize.Bar, MusicQuantize.Phrase];
    private static readonly AudioBusType[] Buses = [AudioBusType.Music, AudioBusType.Ambience, AudioBusType.Effects, AudioBusType.Dialogue, AudioBusType.Interface];

    private readonly MusicArrangement _arrangement;
    private readonly Action _edited;
    private readonly Action<MusicShot> _fire;
    private readonly Action<MusicShot> _remove;

    public ShotViewModel(MusicShot shot, MusicArrangement arrangement, JsonTypeInfo shotType, Action edited, Action<MusicShot> fire, Action<MusicShot> remove, FindContentFiles? files = null)
    {
        Shot = shot;
        _arrangement = arrangement;
        _edited = edited;
        _fire = fire;
        _remove = remove;
        string[] hidden = ["name", "snap", "gain", "bus"];
        Fields = new DataObjectViewModel(shot.Name, shot, shotType, Edited, files, hidden) { Icon = "Zap" };
    }

    public MusicShot Shot { get; }

    /// <summary>The sound and the tags that fire it.</summary>
    public DataObjectViewModel Fields { get; }

    public IReadOnlyList<string> SnapChoices { get; } = ["At once", "On a beat", "On a bar", "On a phrase"];

    public IReadOnlyList<string> BusChoices { get; } = [OwnBus, .. Buses.Select(bus => bus.ToString())];

    public string Name
    {
        get => Shot.Name;
        set
        {
            string name = value.Trim();
            bool taken = _arrangement.Shots.Any(other => other != Shot && string.Equals(other.Name, name, StringComparison.OrdinalIgnoreCase));
            if (name.Length == 0 || name == Shot.Name || taken)
            {
                OnPropertyChanged();
                return;
            }

            Shot.Name = name;
            Edited();
        }
    }

    /// <summary>Its file and line under its name: "Bell.ogg · on a beat".</summary>
    public string Detail
    {
        get
        {
            string file = Path.GetFileName(Shot.Sound);
            string snap = Snap.ToLowerInvariant();
            return file.Length > 0 ? $"{file} · {snap}" : $"no sound · {snap}";
        }
    }

    public string Snap
    {
        get => SnapChoices[Array.IndexOf(Snaps, Shot.Snap)];
        set
        {
            int index = SnapChoices.ToList().IndexOf(value);
            if (index < 0 || Snaps[index] == Shot.Snap)
            {
                return;
            }

            Shot.Snap = Snaps[index];
            Edited();
        }
    }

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
            Edited();
        }
    }

    public string Bus
    {
        get => Shot.Bus is { } bus ? bus.ToString() : OwnBus;
        set
        {
            AudioBusType? bus = null;
            if (Enum.TryParse(value, out AudioBusType parsed))
            {
                bus = parsed;
            }

            if (bus == Shot.Bus || value is null)
            {
                return;
            }

            Shot.Bus = bus;
            Edited();
        }
    }

    public void Refresh() => OnPropertyChanged(string.Empty);

    [RelayCommand]
    private void Fire() => _fire(Shot);

    [RelayCommand]
    private void Remove() => _remove(Shot);

    private void Edited()
    {
        _edited();
        Refresh();
    }
}
