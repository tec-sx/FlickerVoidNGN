using System;
using System.Collections.Generic;
using System.Text.Json;

using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Playables;

namespace Straylight.Framework.Gameplay.Animation.Graphs.Nodes;

/// <summary>
/// A clip played from its start at a rate, which may be wired, looping as the clip does unless told otherwise; its time moves on
/// only in frames its pose is read.
/// </summary>
public sealed class ClipNode : PoseNode
{
    private const int RatePin = 0;

    /// <summary>The content path of the clip.</summary>
    public string Clip = "";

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

    protected internal override object? Compile(GraphCompileContext context)
    {
        return context.BindClip(Clip);
    }

    protected internal override void Update(NodeContext context)
    {
        ClipBinding binding = context.Data<ClipBinding>();
        Span<float> memory = context.Memory;
        bool loop = Loop ?? binding.Clip.Loop;
        float rate = context.Value(RatePin);
        memory[0] = ClipTime.Step(binding.Clip, loop, memory[0], context.DeltaTime, rate, context.Instance.EventList, out _);
        ClipWarps.Open(binding.Clip, memory[0], rate, context.Instance.WarpList);
    }

    protected internal override void Evaluate(NodeContext context)
    {
        ClipBinding binding = context.Data<ClipBinding>();
        bool loop = Loop ?? binding.Clip.Loop;
        ClipSampler.Sample(binding, context.Memory[0], loop, context.Output, context.Need);
    }

    protected override void ReadFields(JsonElement data, AnimationReader reader)
    {
        Clip = reader.ReadString(data, "clip", Clip);
        Rate = reader.ReadFloat(data, "rate", Rate);
        Loop = reader.ReadOptionalBool(data, "loop", Loop);
    }
}
