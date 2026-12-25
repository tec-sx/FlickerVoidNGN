using System.IO;
using System.Text.Json;
using Straylight.Framework.Reading;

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

    internal static FlowNode Read(FieldReader fields)
    {
        WaitNode node = new WaitNode();
        node.Seconds = fields.Number("seconds"u8, -1, 0, FieldReader.MostNumber);
        if (node.Seconds < 0)
        {
            fields.Tell("seconds"u8, "is left out.");
        }

        return node;
    }
}
