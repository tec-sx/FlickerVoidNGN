using System.IO;
using System.Text.Json;

namespace Straylight.Framework.Flow;

/// <summary>Waits a time: <c>{ "type": "wait", "seconds": 1.5 }</c>.</summary>
public sealed class WaitNode : FlowNode
{
    public float Seconds;

    public override FlowWaitType WaitsOn
    {
        get
        {
            return FlowWaitType.Time;
        }
    }

    public override void Enter(FlowRun run)
    {
        run.WakeAfter(Seconds);
    }

    public override FlowStatusType Update(FlowRun run, float seconds)
    {
        float left = Seconds - run.TimeInNode;
        if (left <= 0)
        {
            return FlowStatusType.Done;
        }

        run.WakeAfter(left);
        return FlowStatusType.Waiting;
    }

    internal static FlowNode Read(JsonElement data)
    {
        WaitNode node = new WaitNode();
        JsonElement seconds;
        if (!data.TryGetProperty("seconds", out seconds) || seconds.ValueKind != JsonValueKind.Number)
        {
            throw new InvalidDataException("A wait node has its seconds.");
        }

        node.Seconds = seconds.GetSingle();
        return node;
    }
}
