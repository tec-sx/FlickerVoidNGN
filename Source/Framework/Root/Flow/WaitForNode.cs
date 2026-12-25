using Straylight.Framework.Rules;

namespace Straylight.Framework.Flow;

/// <summary>Waits until its conditions hold, asked again only when facts or tags changed: <c>{ "type": "waitFor", "conditions": [ ... ] }</c>.</summary>
public sealed class WaitForNode : FlowNode
{
    public ConditionSet Conditions = ConditionSet.Empty;

    public override FlowWaitType WaitsOn
    {
        get
        {
            return FlowWaitType.Facts;
        }
    }

    public override FlowStatusType Update(FlowRun run, float seconds)
    {
        RuleContext context = run.Context;
        if (Conditions.Evaluate(context))
        {
            return FlowStatusType.Done;
        }

        return FlowStatusType.Waiting;
    }
}
