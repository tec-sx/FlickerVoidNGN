using System;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Behaviour;

/// <summary>
/// Applies its effects to each agent as it enters, the agent the instigator and its tree's target the target, and succeeds:
/// <c>{ "type": "applyEffects", "effects": [ ... ] }</c>.
/// </summary>
public sealed class ApplyEffectsTask : BehaviourTask
{
    public EffectList Effects = EffectList.Empty;

    public override void Enter(ReadOnlySpan<Entity> agents, in BehaviourContext context)
    {
        for (int i = 0; i < agents.Length; i++)
        {
            RuleContext rules = context.CreateRuleContext(agents[i]);
            Effects.Apply(in rules);
        }
    }

    public override void Update(ReadOnlySpan<Entity> agents, Span<TaskStatusType> status, in BehaviourContext context)
    {
        status.Fill(TaskStatusType.Succeeded);
    }
}
