using System;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Behaviour;

/// <summary>
/// What a state does while agents are in it, one object for the state, called once a frame with all its agents together. The
/// root's tasks wait, apply effects and set values; Navigation and Animation declare moving and playing; kits declare their own.
/// Pattern: Strategy, over batches.
/// </summary>
public abstract class BehaviourTask
{
    /// <summary>The agents that entered the state since the last call, before their first update.</summary>
    public virtual void Enter(ReadOnlySpan<Entity> agents, in BehaviourContext context)
    {
    }

    /// <summary>
    /// Every agent in the state, with its status as it was left: a task sets <paramref name="status"/> to succeeded or failed when
    /// it is done with an agent. The state completes for an agent when all its tasks are done with it.
    /// </summary>
    public abstract void Update(ReadOnlySpan<Entity> agents, Span<TaskStatusType> status, in BehaviourContext context);

    /// <summary>The agents that left the state since the last call, if they were entered; an agent that came and went in one frame is never seen.</summary>
    public virtual void Leave(ReadOnlySpan<Entity> agents, in BehaviourContext context)
    {
    }
}
