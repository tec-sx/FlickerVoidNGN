using System;
using System.Collections.Generic;
using System.Text.Json;

using Straylight.Framework.Gameplay.Animation.Poses;

namespace Straylight.Framework.Gameplay.Animation.Graphs.Nodes;

/// <summary>Takes every joint its mask weighs above 0 whole from pose Layer, and the rest from pose Base.</summary>
public sealed class OverrideNode : PoseNode
{
    private const int Base = 0;
    private const int Layer = 1;

    /// <summary>The name of the skeleton's mask.</summary>
    public string Mask = "";

    protected override IReadOnlyList<GraphPin> Pins
    {
        get
        {
            return new GraphPin[] { GraphPin.Pose("Base"), GraphPin.Pose("Layer") };
        }
    }

    protected internal override object? Compile(GraphCompileContext context)
    {
        return context.FindMaskJoints(Mask);
    }

    protected internal override void Evaluate(NodeContext context)
    {
        PoseBuffer under = context.Pose(Base);
        PoseBuffer over = context.Pose(Layer);
        float[] joints = context.Data<float[]>();
        PoseMath.BlendMasked(under, over, 1, joints, context.Output);
    }

    protected internal override void Need(NeedContext context)
    {
        float[] joints = context.Data<float[]>();
        context.PassOutside(Base, joints);
        context.PassInside(Layer, joints);
    }

    protected override void ReadFields(JsonElement data, AnimationReader reader)
    {
        Mask = reader.ReadString(data, "mask", Mask);
    }
}
