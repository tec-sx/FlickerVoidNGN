using FlickerVoid.EngineLegacy.Animation.BlendSpaces;
using FlickerVoid.EngineLegacy.Animation.Poses;
using FlickerVoid.EngineLegacy.Animation.Skeletons;

namespace FlickerVoid.EngineLegacy.Animation.Playables;

/// <summary>
/// A blend space played on a body at a rate, its point read from the parameters named after its axes, looping as its clips do
/// unless told otherwise; its phase is the share of the blended length played, and its clips whose root motion moves the
/// character give the move of each step, blended by weight.
/// </summary>
public sealed class BlendSpacePlayable(BlendSpaceBinding binding, float rate = 1, bool? loop = null) : Playable
{
    public BlendSpaceBinding Binding => binding;

    public float Rate => rate;

    public bool Loop => loop ?? binding.Space.Loop;

    public override void Step(ref SamplerState state, float seconds, PlayableContext context)
    {
        Span<float> point = stackalloc float[BlendSpace.MostAxes];
        ReadPoint(context, point);
        float phase = binding.Step(point, state.Phase, seconds, rate, Loop, context.Events, out JointTransform motion, out bool moves);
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
        binding.Sample(point, state.Phase, output, context.Scratch, need);
    }

    private void ReadPoint(PlayableContext context, Span<float> point)
    {
        IReadOnlyList<BlendSpaceAxis> axes = binding.Space.Axes;
        for (int axis = 0; axis < axes.Count; axis++)
        {
            point[axis] = context.Parameter(axes[axis].Name);
        }
    }
}
