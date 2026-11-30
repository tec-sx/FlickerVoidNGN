using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.Editor.Core.Timelines;
using FlickerVoid.Engine.Audio.Music;

namespace FlickerVoid.Editor.Core.Music.Arrangements;

/// <summary>A layer that plays only when asked for, on the cue bar: clicking it asks for it in the preview, as an area would, or lets it go.</summary>
public sealed partial class LayerToggleViewModel(MusicLayer layer) : ObservableObject
{
    public MusicLayer Layer { get; } = layer;

    public string Name => Layer.Name;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Note), nameof(State))]
    public partial bool IsOn { get; set; }

    /// <summary>How its button is drawn: live while asked for.</summary>
    public RegionState State => IsOn ? RegionState.Live : RegionState.Idle;

    /// <summary>The theme's colour of its layer's lane.</summary>
    public string ThemeKey { get; init; } = ArrangementTimeline.LayerTint(0);

    public string Note => IsOn ? "asked · click to let it go" : "off · click to ask for it";
}
