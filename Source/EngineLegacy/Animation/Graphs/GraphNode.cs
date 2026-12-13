using System.Text.Json.Serialization;

namespace FlickerVoid.EngineLegacy.Animation.Graphs;

/// <summary>
/// One node of a pose graph: a small function of its typed input pins with one output, a pose (<see cref="PoseNode"/>) or a
/// number (<see cref="ValueNode"/>). Nodes are data, named in files by <c>$type</c> and shared by every character playing their
/// graph; what one character's play remembers, such as a clip's time, is the node's memory in its <see cref="PoseGraphInstance"/>.
/// </summary>
public abstract class GraphNode
{
    /// <summary>Names the node in its graph's links; unique within the graph.</summary>
    public string Id { get; set; } = "";

    /// <summary>Where the graph editor draws the node.</summary>
    public float X { get; set; }

    public float Y { get; set; }

    [JsonIgnore]
    public PinKind Output => Kind;

    /// <summary>How many floats of memory each character keeps for the node, such as a smooth blend's weight.</summary>
    protected internal virtual int MemorySize => 0;

    /// <summary>The input pins, in the order the node's code reads them by index.</summary>
    protected abstract IReadOnlyList<GraphPin> Pins { get; }

    private protected abstract PinKind Kind { get; }

    /// <summary>The input pins, in the order the node's code reads them by index, found with the assets the node plays, such as a blend space's axes.</summary>
    public virtual IReadOnlyList<GraphPin> GetInputs(IAnimationAssets assets) => Pins;

    /// <summary>
    /// Finds what the node reads from its graph's body and assets, such as a clip's binding or a mask's weights, as the data its
    /// runs get from <see cref="NodeContext.Data{T}"/>; throws the context's <see cref="GraphCompileContext.Error"/> when something is missing.
    /// </summary>
    protected internal virtual object? Compile(GraphCompileContext context) => null;

    /// <summary>Tells what the node did on the character's last frame, from its memory and inputs; for the setup editor, never in the game's frame.</summary>
    protected internal virtual void Report(NodeContext context, NodeReport report)
    {
    }
}
