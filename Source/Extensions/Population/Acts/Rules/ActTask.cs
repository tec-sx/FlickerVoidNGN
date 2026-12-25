using System;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Acts.Rules;

/// <summary>
/// Has each agent start an act with the tree's target: <c>{ "type": "act", "act": "Acts/Handover.slact" }</c>. It succeeds once the act
/// is over and fails when it is refused, called off or cut; leaving the state ends it.
/// </summary>
internal sealed class ActTask : BehaviourTask
{
    public const string Name = "act";

    private readonly ActTable _acts;
    private readonly ActCast _cast;

    public ActTask(ActTable acts, ActCast cast)
    {
        _acts = acts;
        _cast = cast;
    }

    public override void Enter(ReadOnlySpan<Entity> agents, in BehaviourContext context)
    {
        for (int i = 0; i < agents.Length; i++)
        {
            RuleContext rule = context.CreateRuleContext(agents[i]);
            _acts.Start(_cast.Act, agents[i], rule.Target, _cast.Find(in rule));
        }
    }

    public override void Update(ReadOnlySpan<Entity> agents, Span<TaskStatusType> status, in BehaviourContext context)
    {
        for (int i = 0; i < agents.Length; i++)
        {
            if (status[i] != TaskStatusType.Running || _acts.TryFindRun(agents[i], out _, out _))
            {
                continue;
            }

            status[i] = TaskStatusType.Failed;
            ReadOnlySpan<ActEvent> events = _acts.Events;
            for (int e = 0; e < events.Length; e++)
            {
                if (events[e].Type == ActEventType.Ended && events[e].Who == agents[i])
                {
                    status[i] = TaskStatusType.Succeeded;
                }
            }
        }
    }

    public override void Leave(ReadOnlySpan<Entity> agents, in BehaviourContext context)
    {
        for (int i = 0; i < agents.Length; i++)
        {
            int run;
            if (_acts.TryFindRun(agents[i], out run, out _))
            {
                _acts.End(run);
            }
        }
    }
}
