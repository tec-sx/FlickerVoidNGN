using System.Numerics;

using FlickerVoid.Engine.Animation.Clips;
using FlickerVoid.Engine.Animation.Poses;
using FlickerVoid.Engine.Animation.Skeletons;

namespace FlickerVoid.Engine.Animation.BlendSpaces;

/// <summary>
/// A blend space matched to a body, its clips bound, played with one phase: a step moves every example's clip on by the same
/// share of its length, the blended length being the examples' lengths by weight, so feet stay in step whatever the lengths.
/// Beyond the examples' places on a speed axis the play goes faster or slower to keep up with the speed asked for. Made once per
/// blend space and body, and shared by every character playing it.
/// </summary>
public sealed class BlendSpaceBinding
{
    /// <summary>The weight above which an example is sampled alone.</summary>
    private const float Whole = 0.9999f;

    /// <summary>The weight below which an example is left out of the pose.</summary>
    private const float Slight = 1e-5f;

    private readonly ClipBinding[] _clips;

    public BlendSpaceBinding(BlendSpace space, Body body)
    {
        Space = space;
        Body = body;
        _clips = new ClipBinding[space.Clips.Count];
        for (int clip = 0; clip < _clips.Length; clip++)
        {
            _clips[clip] = new ClipBinding(space.Clips[clip], body);
        }
    }

    public BlendSpace Space { get; }

    public Body Body { get; }

    public IReadOnlyList<ClipBinding> Clips => _clips;

    /// <summary>
    /// The phase <paramref name="seconds"/> after <paramref name="phase"/> at the point, at the rate, adding the events the clip
    /// weighing most passes and giving the move of the clips whose root motion moves the character, blended by weight with the
    /// rest standing still; <paramref name="moves"/> is false when none weighs.
    /// </summary>
    internal float Step(ReadOnlySpan<float> point, float phase, float seconds, float rate, bool loop, List<PassedClipEvent> events, out JointTransform motion, out bool moves)
    {
        motion = JointTransform.Identity;
        moves = false;
        Span<float> examples = stackalloc float[Space.ExampleCount];
        Span<float> weights = stackalloc float[_clips.Length];
        Weigh(point, examples, weights);
        float length = 0;
        int heaviest = 0;
        for (int clip = 0; clip < weights.Length; clip++)
        {
            length += weights[clip] * _clips[clip].Clip.Duration;
            if (weights[clip] > weights[heaviest])
            {
                heaviest = clip;
            }
        }

        if (length <= 0)
        {
            return 0;
        }

        float speedRate = FindSpeedRate(point, examples);
        float played = rate * speedRate;
        float next = Advance(phase, seconds * played / length, loop, out int wraps);
        Clip lead = _clips[heaviest].Clip;
        float leadRate = played * lead.Duration / length;
        float leadTime = phase * lead.Duration;
        ClipTime.Step(lead, loop, leadTime, seconds, leadRate, events, out _);
        moves = BlendRootMotion(weights, phase, next, wraps, out motion);
        return next;
    }

    /// <summary>Writes the pose at the point and phase into the output, each clip sampled at the phase's share of its length; the scratch holds each in turn.</summary>
    internal void Sample(ReadOnlySpan<float> point, float phase, PoseBuffer output, PoseBuffer scratch, ReadOnlySpan<float> need)
    {
        Span<float> examples = stackalloc float[Space.ExampleCount];
        Span<float> weights = stackalloc float[_clips.Length];
        Weigh(point, examples, weights);
        bool started = false;
        for (int clip = 0; clip < weights.Length; clip++)
        {
            float weight = weights[clip];
            if (weight < Slight)
            {
                continue;
            }

            ClipBinding binding = _clips[clip];
            float time = phase * binding.Clip.Duration;
            if (weight >= Whole)
            {
                ClipSampler.Sample(binding, time, output, need);
                return;
            }

            if (!started)
            {
                ClipSampler.Sample(binding, time, output, need);
                PoseMath.Weigh(output, weight, output);
                started = true;
                continue;
            }

            ClipSampler.Sample(binding, time, scratch, need);
            PoseMath.Accumulate(output, scratch, weight);
        }

        PoseMath.NormalizeRotations(output);
    }

    /// <summary>The examples' weights at the point and the same summed by clip.</summary>
    private void Weigh(ReadOnlySpan<float> point, Span<float> examples, Span<float> clips)
    {
        Space.Weigh(point, examples);
        clips.Clear();
        for (int example = 0; example < examples.Length; example++)
        {
            clips[Space.GetClipIndex(example)] += examples[example];
        }
    }

    /// <summary>
    /// How much faster the play goes to keep up with a speed beyond the examples' on the speed axis: the speed asked for over the
    /// speed the weighed examples stand at; 1 within their speeds, or with no speed axis.
    /// </summary>
    private float FindSpeedRate(ReadOnlySpan<float> point, ReadOnlySpan<float> examples)
    {
        int axis = Space.SpeedAxis;
        if (axis < 0)
        {
            return 1;
        }

        float asked = axis < point.Length ? point[axis] : 0;
        if (asked >= Space.GetMinimum(axis) && asked <= Space.GetMaximum(axis))
        {
            return 1;
        }

        float blended = 0;
        for (int example = 0; example < examples.Length; example++)
        {
            blended += examples[example] * Space.GetPosition(example, axis);
        }

        if (blended <= 1e-4f)
        {
            return 1;
        }

        return MathF.Max(0, asked) / blended;
    }

    /// <summary>
    /// The phase moved on by the share, wrapping when it loops (at most two loops a step either way, as a clip's time, counted
    /// negative backwards) and held at its ends when not.
    /// </summary>
    private static float Advance(float phase, float share, bool loop, out int wraps)
    {
        wraps = 0;
        float moved = phase + share;
        if (!loop)
        {
            return Math.Clamp(moved, 0, 1);
        }

        float turns = MathF.Floor(moved);
        float next = moved - turns;
        wraps = Math.Clamp((int)turns, -2, 2);
        return next;
    }

    /// <summary>The moves of the clips whose root motion moves the character over the step, summed by weight with the rest standing still.</summary>
    private bool BlendRootMotion(ReadOnlySpan<float> weights, float phase, float next, int wraps, out JointTransform motion)
    {
        motion = JointTransform.Identity;
        Quaternion turn = default;
        Vector3 move = Vector3.Zero;
        float moving = 0;
        for (int clip = 0; clip < weights.Length; clip++)
        {
            float weight = weights[clip];
            Clip played = _clips[clip].Clip;
            if (weight <= 0 || played.RootMotion != RootMotionMode.Animation)
            {
                continue;
            }

            float from = phase * played.Duration;
            float to = next * played.Duration;
            JointTransform step = played.GetRootMotion(from, to, wraps);
            Quaternion rotation = step.Rotation;
            if (rotation.W < 0)
            {
                rotation = -rotation;
            }

            turn += rotation * weight;
            move += step.Translation * weight;
            moving += weight;
        }

        if (moving <= 0)
        {
            return false;
        }

        float still = MathF.Max(0, 1 - moving);
        Quaternion summed = turn + (Quaternion.Identity * still);
        Quaternion whole = Quaternion.Normalize(summed);
        motion = new JointTransform(whole, move, Vector3.One);
        return true;
    }
}
