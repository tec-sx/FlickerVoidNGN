using Straylight.Framework.Flow;
using Straylight.Framework.Rules;

namespace Straylight.Samples.Courtyard;

/// <summary>Sends a signal to every walker, tells it in the HUD's notes and goes on: <c>{ "type": "ring", "signal": "Signal.Bell" }</c>.</summary>
public sealed class RingNode : FlowNode
{
    private readonly CourtyardKit _kit;
    private readonly Tag _signal;

    public RingNode(CourtyardKit kit, Tag signal)
    {
        _kit = kit;
        _signal = signal;
    }

    public override FlowStatusType Update(FlowRun run, float seconds)
    {
        _kit.Game.Behaviour.Signal(_kit.Walkers.Entities, _signal);
        if (_kit.Interface is not null)
        {
            _kit.Interface.Ring();
        }
        return FlowStatusType.Done;
    }
}
