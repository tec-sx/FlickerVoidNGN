using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Behaviour;

/// <summary>Something an agent decides on at the next update: its start, a signal, or a state whose tasks all ended.</summary>
internal readonly struct BehaviourNews
{
    public readonly Entity Agent;
    public readonly Tag Signal;
    public readonly int State;
    public readonly BehaviourNewsType Type;
    public readonly TaskStatusType Result;

    public BehaviourNews(Entity agent, BehaviourNewsType type, Tag signal, int state, TaskStatusType result)
    {
        Agent = agent;
        Type = type;
        Signal = signal;
        State = state;
        Result = result;
    }
}
