using System;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Behaviour;

/// <summary>What a task is handed with its agents: the frame's seconds, each agent's time in the state, and the root's stores.</summary>
public readonly ref struct BehaviourContext
{
    public readonly BehaviourManager Behaviour;

    /// <summary>The frame's seconds.</summary>
    public readonly float Seconds;

    /// <summary>How long each agent has been in the state, by agent, in updates only; empty when entering and leaving.</summary>
    public readonly ReadOnlySpan<float> TimeInState;

    public readonly FactDatabase Facts;
    public readonly TagTable Tags;
    public readonly EntityManager Entities;

    public BehaviourContext(BehaviourManager behaviour, float seconds, ReadOnlySpan<float> timeInState, FactDatabase facts, TagTable tags, EntityManager entities)
    {
        Behaviour = behaviour;
        Seconds = seconds;
        TimeInState = timeInState;
        Facts = facts;
        Tags = tags;
        Entities = entities;
    }

    /// <summary>A rule context about the agent and whom its tree's target key names.</summary>
    public RuleContext CreateRuleContext(Entity agent)
    {
        Entity target = Behaviour.GetTarget(agent);
        return new RuleContext(agent, target, Facts, Tags, Entities);
    }
}
