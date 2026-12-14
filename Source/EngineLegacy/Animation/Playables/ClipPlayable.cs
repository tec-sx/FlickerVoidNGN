using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Poses;
using FlickerVoid.EngineLegacy.Animation.Skeletons;

namespace FlickerVoid.EngineLegacy.Animation.Playables;

/// <summary>
/// A clip played on a body at a rate, looping as the clip does unless told otherwise; its phase is its share of the clip played,
/// and a clip whose root motion moves the character gives the move of each step.
/// </summary>
public sealed class ClipPlayable(ClipBinding binding, float rate = 1, bool? loop = null) : Playable
{
    public ClipBinding Binding => binding;

    public float Rate => rate;

    public bool Loop => loop ?? binding.Clip.Loop;

    public override void Step(ref SamplerState state, float seconds, PlayableContext context)
    {
        Clip clip = binding.Clip;
        float time = ClipTime.Step(clip, Loop, state.Time, seconds, rate, context.Events, out int wraps);
        if (clip.RootMotion == RootMotionMode.Animation)
        {
            JointTransform motion = clip.GetRootMotion(state.Time, time, wraps);
            context.AddRootMotion(motion);
        }

        state.Time = time;
        state.Phase = clip.Duration > 0 ? time / clip.Duration : 0;
        ClipWarps.Open(clip, time, rate, context.WarpList);
    }

    public override bool IsDone(in SamplerState state) => !Loop && state.Time >= binding.Clip.Duration;

    public override void Sample(in SamplerState state, PoseBuffer output, ReadOnlySpan<float> need, PlayableContext context)
    {
        ClipSampler.Sample(binding, state.Time, Loop, output, need);
    }
}
