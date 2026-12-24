using Straylight.Framework.Flow;
using Straylight.Framework.Rules;

namespace Straylight.Samples.Courtyard;

/// <summary>Sends a signal to every walker, tells it in the HUD's notes and goes on: <c>{ "type": "ring", "signal": "Signal.Bell" }</c>.</summary>
public sealed class RingNode : FlowNode
{
    private readonly CourtyardGame _yard;
    private readonly Tag _signal;

    public RingNode(CourtyardGame yard, Tag signal)
    {
        _yard = yard;
        _signal = signal;
    }

    public override FlowStatusType Update(FlowRun run, float seconds)
    {
        _yard.Game.Behaviour.Signal(_yard.Walkers.Entities, _signal);
        if (_yard.Interface is not null)
        {
            _yard.Interface.Ring();
        }
        return FlowStatusType.Done;
    }
}
