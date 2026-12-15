namespace Straylight.Framework.Behaviour;

public enum BehaviourEventType : byte
{
    /// <summary>The agent entered the state.</summary>
    Entered,

    /// <summary>The agent left the state.</summary>
    Left,

    /// <summary>The agent's tree reached its end, and the agent left the table.</summary>
    Ended,
}
