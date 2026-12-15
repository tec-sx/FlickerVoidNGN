using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Graphs.Nodes;

/// <summary>
/// Follows its input as a critically damped spring that settles in about its time without overshooting, as Game Programming Gems
/// 4's smooth damp; it starts at its input.
/// </summary>
public sealed class SpringNode : ValueNode
{
    private static readonly GraphPin[] InputPins = new GraphPin[] { GraphPin.Value("In") };

    /// <summary>The seconds the spring takes to settle, roughly.</summary>
    public float Time = 0.2f;

    protected internal override int MemorySize
    {
        get
        {
            return 3;
        }
    }

    protected override IReadOnlyList<GraphPin> Pins => InputPins;

    protected internal override float Evaluate(NodeContext context)
    {
        Span<float> memory = context.Memory;
        float target = context.Value(0);
        if (memory[2] < 0.5f || Time <= 0)
        {
            memory[0] = target;
            memory[1] = 0;
            memory[2] = 1;
            return target;
        }

        float seconds = MathF.Abs(context.DeltaTime);
        float omega = 2 / Time;
        float x = omega * seconds;
        float decay = 1 / (1 + x + (0.48f * x * x) + (0.235f * x * x * x));
        float change = memory[0] - target;
        float carried = (memory[1] + (omega * change)) * seconds;
        float velocity = (memory[1] - (omega * carried)) * decay;
        float value = target + ((change + carried) * decay);
        if ((change < 0) == (value > target))
        {
            value = target;
            velocity = 0;
        }

        memory[0] = value;
        memory[1] = velocity;
        return value;
    }

    protected override void ReadFields(JsonElement data, AnimationReader reader)
    {
        Time = reader.ReadFloat(data, "time", Time);
    }
}
