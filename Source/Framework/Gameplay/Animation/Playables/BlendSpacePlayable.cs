using System;
using System.Collections.Generic;
using Straylight.Framework.Gameplay.Animation.BlendSpaces;
using Straylight.Framework.Gameplay.Animation.Poses;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Playables;

/// <summary>
/// A blend space played on a body at a rate, its point read from the parameters named after its axes, looping as its clips do
/// unless told otherwise; its phase is the share of the blended length played, and its clips whose root motion moves the
/// actor give the move of each step, blended by weight.
/// </summary>
public sealed class BlendSpacePlayable : Playable
{
    private readonly BlendSpaceBinding _binding;
    private readonly float _rate;
    private readonly bool? _loop;
    public BlendSpaceBinding Binding => _binding;

    public float Rate => _rate;

    public bool Loop
    {
        get
        {
            return _loop ?? _binding.Space.Loop;
        }
    }

    public override void Step(ref SamplerState state, float seconds, PlayableContext context)
    {
        Span<float> point = stackalloc float[BlendSpace.MostAxes];
        ReadPoint(context, point);
        JointTransform motion;
        bool moves;
        float phase = _binding.Step(point, state.Phase, seconds, _rate, Loop, context.Events, out motion, out moves);
        if (moves)
        {
            context.AddRootMotion(motion);
        }

        state.Phase = phase;
    }

    public override void Sample(in SamplerState state, PoseBuffer output, ReadOnlySpan<float> need, PlayableContext context)
    {
        Span<float> point = stackalloc float[BlendSpace.MostAxes];
        ReadPoint(context, point);
        _binding.Sample(point, state.Phase, output, context.Scratch, need);
    }

    private void ReadPoint(PlayableContext context, Span<float> point)
    {
        IReadOnlyList<BlendSpaceAxis> axes = _binding.Space.Axes;
        for (int axis = 0; axis < axes.Count; axis++)
        {
            point[axis] = context.Parameter(axes[axis].Name);
        }
    }

    public BlendSpacePlayable(BlendSpaceBinding binding, float rate = 1, bool? loop = null)
    {
        _binding = binding;
        _rate = rate;
        _loop = loop;
    }
}
