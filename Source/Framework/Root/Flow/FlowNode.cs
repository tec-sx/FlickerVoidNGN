namespace Straylight.Framework.Flow;

/// <summary>
/// One step of a graph, with its settings from the file. A node belongs to one graph and is shared by every run of it, so what
/// changes while a run goes keeps in the run (<see cref="FlowRun.TimeInNode"/>, <see cref="FlowRun.State"/>). Done follows output 0
/// unless the node chose others with <see cref="FlowRun.Continue"/>. Pattern: Command.
/// </summary>
public abstract class FlowNode
{
    /// <summary>The node's place in its graph.</summary>
    public int Index { get; internal set; } = -1;

    /// <summary>The node's id in its file, which saves keep; a renamed node lists its former ones in <c>"was"</c>.</summary>
    public string Id { get; internal set; } = string.Empty;

    public virtual FlowWaitType WaitsOn
    {
        get
        {
            return FlowWaitType.EveryFrame;
        }
    }

    /// <summary>The run came to the node; its first <see cref="Update"/> follows at once.</summary>
    public virtual void Enter(FlowRun run)
    {
    }

    public abstract FlowStatusType Update(FlowRun run, float seconds);

    /// <summary>The node is done, or its run was stopped.</summary>
    public virtual void Leave(FlowRun run)
    {
    }

    /// <summary>A save laid the run back with this node live, its time and state as they were; a node that started something outside starts it again.</summary>
    public virtual void Resume(FlowRun run)
    {
    }
}
