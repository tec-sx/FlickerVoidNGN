using System;
using System.Collections.Generic;
using System.Globalization;
using Straylight.Framework.Gameplay.Animation.Poses;

namespace Straylight.Framework.Gameplay.Animation.Graphs.Nodes;

/// <summary>
/// A chain of blends, each the next one's A, as the compiler fuses it: one weighted sum of the chain's poses, each weighed by its
/// share of the blends' weights and added as soon as it is worked out, normalised once at the end.
/// </summary>
internal sealed class FusedBlendNode : PoseNode
{
    private readonly GraphPin[] _pins;
    private readonly int _poses;

    /// <summary>A chain of the blends' weights, innermost first, whose poses are the innermost's A and then each blend's B.</summary>
    public FusedBlendNode(string id, IReadOnlyList<float> weights)
    {
        Id = id;
        _poses = weights.Count + 1;
        _pins = new GraphPin[_poses + weights.Count];
        for (int pose = 0; pose < _poses; pose++)
        {
            string name = pose.ToString(CultureInfo.InvariantCulture);
            _pins[pose] = GraphPin.Pose(name);
        }

        for (int weight = 0; weight < weights.Count; weight++)
        {
            _pins[_poses + weight] = GraphPin.Value("Weight" + (weight + 1), weights[weight]);
        }
    }

    protected internal override int MemorySize => _poses;

    internal override bool RunsPerInput
    {
        get
        {
            return true;
        }
    }

    protected override IReadOnlyList<GraphPin> Pins => _pins;

    /// <summary>Works out each pose's share, outermost blend first, keeping it for the evaluation, and reads the poses with a share.</summary>
    protected internal override void Update(NodeContext context)
    {
        Span<float> shares = context.Memory;
        float carried = 1;
        for (int pose = _poses - 1; pose >= 1; pose--)
        {
            float value = context.Value(_poses + pose - 1);
            float weight = Math.Clamp(value, 0, 1);
            shares[pose] = weight * carried;
            carried *= 1 - weight;
        }

        shares[0] = carried;
        for (int pose = 0; pose < _poses; pose++)
        {
            if (shares[pose] > 0)
            {
                context.Read(pose);
            }
        }
    }

    protected internal override void Evaluate(NodeContext context)
    {
        int pose = context.Part;
        float share = context.Memory[pose];
        PoseBuffer output = context.Output;
        if (pose == 0 && share > 0)
        {
            PoseBuffer first = context.Pose(0);
            PoseMath.Weigh(first, share, output);
        }
        else if (pose == 0)
        {
            output.Data.Clear();
        }
        else if (share > 0)
        {
            PoseBuffer next = context.Pose(pose);
            PoseMath.Accumulate(output, next, share);
        }

        if (pose == _poses - 1)
        {
            PoseMath.NormalizeRotations(output);
        }
    }
}
