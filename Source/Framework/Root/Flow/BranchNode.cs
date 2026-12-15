using Straylight.Framework.Rules;

namespace Straylight.Framework.Flow;

/// <summary>Goes on by output "true" (0) when its conditions hold, else by "false" (1): <c>{ "type": "branch", "conditions": [ ... ] }</c>.</summary>
public sealed class BranchNode : FlowNode
{
    public ConditionSet Conditions = ConditionSet.Empty;

    public override FlowStatusType Update(FlowRun run, float seconds)
    {
        RuleContext context = run.Context;
        if (Conditions.Evaluate(context))
        {
            run.Continue(this, 0);
        }
        else
        {
            run.Continue(this, 1);
        }

        return FlowStatusType.Done;
    }
}
