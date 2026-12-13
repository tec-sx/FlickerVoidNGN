using Arch.Core;

using FlickerVoid.EngineLegacy.Animation.Animators;
using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Poses;

namespace FlickerVoid.EngineLegacy.Animation.Frames;

/// <summary>One mesh playing a take of its own rig, as a <see cref="MeshAnimator"/> asks: the rig's shared playback, the take and the time.</summary>
internal sealed class MeshCharacter : Character
{
    private readonly PoseBuffer _pose;
    private bool _posed;

    public MeshCharacter(Entity entity, string mesh, RigPlayback playback, int version)
        : base(entity, mesh, playback.Binding, playback.Reach, version)
    {
        Playback = playback;
        _pose = playback.Body.CreatePose();
    }

    public RigPlayback Playback { get; }

    /// <summary>The take's name as the animator named it, and the take it found.</summary>
    public string? TakeName { get; private set; }

    /// <summary>The clip in memory the animator played in place of the take, or null.</summary>
    public Clip? Clip { get; private set; }

    public PlayedTake? Take { get; private set; }

    public float Time { get; private set; }

    public override bool Scaled => Take?.Scaled ?? Binding.IsScaled;

    protected override PoseBuffer Pose => _pose;

    /// <summary>
    /// Plays the named take from <paramref name="time"/> on by <paramref name="step"/> seconds and returns where it got to: a
    /// looping take's time wraps at its end, so it never grows past what a float holds well, and any other holds at its end. A
    /// <paramref name="clip"/> in memory plays in place of the take. The pose changes when the take or the time did, or it was never posed.
    /// </summary>
    public float Play(string? takeName, Clip? clip, float time, float step)
    {
        bool sameTake = _posed && string.Equals(takeName, TakeName, StringComparison.Ordinal) && ReferenceEquals(clip, Clip);
        if (!sameTake)
        {
            TakeName = takeName;
            Clip = clip;
            Take = clip is null ? Playback.FindTake(takeName) : Playback.Bind(clip);
        }

        float advanced = Advance(time, step);
        Changed = !sameTake || advanced != Time;
        Time = advanced;
        return advanced;
    }

    public override void Update()
    {
        if (!Changed && _posed)
        {
            return;
        }

        if (Take is { } take)
        {
            ClipSampler.Sample(take.Binding, Time, _pose);
        }
        else
        {
            _pose.CopyFrom(Playback.Body.RestPose);
        }

        _posed = true;
    }

    private float Advance(float time, float step)
    {
        float advanced = time + step;
        if (Take is not { } take || step == 0)
        {
            return advanced;
        }

        Clip clip = take.Binding.Clip;
        float duration = clip.Duration;
        if (duration <= 0)
        {
            return 0;
        }

        if (!clip.Loop)
        {
            return Math.Clamp(advanced, 0, duration);
        }

        float wrapped = advanced % duration;
        if (wrapped < 0)
        {
            wrapped += duration;
        }

        return wrapped;
    }
}
