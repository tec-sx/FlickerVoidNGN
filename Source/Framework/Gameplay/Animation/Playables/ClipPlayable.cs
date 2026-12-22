using System;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Poses;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Playables;

/// <summary>
/// A clip played on a body at a rate, looping as the clip does unless told otherwise; its phase is its share of the clip played,
/// and a clip whose root motion moves the actor gives the move of each step.
/// </summary>
public sealed class ClipPlayable : Playable
{
    private readonly ClipBinding _binding;
    private readonly float _rate;
    private readonly bool? _loop;
    public ClipBinding Binding => _binding;

    public float Rate => _rate;

    public bool Loop
    {
        get
        {
            return _loop ?? _binding.Clip.Loop;
        }
    }

    public override void Step(ref SamplerState state, float seconds, PlayableContext context)
    {
        Clip clip = _binding.Clip;
        int wraps;
        float time = ClipTime.Step(clip, Loop, state.Time, seconds, _rate, context.Events, out wraps);
        if (clip.RootMotion == RootMotionMode.Animation)
        {
            JointTransform motion = clip.GetRootMotion(state.Time, time, wraps);
            context.AddRootMotion(motion);
        }

        state.Time = time;
        state.Phase = clip.Duration > 0 ? time / clip.Duration : 0;
        ClipWarps.Open(clip, time, _rate, context.WarpList);
    }

    public override bool IsDone(in SamplerState state)
    {
        return !Loop && state.Time >= _binding.Clip.Duration;
    }

    public override void Sample(in SamplerState state, PoseBuffer output, ReadOnlySpan<float> need, PlayableContext context)
    {
        ClipSampler.Sample(_binding, state.Time, Loop, output, need);
    }

    public ClipPlayable(ClipBinding binding, float rate = 1, bool? loop = null)
    {
        _binding = binding;
        _rate = rate;
        _loop = loop;
    }
}
