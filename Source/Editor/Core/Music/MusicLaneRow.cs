using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.Editor.Core.Timelines;

namespace FlickerVoid.Editor.Core.Music;

/// <summary>A lane's header beside the timeline: the lane, the layer it shows (none for a fills lane) and whether it is under another.</summary>
public sealed partial class MusicLaneRow(TimelineLane lane, MusicLayerViewModel? layer, bool isSub) : ObservableObject
{
    public TimelineLane Lane { get; } = lane;

    public MusicLayerViewModel? Layer { get; } = layer;

    public bool IsSub { get; } = isSub;

    public double Height => Lane.Height;

    public string Title => Lane.Name;

    public string? Note => Lane.Detail;

    public string? Icon => Layer?.Icon ?? Lane.Icon;

    public string Tint => Lane.Tint;

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}
