namespace Straylight.Framework.Behaviour;

internal enum BehaviourNewsType : byte
{
    /// <summary>The agent was added: it enters the tree's first state whose conditions hold.</summary>
    Start,

    /// <summary>A signal was sent to the agent.</summary>
    Signal,

    /// <summary>A state's tasks all ended for the agent.</summary>
    Completed,
}
