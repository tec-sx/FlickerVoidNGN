using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Props.Rules;

/// <summary>
/// The effects "sit", which sends the instigator to a free seat of the target, or to the nearest within a <c>radius</c>, to sit down
/// there, and "standUp", which has the instigator get up.
/// </summary>
internal sealed class SeatEffect : Effect
{
    private readonly PropTable _props;
    private readonly SeatAsk _ask;
    private readonly bool _run;
    private readonly bool _sits;

    public SeatEffect(PropTable props, SeatAsk ask, bool run, bool sits)
    {
        _props = props;
        _ask = ask;
        _run = run;
        _sits = sits;
    }

    public override void Apply(in RuleContext context)
    {
        Entity prop;
        int seat;
        if (!_sits)
        {
            _props.Seats.Leave(context.Instigator);
        }
        else if (_ask.TryFind(in context, out prop, out seat))
        {
            _props.Seats.Send(context.Instigator, prop, seat, _run);
        }
    }
}
