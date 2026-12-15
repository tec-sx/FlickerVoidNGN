using System.Collections.Generic;
using System.Text.Json;

using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Animation.Graphs.Nodes;

/// <summary>Its pose With while the character holds its tag or one below it, and its pose Without otherwise.</summary>
public sealed class SwitchByTagNode : PoseNode
{
    private const int With = 0;
    private const int Without = 1;
    private static readonly GraphPin[] InputPins = new GraphPin[] { GraphPin.Pose("With"), GraphPin.Pose("Without") };

    public Tag Tag;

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
        int pin = context.HasTag(Tag) ? With : Without;
        context.Memory[0] = pin;
        context.Read(pin);
    }

    protected internal override void Evaluate(NodeContext context)
    {
        int pin = (int)context.Memory[0];
        context.CopyToOutput(pin);
    }

    protected override void ReadFields(JsonElement data, AnimationReader reader)
    {
        Tag = reader.ReadTag(data, "tag", Tag);
    }
}
