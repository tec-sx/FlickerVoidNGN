using System.Collections.Generic;
using System.Text.Json;
using Straylight.Framework.Gameplay.Animation.Traits;

namespace Straylight.Framework.Gameplay.Animation.Graphs;

/// <summary>
/// One node of a pose graph: a small function of its typed input pins with one output, a pose (<see cref="PoseNode"/>) or a
/// number (<see cref="ValueNode"/>). Nodes are data, named in files by <c>$type</c> and shared by every actor playing their
/// graph; what one actor's play remembers, such as a clip's time, is the node's memory in its <see cref="PoseGraphInstance"/>.
/// </summary>
public abstract class GraphNode
{
    /// <summary>Names the node in its graph's links; unique within the graph.</summary>
    public string Id = "";

    /// <summary>Where a tool drew the node on its canvas; the game ignores it.</summary>
    public float X;

    public float Y;

    public PinKind Output => Kind;

    /// <summary>How many floats of memory each actor keeps for the node, such as a smooth blend's weight.</summary>
    protected internal virtual int MemorySize
    {
        get
        {
            return 0;
        }
    }

    /// <summary>
    /// The trait the node needs prepared before each pose it works out, such as the ground found under the feet it stands; null
    /// for none. A graph with such a node has the trait prepared for its actors at the levels of detail the node runs at.
    /// </summary>
    protected internal virtual ActorTrait? NeededTrait
    {
        get
        {
            return null;
        }
    }

    /// <summary>The input pins, in the order the node's code reads them by index.</summary>
    protected abstract IReadOnlyList<GraphPin> Pins { get; }

    private protected abstract PinKind Kind { get; }

    /// <summary>The input pins, in the order the node's code reads them by index, found with the assets the node plays, such as a blend space's axes.</summary>
    public virtual IReadOnlyList<GraphPin> GetInputs(IAnimationAssets assets)
    {
        return Pins;
    }

    /// <summary>
    /// Finds what the node reads from its graph's body and assets, such as a clip's binding or a mask's weights, as the data its
    /// runs get from <see cref="NodeContext.Data{T}"/>; throws the context's <see cref="GraphCompileContext.Error"/> when something is missing.
    /// </summary>
    protected internal virtual object? Compile(GraphCompileContext context)
    {
        return null;
    }

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Id = reader.ReadString(data, "id", Id);
        X = reader.ReadFloat(data, "x", X);
        Y = reader.ReadFloat(data, "y", Y);
        ReadFields(data, reader);
    }

    /// <summary>Reads the fields a kind of graphNode adds.</summary>
    protected virtual void ReadFields(JsonElement data, AnimationReader reader)
    {
    }
}
