using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.EditorLegacy.Core.Music.Arrangements;
using FlickerVoid.EditorLegacy.Core.Timelines;

namespace FlickerVoid.EditorLegacy.Core.Music;

/// <summary>
/// A lane's header beside the timeline: the lane, the layer or shot layer it shows (none for a fills lane or a row that adds one),
/// whether it is under another and whether it is collapsed to its name over a thin meter.
/// </summary>
public sealed partial class MusicLaneRow(TimelineLane lane, MusicLayerViewModel? layer, bool isSub, MusicLaneRowKind kind = MusicLaneRowKind.Lane, ShotViewModel? shot = null, bool isCollapsed = false) : ObservableObject
{
    public TimelineLane Lane { get; } = lane;

    public MusicLayerViewModel? Layer { get; } = layer;

    public ShotViewModel? Shot { get; } = shot;

    public bool IsSub { get; } = isSub;

    public MusicLaneRowKind Kind { get; } = kind;

    /// <summary>The row under the layers that adds one, where its header shows the Add layer button.</summary>
    public bool IsAddLayer => Kind == MusicLaneRowKind.AddLayer;

    /// <summary>The row under the shot layers that adds one, where its header shows the Add Shot Layer button.</summary>
    public bool IsAddShotLayer => Kind == MusicLaneRowKind.AddShotLayer;

    /// <summary>Whether the row shows a lane's header, as every row but those that add one do.</summary>
    public bool IsLane => Kind == MusicLaneRowKind.Lane;

    public bool HasLayerMenu => Layer is not null;

    public bool HasShotMenu => Shot is not null;

    /// <summary>Whether the lane can be collapsed, as a layer's or a shot layer's can.</summary>
    public bool CanCollapse => Layer is not null || Shot is not null;

    /// <summary>Whether the lane shows only its name over a thin meter.</summary>
    public bool IsCollapsed { get; } = isCollapsed;

    public bool IsLayerCollapsed => IsCollapsed && Layer is not null;

    public bool IsShotCollapsed => IsCollapsed && Shot is not null;

    public string CollapseText => IsCollapsed ? "Expand" : "Collapse";

    public double Height => Lane.Height;

    /// <summary>What the header shows under its name (chips, gain, meter); null when collapsed or on a row too short for them.</summary>
    public object? Details
    {
        get
        {
            if (IsCollapsed || Height < TimelineLane.DefaultHeight)
            {
                return null;
            }

            return (object?)Layer ?? Shot;
        }
    }

    public string Title => Lane.Name;

    public string? Note => Lane.Detail;

    public string? Icon => Layer?.Icon ?? Lane.Icon;

    public string Tint => Lane.Tint;

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}
