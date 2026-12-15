using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;

using Straylight.Framework.Gameplay.Animation.Poses;

namespace Straylight.Framework.Gameplay.Animation.Graphs.Nodes;

/// <summary>
/// Blends the two poses whose positions lie either side of its value, as a blend space of whole poses along one line; below the
/// first position it gives the first pose and above the last the last. Its pose pins are numbered from 0, one per position.
/// </summary>
public sealed class BlendByValueNode : PoseNode
{
    private const int ValuePin = 0;

    /// <summary>Where along the value each pose lies, each above the one before.</summary>
    public List<float> Positions = new List<float>();

    protected internal override int MemorySize
    {
        get
        {
            return 2;
        }
    }

    protected override IReadOnlyList<GraphPin> Pins
    {
        get
        {
            GraphPin[] pins = new GraphPin[Positions.Count + 1];
            pins[ValuePin] = GraphPin.Value("Value");
            for (int pose = 0; pose < Positions.Count; pose++)
            {
                string name = pose.ToString(CultureInfo.InvariantCulture);
                pins[pose + 1] = GraphPin.Pose(name);
            }

            return pins;
        }
    }

    protected internal override object? Compile(GraphCompileContext context)
    {
        bool rising = Positions.Count >= 2;
        for (int position = 1; position < Positions.Count; position++)
        {
            rising &= Positions[position] > Positions[position - 1];
        }

        if (!rising)
        {
            throw context.Error("needs two positions or more, each above the one before.");
        }

        return null;
    }

    /// <summary>Finds the two poses around the value and how far between them it lies, keeping both for the evaluation.</summary>
    protected internal override void Update(NodeContext context)
    {
        float value = context.Value(ValuePin);
        int last = Positions.Count - 1;
        int lower = 0;
        float amount = 0;
        if (value >= Positions[last])
        {
            lower = last - 1;
            amount = 1;
        }
        else if (value > Positions[0])
        {
            while (value >= Positions[lower + 1])
            {
                lower++;
            }

            amount = (value - Positions[lower]) / (Positions[lower + 1] - Positions[lower]);
        }

        Span<float> memory = context.Memory;
        memory[0] = lower;
        memory[1] = amount;
        if (amount < 1)
        {
            context.Read(lower + 1);
        }

        if (amount > 0)
        {
            context.Read(lower + 2);
        }
    }

    protected internal override void Evaluate(NodeContext context)
    {
        Span<float> memory = context.Memory;
        int lower = (int)memory[0];
        float amount = memory[1];
        if (amount <= 0)
        {
            context.CopyToOutput(lower + 1);
            return;
        }

        if (amount >= 1)
        {
            context.CopyToOutput(lower + 2);
            return;
        }

        PoseBuffer from = context.Pose(lower + 1);
        PoseBuffer to = context.Pose(lower + 2);
        PoseMath.Blend(from, to, amount, context.Output);
    }

    protected override void ReadFields(JsonElement data, AnimationReader reader)
    {
        Positions = reader.ReadFloatList(data, "positions", Positions);
    }
}
