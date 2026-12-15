using System.Collections.Generic;
using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Graphs.Nodes;

/// <summary>Its pose Near nearer than its level of detail and its pose Far from that level on, so far characters run less of the graph.</summary>
public sealed class SwitchByLodNode : PoseNode
{
    private const int Near = 0;
    private const int Far = 1;
    private static readonly GraphPin[] InputPins = new GraphPin[] { GraphPin.Pose("Near"), GraphPin.Pose("Far") };

    public int FromLod = 2;

    protected internal override int MemorySize
    {
        get
        {
            return 1;
        }
    }

    protected override IReadOnlyList<GraphPin> Pins => InputPins;

    protected internal override void Update(NodeContext context)
    {
        int pin = Pick(context.Lod);
        context.Memory[0] = pin;
        context.Read(pin);
    }

    protected internal override void Evaluate(NodeContext context)
    {
        int pin = (int)context.Memory[0];
        context.CopyToOutput(pin);
    }

    protected internal override void Need(NeedContext context)
    {
        int pin = Pick(context.Lod);
        context.Pass(pin);
    }

    private int Pick(int lod)
    {
        return lod < FromLod ? Near : Far;
    }

    protected override void ReadFields(JsonElement data, AnimationReader reader)
    {
        FromLod = reader.ReadInt(data, "fromLod", FromLod);
    }
}
