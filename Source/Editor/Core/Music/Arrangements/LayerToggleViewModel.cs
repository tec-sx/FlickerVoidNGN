using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.Engine.Audio.Music;

namespace FlickerVoid.Editor.Core.Music.Arrangements;

/// <summary>A layer that plays only when asked for, on the cue bar: clicking it asks for it in the preview, as an area would, or lets it go.</summary>
public sealed partial class LayerToggleViewModel(MusicLayer layer) : ObservableObject
{
    public MusicLayer Layer { get; } = layer;

    public string Name => Layer.Name;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Note))]
    public partial bool IsOn { get; set; }

    public string Note => IsOn ? "asked · click to let it go" : "off · click to ask for it";
}
