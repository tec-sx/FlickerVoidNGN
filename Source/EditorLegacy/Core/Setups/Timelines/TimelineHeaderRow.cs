using CommunityToolkit.Mvvm.ComponentModel;

using KitLane = FlickerVoid.EditorLegacy.Core.Timelines.TimelineLane;
using TimelineLane = FlickerVoid.EngineLegacy.Animation.Timelines.TimelineLane;

namespace FlickerVoid.EditorLegacy.Core.Setups.Timelines;

/// <summary>
/// A header beside the Timelines view's lanes: a binding's, with the entity the preview shows it with and its lanes folded or not,
/// or a lane's, with its kind's colour and icon and how many clips it holds.
/// </summary>
public sealed partial class TimelineHeaderRow(KitLane row, string binding, TimelineLane? lane) : ObservableObject
{
    /// <summary>The kit's lane drawn beside it.</summary>
    public KitLane Row => row;

    public string Binding => binding;

    /// <summary>The timeline's lane, or null for a binding's header.</summary>
    public TimelineLane? Lane => lane;

    public bool IsBinding => lane is null;

    public bool IsLane => lane is not null;

    public required string Title { get; init; }

    public required string Icon { get; init; }

    public required string Tint { get; init; }

    [ObservableProperty]
    public partial string Note { get; set; } = "";

    [ObservableProperty]
    public partial double Height { get; set; }

    [ObservableProperty]
    public partial bool IsFolded { get; set; }

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}
