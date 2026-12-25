using System;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Behaviour;

/// <summary>
/// Sets one of each agent's values as it enters, and succeeds: <c>{ "type": "setValue", "key": "Resident.Home", "number": 3 }</c>,
/// with <c>"tag"</c> or <c>"point": [x, y, z]</c> in place of the number.
/// </summary>
public sealed class SetValueTask : BehaviourTask
{
    public Tag Key;
    public BehaviourValue Value;

    public override void Enter(ReadOnlySpan<Entity> agents, in BehaviourContext context)
    {
        BehaviourManager behaviour = context.Behaviour;
        for (int i = 0; i < agents.Length; i++)
        {
            behaviour.SetValue(agents[i], Key, Value);
        }
    }

    public override void Update(ReadOnlySpan<Entity> agents, Span<TaskStatusType> status, in BehaviourContext context)
    {
        status.Fill(TaskStatusType.Succeeded);
    }
}
