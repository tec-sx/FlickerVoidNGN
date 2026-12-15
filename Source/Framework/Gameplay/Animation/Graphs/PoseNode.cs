namespace Straylight.Framework.Gameplay.Animation.Graphs;

/// <summary>
/// A pose graph node whose output is a pose. Each frame a character runs <see cref="Update"/> for the nodes its output reads,
/// the output's first, so each says which pose inputs it reads this frame and steps its memory; then <see cref="Evaluate"/> for
/// those nodes, inputs first, each writing its pose into <see cref="NodeContext.Output"/>. A node writes into no other buffer.
/// </summary>
public abstract class PoseNode : GraphNode
{
    /// <summary>
    /// Whether the output may be the buffer of an input read for the last time here: true for nodes that read each joint's
    /// values before writing that joint, false for nodes such as a mirror that read other joints.
    /// </summary>
    protected internal virtual bool CanWriteInPlace
    {
        get
        {
            return true;
        }
    }

    /// <summary>Whether the node runs once after each pose input, rather than once after all of them.</summary>
    internal virtual bool RunsPerInput
    {
        get
        {
            return false;
        }
    }

    private protected sealed override PinKind Kind
    {
        get
        {
            return PinKind.Pose;
        }
    }

    /// <summary>Steps the node's memory and reads the pose inputs it needs this frame; by default it reads every pose input.</summary>
    protected internal virtual void Update(NodeContext context)
    {
        context.ReadAll();
    }

    /// <summary>Writes the node's pose into <see cref="NodeContext.Output"/> from the inputs it read.</summary>
    protected internal abstract void Evaluate(NodeContext context);

    /// <summary>Passes the joints the node's output is needed at on to its pose inputs; by default every input needs them all.</summary>
    protected internal virtual void Need(NeedContext context)
    {
        context.PassAll();
    }
}
