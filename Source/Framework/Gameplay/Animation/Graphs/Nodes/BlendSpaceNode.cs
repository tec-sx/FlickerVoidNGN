using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

using Straylight.Framework.Gameplay.Animation.BlendSpaces;

namespace Straylight.Framework.Gameplay.Animation.Graphs.Nodes;

/// <summary>
/// A blend space played from its start at a rate, which may be wired, looping as its clips do unless told otherwise; it takes a
/// value pin per axis of the blend space, named after the axis, and its phase moves on only in frames its pose is read.
/// </summary>
public sealed class BlendSpaceNode : PoseNode
{
    private const int RatePin = 0;

    /// <summary>The content path of the blend space.</summary>
    public string BlendSpace = "";

    public float Rate = 1;

    public bool? Loop;

    protected internal override int MemorySize
    {
        get
        {
            return 1;
        }
    }

    protected override IReadOnlyList<GraphPin> Pins
    {
        get
        {
            return new GraphPin[] { GraphPin.Value("Rate", Rate) };
        }
    }

    /// <summary>The rate's pin, then a pin per axis of the blend space, named after it.</summary>
    public override IReadOnlyList<GraphPin> GetInputs(IAnimationAssets assets)
    {
        BlendSpaces.BlendSpace space = assets.FindBlendSpace(BlendSpace)
            ?? throw new InvalidDataException("The pose graph's node " + Id + " plays " + BlendSpace + ", which can't be found.");
        List<GraphPin> pins = new List<GraphPin>(Pins);
        foreach (BlendSpaceAxis axis in space.Axes)
        {
            pins.Add(GraphPin.Value(axis.Name, 0));
        }

        return pins;
    }

    protected internal override object? Compile(GraphCompileContext context)
    {
        return context.BindBlendSpace(BlendSpace);
    }

    protected internal override void Update(NodeContext context)
    {
        BlendSpaceBinding binding = context.Data<BlendSpaceBinding>();
        Span<float> point = stackalloc float[BlendSpaces.BlendSpace.MostAxes];
        ReadPoint(context, binding, point);
        Span<float> memory = context.Memory;
        bool loop = Loop ?? binding.Space.Loop;
        float rate = context.Value(RatePin);
        memory[0] = binding.Step(point, memory[0], context.DeltaTime, rate, loop, context.Instance.EventList, out _, out _);
    }

    protected internal override void Evaluate(NodeContext context)
    {
        BlendSpaceBinding binding = context.Data<BlendSpaceBinding>();
        Span<float> point = stackalloc float[BlendSpaces.BlendSpace.MostAxes];
        ReadPoint(context, binding, point);
        binding.Sample(point, context.Memory[0], context.Output, context.Scratch, context.Need);
    }

    private static void ReadPoint(NodeContext context, BlendSpaceBinding binding, Span<float> point)
    {
        int axes = binding.Space.Axes.Count;
        for (int axis = 0; axis < axes; axis++)
        {
            point[axis] = context.Value(RatePin + 1 + axis);
        }
    }

    protected override void ReadFields(JsonElement data, AnimationReader reader)
    {
        BlendSpace = reader.ReadString(data, "blendSpace", BlendSpace);
        Rate = reader.ReadFloat(data, "rate", Rate);
        Loop = reader.ReadOptionalBool(data, "loop", Loop);
    }
}
