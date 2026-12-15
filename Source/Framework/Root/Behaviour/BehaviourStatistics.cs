namespace Straylight.Framework.Behaviour;

/// <summary>What the last update did, for the debug pages and the budget.</summary>
public struct BehaviourStatistics
{
    /// <summary>Agents in the table.</summary>
    public int Agents;

    /// <summary>Turns taken.</summary>
    public int Decisions;

    /// <summary>Transitions taken, for any reason.</summary>
    public int Transitions;

    /// <summary>Calls to tasks' updates, each with all the agents of a state.</summary>
    public int TaskCalls;

    /// <summary>Signals read.</summary>
    public int Signals;
}
