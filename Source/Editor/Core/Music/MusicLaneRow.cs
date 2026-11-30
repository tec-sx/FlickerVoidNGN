using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.Editor.Core.Timelines;

namespace FlickerVoid.Editor.Core.Music;

/// <summary>A lane's header beside the timeline: the lane, the layer it shows (none for a fills lane or the Shots lane) and whether it is under another.</summary>
public sealed partial class MusicLaneRow(TimelineLane lane, MusicLayerViewModel? layer, bool isSub) : ObservableObject
{
    public TimelineLane Lane { get; } = lane;

    public MusicLayerViewModel? Layer { get; } = layer;

    public bool IsSub { get; } = isSub;

    /// <summary>The Shots lane's header, which picks the Shots card and has no layer's menu.</summary>
    public bool IsShots => Lane.Source is ShotLaneViewModel;

    public bool HasLayerMenu => !IsShots;

    public double Height => Lane.Height;

    public string Title => Lane.Name;

    public string? Note => Lane.Detail;

    public string? Icon => Layer?.Icon ?? Lane.Icon;

    public string Tint => Lane.Tint;

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}
