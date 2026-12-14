using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.EditorLegacy.Core.Flows;
using FlickerVoid.EngineLegacy.Animation.Graphs;

namespace FlickerVoid.EditorLegacy.Core.Setups.Graphs;

/// <summary>A wire on the Pose graph view from a node's output to a pin, following its nodes, lit while the pose or value flows live.</summary>
public sealed partial class SetupGraphWire(GraphLink link, SetupGraphNode from, SetupGraphNode to, SetupGraphPin input) : ObservableObject
{
    public GraphLink Link { get; } = link;

    public SetupGraphNode From { get; } = from;

    public SetupGraphNode To { get; } = to;

    public SetupGraphPin Input { get; } = input;

    public PinKind Kind => Input.Kind;

    public FlowPoint Start => From.Output?.Point ?? new FlowPoint(From.X + SetupGraphNode.Width, From.Y);

    public FlowPoint End => Input.Point;

    /// <summary>Halfway along the drawn curve, which bends alike at both ends: the middle of its ends.</summary>
    public FlowPoint Middle => new((Start.X + End.X) / 2, (Start.Y + End.Y) / 2);

    /// <summary>Whether the node it leads to read it on the frame shown live.</summary>
    [ObservableProperty]
    public partial bool IsLit { get; set; }

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    public bool Touches(SetupGraphNode node) => From == node || To == node;

    internal void Refresh()
    {
        OnPropertyChanged(nameof(Start));
        OnPropertyChanged(nameof(End));
        OnPropertyChanged(nameof(Middle));
    }
}
