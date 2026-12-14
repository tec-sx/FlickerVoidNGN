using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.EditorLegacy.Core.Flows;
using FlickerVoid.EditorLegacy.Core.Setups.Live;

namespace FlickerVoid.EditorLegacy.Core.Setups.Graphs;

/// <summary>
/// The card pinned on a wire of the Pose graph view (board 11) showing the pose a node gives live: where on the wire it hangs, where
/// the card stands, and the pose of the frame shown.
/// </summary>
public sealed partial class SetupWatchedPose(SetupGraphNode node) : ObservableObject
{
    public const double Width = 200;

    public const double Height = 190;

    /// <summary>How far under the wire the card hangs at first.</summary>
    public const double Drop = 110;

    public SetupGraphNode Node { get; } = node;

    public string Title => Node.Title;

    /// <summary>The point on the wire the card hangs from: the middle of the node's first wire out, else just past its output.</summary>
    [ObservableProperty]
    public partial FlowPoint Anchor { get; internal set; }

    [ObservableProperty]
    public partial double X { get; internal set; }

    [ObservableProperty]
    public partial double Y { get; internal set; }

    [ObservableProperty]
    public partial LivePose? Pose { get; internal set; }
}
