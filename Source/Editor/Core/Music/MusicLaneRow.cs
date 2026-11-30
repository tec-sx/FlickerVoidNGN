using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.Editor.Core.Timelines;

namespace FlickerVoid.Editor.Core.Music;

/// <summary>
/// A lane's header beside the timeline: the lane, the layer it shows (none for a fills lane, the row that adds a layer or the Shots
/// lane) and whether it is under another.
/// </summary>
public sealed partial class MusicLaneRow(TimelineLane lane, MusicLayerViewModel? layer, bool isSub, bool isAddLayer = false) : ObservableObject
{
    public TimelineLane Lane { get; } = lane;

    public MusicLayerViewModel? Layer { get; } = layer;

    public bool IsSub { get; } = isSub;

    /// <summary>The Shots lane's header, which picks the Shots card and has no layer's menu.</summary>
    public bool IsShots => Lane.Source is ShotLaneViewModel;

    /// <summary>The row under the layers that adds one, where its header shows the Add layer button.</summary>
    public bool IsAddLayer { get; } = isAddLayer;

    /// <summary>Whether the row shows a lane's header, as every row but the one that adds a layer does.</summary>
    public bool IsLane => !IsAddLayer;

    public bool HasLayerMenu => !IsShots && !IsAddLayer;

    public double Height => Lane.Height;

    /// <summary>The layer whose chips, gain and meter the header shows under its name; null on a row too short for them.</summary>
    public MusicLayerViewModel? Details => Height >= TimelineLane.DefaultHeight ? Layer : null;

    public string Title => Lane.Name;

    public string? Note => Lane.Detail;

    public string? Icon => Layer?.Icon ?? Lane.Icon;

    public string Tint => Lane.Tint;

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}
