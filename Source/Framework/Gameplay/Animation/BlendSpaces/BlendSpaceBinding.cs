using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Poses;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.BlendSpaces;

/// <summary>
/// A blend space matched to a body, its clips bound, played with one phase: a step moves every example's clip on by the same
/// share of its length (or of the way through its phase markers), the blended length being the examples' lengths at their rates
/// by weight, so feet stay in step whatever the lengths; unsynced, the phase is seconds and each clip plays on its own time.
/// Beyond the examples' places on a speed axis, within its range, the play goes faster or slower to keep up with the speed asked
/// for, unless the blend space's root motion is none. Made once per blend space and body, and shared by every actor playing it.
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

    public readonly BlendSpace Space;

    public readonly Body Body;

    public IReadOnlyList<ClipBinding> Clips => _clips;

    /// <summary>
    /// The phase <paramref name="seconds"/> after <paramref name="phase"/> at the point, at the rate, adding the events the clip
    /// weighing most passes and giving the move of the clips whose root motion moves the actor, blended by weight with the
    /// rest standing still; <paramref name="moves"/> is false when none weighs.
    /// </summary>
    internal float Step(ReadOnlySpan<float> point, float phase, float seconds, float rate, bool loop, List<PassedClipEvent> events, out JointTransform motion, out bool moves)
    {
        motion = JointTransform.Identity;
        moves = false;
        Span<float> examples = stackalloc float[Space.ExampleCount];
        Span<float> weights = stackalloc float[_clips.Length];
        Weigh(point, examples, weights);
        float length = GetWeighedLength(weights);
        if (length <= 0)
        {
            return 0;
        }

        int heaviest = 0;
        for (int clip = 1; clip < weights.Length; clip++)
        {
            if (weights[clip] > weights[heaviest])
            {
                heaviest = clip;
            }
        }

        float speedRate = FindSpeedRate(point, examples);
        float played = rate * speedRate;
        float next;
        int wraps;
        if (Space.Sync == BlendSpaceSync.None)
        {
            next = AdvanceSeconds(phase, seconds * played, loop, out wraps);
        }
        else
        {
            next = Advance(phase, seconds * played / length, loop, out wraps);
        }

        Clip lead = _clips[heaviest].Clip;
        ClipSpan leadSpan;
        FindSpan(heaviest, phase, next, wraps, out leadSpan);
        float leadRate = played * lead.Duration * Space.GetClipRate(heaviest) / length;
        if (Space.Sync == BlendSpaceSync.None)
        {
            leadRate = played * Space.GetClipRate(heaviest);
        }
        else if (seconds > 0 && leadSpan.Played > 0)
        {
            leadRate = leadSpan.Played / seconds;
        }

        ClipTime.Step(lead, loop, leadSpan.From, seconds, leadRate, events, out _);
        moves = BlendRootMotion(weights, phase, next, wraps, out motion);
        return next;
    }

    /// <summary>The cycle's length in seconds at the point: the examples' lengths at their rates by weight; for an unsynced blend space, its examples' alike.</summary>
    public float GetLength(ReadOnlySpan<float> point)
    {
        Span<float> examples = stackalloc float[Space.ExampleCount];
        Span<float> weights = stackalloc float[_clips.Length];
        Weigh(point, examples, weights);
        return GetWeighedLength(weights);
    }

    /// <summary>The weights by clip at the point, written into <paramref name="weights"/>, one per clip.</summary>
    public void WeighClips(ReadOnlySpan<float> point, Span<float> weights)
    {
        Span<float> examples = stackalloc float[Space.ExampleCount];
        Weigh(point, examples, weights);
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
            float time = Space.GetTime(clip, phase);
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

    private float GetWeighedLength(ReadOnlySpan<float> weights)
    {
        float length = 0;
        for (int clip = 0; clip < weights.Length; clip++)
        {
            length += weights[clip] * _clips[clip].Clip.Duration / Space.GetClipRate(clip);
        }

        return length;
    }

    /// <summary>
    /// How much faster the play goes to keep up with a speed beyond the examples' on the speed axis: the speed asked for, held to
    /// the ends of the axis's range it gives, over the speed the weighed examples stand at; 1 within their speeds, with no speed
    /// axis, or where the blend space's root motion is none.
    /// </summary>
    private float FindSpeedRate(ReadOnlySpan<float> point, ReadOnlySpan<float> examples)
    {
        int axis = Space.SpeedAxis;
        if (axis < 0 || Space.RootMotion == RootMotionMode.None)
        {
            return 1;
        }

        float asked = axis < point.Length ? point[axis] : 0;
        BlendSpaceAxis speed = Space.Axes[axis];
        if (speed.Minimum is not null)
        {
            asked = MathF.Max(asked, Space.GetMinimum(axis));
        }

        if (speed.Maximum is not null)
        {
            asked = MathF.Min(asked, Space.GetMaximum(axis));
        }

        if (asked >= Space.GetExampleMinimum(axis) && asked <= Space.GetExampleMaximum(axis))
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

    /// <summary>The seconds moved on by the advance, coming round after <see cref="BlendSpace.UnsyncedTurn"/> when it loops and held at the longest clip's end when not.</summary>
    private float AdvanceSeconds(float seconds, float advance, bool loop, out int wraps)
    {
        wraps = 0;
        float moved = seconds + advance;
        if (!loop)
        {
            float longest = 0;
            for (int clip = 0; clip < _clips.Length; clip++)
            {
                longest = MathF.Max(longest, _clips[clip].Clip.Duration / Space.GetClipRate(clip));
            }

            return Math.Clamp(moved, 0, longest);
        }

        if (moved >= BlendSpace.UnsyncedTurn)
        {
            wraps = 1;
            return moved - BlendSpace.UnsyncedTurn;
        }

        if (moved < 0)
        {
            wraps = -1;
            return moved + BlendSpace.UnsyncedTurn;
        }

        return moved;
    }

    /// <summary>
    /// The clip's times at the phase and at the next, in its seconds, how far it plays between them and how often it passes its
    /// end on the way; the phase having come round <paramref name="wraps"/> times.
    /// </summary>
    private void FindSpan(int clip, float phase, float next, int wraps, out ClipSpan span)
    {
        float duration = _clips[clip].Clip.Duration;
        if (Space.Sync == BlendSpaceSync.Time && !Space.HasMarkers(clip))
        {
            span = new ClipSpan(phase * duration, next * duration, (next + wraps - phase) * duration, wraps);
            return;
        }

        double start = Space.GetUnwrappedTime(clip, phase);
        double end = Space.GetUnwrappedTime(clip, next) + ((double)wraps * Space.GetTurn(clip));
        if (duration <= 0)
        {
            span = default;
            return;
        }

        if (!Space.Loop)
        {
            float from = (float)Math.Min(start, duration);
            float to = (float)Math.Min(end, duration);
            span = new ClipSpan(from, to, to - from, 0);
            return;
        }

        double startTurns = Math.Floor(start / duration);
        double endTurns = Math.Floor(end / duration);
        float wrappedStart = (float)(start - (startTurns * duration));
        float wrappedEnd = (float)(end - (endTurns * duration));
        int passed = Math.Clamp((int)(endTurns - startTurns), -2, 2);
        span = new ClipSpan(wrappedStart, wrappedEnd, (float)(end - start), passed);
    }

    /// <summary>The moves of the clips whose root motion moves the actor over the step, summed by weight with the rest standing still.</summary>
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
            if (weight <= 0 || !MovesActor(played))
            {
                continue;
            }

            ClipSpan span;
            FindSpan(clip, phase, next, wraps, out span);
            JointTransform step = played.GetRootMotion(span.From, span.To, span.Wraps);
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

    /// <summary>Whether the clip's root motion moves the actor: its own mode's, or the blend space's in its place.</summary>
    private bool MovesActor(Clip clip)
    {
        if (Space.RootMotion.HasValue)
        {
            return Space.RootMotion.Value == RootMotionMode.Animation && clip.RootFrames is not null;
        }

        return clip.RootMotion == RootMotionMode.Animation;
    }
}
