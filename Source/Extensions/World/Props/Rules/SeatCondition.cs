using Straylight.Extensions.Props.Seats;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Props.Rules;

/// <summary>
/// The conditions "seatFree": <c>{ "type": "seatFree" }</c> of the target, or <c>{ "type": "seatFree", "radius": 12, "kind": "Seat.Bar" }</c>
/// around who asks; and "sits": <c>{ "type": "sits" }</c>, whether the instigator sits, or the target with <c>"on": "target"</c>.
/// </summary>
internal sealed class SeatCondition : Condition
{
    public const string FreeName = "seatFree";
    public const string SitsName = "sits";

    private readonly PropTable _props;
    private readonly SeatAsk _ask;
    private readonly RuleSubjectType _on;
    private readonly bool _isFree;

    public SeatCondition(PropTable props, SeatAsk ask, RuleSubjectType on, bool isFree)
    {
        _props = props;
        _ask = ask;
        _on = on;
        _isFree = isFree;
    }

    public override bool Evaluate(in RuleContext context)
    {
        if (_isFree)
        {
            return _ask.TryFind(in context, out _, out _);
        }

        Entity who = context.Get(_on);
        return _props.Seats.GetState(who) == SeatStateType.Seated;
    }
}
