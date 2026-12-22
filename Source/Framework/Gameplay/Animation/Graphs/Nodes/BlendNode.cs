using System;
using System.Collections.Generic;
using System.Text.Json;
using Straylight.Framework.Gameplay.Animation.Poses;

namespace Straylight.Framework.Gameplay.Animation.Graphs.Nodes;

/// <summary>
/// Blends from pose A toward pose B by its weight, 0 giving A and 1 giving B, reading only the poses it shows. A chain of
/// blends, each the next one's A, compiles into one node that sums the chain's poses and normalises them once.
/// </summary>
public sealed class BlendNode : PoseNode
{
    internal const int A = 0;
    internal const int B = 1;
    internal const int WeightPin = 2;

    public float Weight = 0.5f;

    protected override IReadOnlyList<GraphPin> Pins
    {
        get
        {
            return new GraphPin[] { GraphPin.Pose("A"), GraphPin.Pose("B"), GraphPin.Value("Weight", Weight) };
        }
    }

    protected internal override void Update(NodeContext context)
    {
        float weight = ReadWeight(context);
        if (weight < 1)
        {
            context.Read(A);
        }

        if (weight > 0)
        {
            context.Read(B);
        }
    }

    protected internal override void Evaluate(NodeContext context)
    {
        float weight = ReadWeight(context);
        if (weight <= 0)
        {
            context.CopyToOutput(A);
            return;
        }

        if (weight >= 1)
        {
            context.CopyToOutput(B);
            return;
        }

        PoseBuffer from = context.Pose(A);
        PoseBuffer to = context.Pose(B);
        PoseMath.Blend(from, to, weight, context.Output);
    }

    private static float ReadWeight(NodeContext context)
    {
        float weight = context.Value(WeightPin);
        return Math.Clamp(weight, 0, 1);
    }

    protected override void ReadFields(JsonElement data, AnimationReader reader)
    {
        Weight = reader.ReadFloat(data, "weight", Weight, 0, 1);
    }
}
