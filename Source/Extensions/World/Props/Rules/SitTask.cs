using System;
using Straylight.Extensions.Props.Seats;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Props.Rules;

/// <summary>
/// Has each agent look for a free seat, walk there and sit for as long as it stays in the state:
/// <c>{ "type": "sit", "radius": 12, "kind": "Seat.Bar", "run": false, "atOnce": false }</c>, or on the seats of the <c>entity</c> named or
/// the tree's target when no radius is given. It succeeds once they sit, and fails when there is none, no way there or they are made to
/// get up; leaving the state gets them up. <c>atOnce</c> has them sit there from the first frame, as people do when a scene begins.
/// </summary>
internal sealed class SitTask : BehaviourTask
{
    public const string Name = "sit";

    private readonly PropTable _props;
    private readonly SeatAsk _ask;
    private readonly bool _run;
    private readonly bool _atOnce;

    public SitTask(PropTable props, SeatAsk ask, bool run, bool atOnce)
    {
        _props = props;
        _ask = ask;
        _run = run;
        _atOnce = atOnce;
    }

    public override void Enter(ReadOnlySpan<Entity> agents, in BehaviourContext context)
    {
        for (int i = 0; i < agents.Length; i++)
        {
            RuleContext rule = context.CreateRuleContext(agents[i]);
            Entity prop;
            int seat;
            if (!_ask.TryFind(in rule, out prop, out seat))
            {
                continue;
            }

            if (_atOnce)
            {
                _props.Seats.Seat(agents[i], prop, seat);
            }
            else
            {
                _props.Seats.Send(agents[i], prop, seat, _run);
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

            SeatStateType state = _props.Seats.GetState(agents[i]);
            if (state == SeatStateType.Seated)
            {
                status[i] = TaskStatusType.Succeeded;
            }
            else if (state != SeatStateType.Coming)
            {
                status[i] = TaskStatusType.Failed;
            }
        }
    }

    public override void Leave(ReadOnlySpan<Entity> agents, in BehaviourContext context)
    {
        for (int i = 0; i < agents.Length; i++)
        {
            _props.Seats.Leave(agents[i]);
        }
    }
}
