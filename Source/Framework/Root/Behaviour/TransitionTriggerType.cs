namespace Straylight.Framework.Behaviour;

/// <summary>What a transition waits for.</summary>
public enum TransitionTriggerType : byte
{
    /// <summary>The agent's turn: its conditions are asked every turn.</summary>
    Turn,

    /// <summary>The state's tasks, or a state's below it, all ended and none failed.</summary>
    Succeeded,

    /// <summary>The state's tasks, or a state's below it, all ended and one failed.</summary>
    Failed,

    /// <summary>The state's tasks, or a state's below it, all ended, either way.</summary>
    Completed,

    /// <summary>A signal under the transition's own.</summary>
    Signal,
}
