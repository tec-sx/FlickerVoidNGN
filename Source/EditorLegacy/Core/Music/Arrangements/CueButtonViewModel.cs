using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.EditorLegacy.Core.Timelines;
using FlickerVoid.EngineLegacy.Audio.Music;

namespace FlickerVoid.EditorLegacy.Core.Music.Arrangements;

/// <summary>A cue's trigger button on the cue bar: its key, name and colour, and whether it plays, waits for its bar or is idle.</summary>
public sealed partial class CueButtonViewModel(MusicCue cue, int index) : ObservableObject
{
    public MusicCue Cue { get; } = cue;

    public string Name => Cue.Name;

    /// <summary>The number key that triggers it, for the first nine.</summary>
    public string? Key { get; } = index < 9 ? (index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture) : null;

    /// <summary>The theme's key of its colour.</summary>
    public string ThemeKey => CuePalette.Nearest(Cue.Color).ThemeKey;

    [ObservableProperty]
    public partial RegionState State { get; set; }

    [ObservableProperty]
    public partial string? Note { get; set; }
}
