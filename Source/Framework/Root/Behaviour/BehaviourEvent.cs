using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Behaviour;

/// <summary>An agent entered or left a state, or its tree ended (the state is none then).</summary>
public readonly struct BehaviourEvent
{
    public readonly Entity Agent;
    public readonly Tag State;
    public readonly BehaviourEventType Type;

    public BehaviourEvent(Entity agent, Tag state, BehaviourEventType type)
    {
        Agent = agent;
        State = state;
        Type = type;
    }
}
