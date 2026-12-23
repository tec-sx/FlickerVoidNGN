using System;
using System.Collections.Generic;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Abilities;

/// <summary>
/// Each agent uses an ability on its tree's target: <c>{ "type": "useAbility", "ability": "Ability.Bite" }</c>. It fails when the agent
/// can't use it and succeeds once it is over, however it ended; leaving the state cuts it short.
/// </summary>
public sealed class UseAbilityTask : BehaviourTask
{
    public const string Name = "useAbility";

    public DefinitionRef<AbilityDefinition> Ability = new DefinitionRef<AbilityDefinition>();

    private readonly AbilityManager _abilities;
    private readonly HashSet<Entity> _refused = new HashSet<Entity>();

    public UseAbilityTask(AbilityManager abilities)
    {
        _abilities = abilities;
    }

    public override void Enter(ReadOnlySpan<Entity> agents, in BehaviourContext context)
    {
        for (int i = 0; i < agents.Length; i++)
        {
            RuleContext rules = context.CreateRuleContext(agents[i]);
            if (Ability.Value is null || !_abilities.Use(agents[i], Ability.Value, rules.Target))
            {
                _refused.Add(agents[i]);
            }
        }
    }

    public override void Update(ReadOnlySpan<Entity> agents, Span<TaskStatusType> status, in BehaviourContext context)
    {
        for (int i = 0; i < agents.Length; i++)
        {
            if (status[i] != TaskStatusType.Running)
            {
                continue;
            }

            if (_refused.Contains(agents[i]))
            {
                status[i] = TaskStatusType.Failed;
            }
            else if (!_abilities.IsRunning(agents[i], Ability.Value!))
            {
                status[i] = TaskStatusType.Succeeded;
            }
        }
    }

    public override void Leave(ReadOnlySpan<Entity> agents, in BehaviourContext context)
    {
        for (int i = 0; i < agents.Length; i++)
        {
            if (!_refused.Remove(agents[i]))
            {
                _abilities.Cancel(agents[i], Ability.Value!);
            }
        }
    }
}
