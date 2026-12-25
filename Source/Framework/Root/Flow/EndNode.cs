namespace Straylight.Framework.Flow;

/// <summary>Ends the whole run, every branch of it: <c>{ "type": "end" }</c>.</summary>
public sealed class EndNode : FlowNode
{
    public override FlowStatusType Update(FlowRun run, float seconds)
    {
        run.Finish();
        return FlowStatusType.Done;
    }
}
