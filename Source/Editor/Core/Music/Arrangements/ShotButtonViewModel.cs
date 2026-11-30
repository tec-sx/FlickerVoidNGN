using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.Editor.Core.Timelines;
using FlickerVoid.Engine.Audio.Music;

namespace FlickerVoid.Editor.Core.Music.Arrangements;

/// <summary>A shot's button on the cue bar: pressing fires it on its line; it shows whether it plays, waits (and how long) or is idle.</summary>
public sealed partial class ShotButtonViewModel(MusicShot shot) : ObservableObject
{
    public MusicShot Shot { get; } = shot;

    public string Name => Shot.Name;

    public string ThemeKey => ShotLaneViewModel.Tint;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Icon))]
    public partial RegionState State { get; set; }

    [ObservableProperty]
    public partial string? Note { get; set; }

    /// <summary>An hourglass while it waits for its line, else a bolt.</summary>
    public string Icon => State == RegionState.Queued ? "Hourglass" : "Zap";
}
