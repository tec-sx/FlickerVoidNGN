namespace Straylight.Framework.Flow;

/// <summary>Where a run begins: <c>{ "type": "start" }</c>, done at once.</summary>
public sealed class StartNode : FlowNode
{
    public override FlowStatusType Update(FlowRun run, float seconds)
    {
        return FlowStatusType.Done;
    }
}
