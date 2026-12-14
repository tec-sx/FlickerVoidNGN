using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.EditorLegacy.Core.Flows;
using FlickerVoid.EngineLegacy.Animation.Graphs;

namespace FlickerVoid.EditorLegacy.Core.Setups.Graphs;

/// <summary>A pin of a node on the Pose graph view: its name, what it carries, its row, and whether a wire meets it.</summary>
public sealed partial class SetupGraphPin(SetupGraphNode node, string name, PinKind kind, bool isOutput, int row) : ObservableObject
{
    public SetupGraphNode Node { get; } = node;

    public string Name { get; } = name;

    public PinKind Kind { get; } = kind;

    public bool IsOutput { get; } = isOutput;

    public bool IsPose => Kind == PinKind.Pose;

    /// <summary>The node's row the pin stands on, from 0 under the header.</summary>
    public int Row { get; } = row;

    [ObservableProperty]
    public partial bool IsLinked { get; set; }

    /// <summary>Where wires meet the pin's dot, in canvas units: inside the node's edge, on its row.</summary>
    public FlowPoint Point
    {
        get
        {
            double y = Node.Y + SetupGraphNode.HeaderHeight + ((Row + 0.5) * SetupGraphNode.RowHeight);
            double x = IsOutput ? Node.X + SetupGraphNode.Width - SetupGraphNode.PinInset : Node.X + SetupGraphNode.PinInset;
            return new FlowPoint(x, y);
        }
    }
}
