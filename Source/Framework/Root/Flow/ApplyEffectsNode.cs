using Straylight.Framework.Rules;

namespace Straylight.Framework.Flow;

/// <summary>Applies its effects, in order, and goes on: <c>{ "type": "applyEffects", "effects": [ ... ] }</c>.</summary>
public sealed class ApplyEffectsNode : FlowNode
{
    public EffectList Effects = EffectList.Empty;

    public override FlowStatusType Update(FlowRun run, float seconds)
    {
        RuleContext context = run.Context;
        Effects.Apply(context);
        return FlowStatusType.Done;
    }
}
