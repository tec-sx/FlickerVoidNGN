using System;
using System.Collections.Generic;
using System.Text.Json;
using Straylight.Framework.Gameplay.Animation.Poses;

namespace Straylight.Framework.Gameplay.Animation.Graphs.Nodes;

/// <summary>
/// Lays pose Layer over pose Base by its weight times the skeleton's mask, joint by joint, so a soft mask shares a body's middle
/// between the two; Layer decodes only the joints the mask weighs, and Base, at a whole weight, only those it leaves.
/// </summary>
public sealed class BlendByMaskNode : PoseNode
{
    private const int Base = 0;
    private const int Layer = 1;
    private const int WeightPin = 2;

    /// <summary>The name of the skeleton's mask.</summary>
    public string Mask = "";

    public float Weight = 1;

    protected override IReadOnlyList<GraphPin> Pins
    {
        get
        {
            return new GraphPin[] { GraphPin.Pose("Base"), GraphPin.Pose("Layer"), GraphPin.Value("Weight", Weight) };
        }
    }

    protected internal override object? Compile(GraphCompileContext context)
    {
        return context.FindMask(Mask);
    }

    protected internal override void Update(NodeContext context)
    {
        context.Read(Base);
        float weight = ReadWeight(context);
        if (weight > 0)
        {
            context.Read(Layer);
        }
    }

    protected internal override void Evaluate(NodeContext context)
    {
        float weight = ReadWeight(context);
        if (weight <= 0)
        {
            context.CopyToOutput(Base);
            return;
        }

        PoseBuffer under = context.Pose(Base);
        PoseBuffer over = context.Pose(Layer);
        float[] mask = context.Data<float[]>();
        PoseMath.BlendMasked(under, over, weight, mask, context.Output);
    }

    protected internal override void Need(NeedContext context)
    {
        float[] mask = context.Data<float[]>();
        context.PassInside(Layer, mask);
        if (!context.IsLinked(WeightPin) && context.Default(WeightPin) >= 1)
        {
            context.PassOutside(Base, mask);
        }
        else
        {
            context.Pass(Base);
        }
    }

    private static float ReadWeight(NodeContext context)
    {
        float weight = context.Value(WeightPin);
        return Math.Clamp(weight, 0, 1);
    }

    protected override void ReadFields(JsonElement data, AnimationReader reader)
    {
        Mask = reader.ReadString(data, "mask", Mask);
        Weight = reader.ReadFloat(data, "weight", Weight, 0, 1);
    }
}
