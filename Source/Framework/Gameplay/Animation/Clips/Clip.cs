using System;
using System.Numerics;

using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Clips;

/// <summary>
/// A compressed clip: tracks that never leave the rest pose are left out, still ones kept as one value, and the rest
/// quantised per segment of <see cref="SegmentFrames"/> frames at the fewest bits that keep every joint within the
/// compression's tolerance. Made by <see cref="Compression.ClipCompressor"/>, read and written by <see cref="ClipBinary"/>,
/// played through a <see cref="ClipBinding"/>.
/// </summary>
public sealed class Clip
{
    public const int SegmentFrames = 16;

    public required string Name { get; init; }

    public required float FrameRate { get; init; }

    public required int FrameCount { get; init; }

    public bool Loop { get; init; }

    public RootMotionMode RootMotion { get; init; }

    /// <summary>The joints of the rig the clip was made on, each after its parent, matched to a character's skeleton by name.</summary>
    public required string[] Joints { get; init; }

    public required int[] Parents { get; init; }

    /// <summary>The source rig's rest pose, which the clip's rest tracks stand for.</summary>
    public required JointTransform[] SourceRest { get; init; }

    /// <summary>The height of the source rig's hips at rest, which scales translations onto taller or shorter bodies.</summary>
    public required float ReferenceHeight { get; init; }

    /// <summary>How each joint's rotation, translation and scale are kept: three entries per joint.</summary>
    public required TrackKind[] Kinds { get; init; }

    /// <summary>The still values: per joint, the rotation's x, y, z, w, the translation and the scale, ten floats.</summary>
    public required float[] Constants { get; init; }

    public required ClipTrack[] Tracks { get; init; }

    /// <summary>The lowest value of each animated track's three components over the clip.</summary>
    public required float[] RangeMinimum { get; init; }

    /// <summary>How far each animated track's three components reach above their lowest value over the clip.</summary>
    public required float[] RangeExtent { get; init; }

    public required ClipSegment[] Segments { get; init; }

    /// <summary>Every segment's packed values, followed by 8 bytes of padding so reads never pass the end.</summary>
    public required byte[] Data { get; init; }

    /// <summary>The root joint's place at each frame, taken out of the pose; null when the root stays in it.</summary>
    public JointTransform[]? RootFrames { get; init; }

    /// <summary>Metres per second the clip moves forward: measured from its root motion, or set by its file.</summary>
    public float Speed { get; init; }

    /// <summary>Radians per second the root turns about the up axis, positive to the left.</summary>
    public float TurnRate { get; init; }

    /// <summary>How much the root climbs per metre forward.</summary>
    public float Slope { get; init; }

    public ClipEvent[] Events { get; init; } = Array.Empty<ClipEvent>();

    /// <summary>The windows in which the game's targets warp the clip, by their start.</summary>
    public ClipWarp[] Warps { get; init; } = Array.Empty<ClipWarp>();

    public ClipCurve[] Curves { get; init; } = Array.Empty<ClipCurve>();

    public string[] Tags { get; init; } = Array.Empty<string>();

    public float Duration
    {
        get
        {
            return (FrameCount - 1) / FrameRate;
        }
    }

    /// <summary>The bytes the clip's tracks and curves take, for budgets and the debug panel.</summary>
    public int Size
    {
        get
        {
            int size = Data.Length + (Constants.Length * sizeof(float)) + (RangeMinimum.Length * 2 * sizeof(float));
            for (int i = 0; i < Segments.Length; i++)
            {
                ClipSegment segment = Segments[i];
                size += segment.Bits.Length + segment.Ranges.Length + (segment.TrackOffsets.Length * sizeof(int));
            }

            for (int i = 0; i < Curves.Length; i++)
            {
                size += Curves[i].Size;
            }

            return size;
        }
    }

    public TrackKind GetKind(int joint, TrackPart part)
    {
        return Kinds[(joint * 3) + (int)part];
    }

    /// <summary>Whether the clip scales any joint away from its rest, so a skin playing it needs its scales.</summary>
    public bool ScalesJoints()
    {
        for (int joint = 0; joint < Joints.Length; joint++)
        {
            if (GetKind(joint, TrackPart.Scale) != TrackKind.Rest)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The root's place at a time within the clip, between the frames around it; the identity for a clip whose root stays in the pose.</summary>
    public JointTransform GetRoot(float time)
    {
        if (RootFrames is null)
        {
            return JointTransform.Identity;
        }

        float position = Math.Clamp(time * FrameRate, 0, FrameCount - 1);
        int first = (int)position;
        int second = Math.Min(first + 1, FrameCount - 1);
        float amount = position - first;
        JointTransform from = RootFrames[first];
        JointTransform to = RootFrames[second];
        Quaternion rotation = Quaternion.Lerp(from.Rotation, to.Rotation, amount);
        Vector3 translation = Vector3.Lerp(from.Translation, to.Translation, amount);
        return new JointTransform(rotation, translation, Vector3.One);
    }

    /// <summary>
    /// How the root moved from one time within the clip to another, passing its end <paramref name="wraps"/> times on the way (its
    /// start, for a negative count, played backwards), in the root's own space at the start: the move a character makes playing
    /// that stretch.
    /// </summary>
    public JointTransform GetRootMotion(float from, float to, int wraps)
    {
        if (RootFrames is null)
        {
            return JointTransform.Identity;
        }

        if (wraps == 0)
        {
            return GetRootMotion(from, to);
        }

        if (wraps < 0)
        {
            return GetBackwardRootMotion(from, to, -wraps);
        }

        JointTransform motion = GetRootMotion(from, Duration);
        JointTransform loop = GetRootMotion(0, Duration);
        for (int wrap = 1; wrap < wraps; wrap++)
        {
            motion = JointTransform.Combine(motion, loop);
        }

        JointTransform last = GetRootMotion(0, to);
        return JointTransform.Combine(motion, last);
    }

    /// <summary>The frame position of a time: wrapped into the clip when it loops, held at its ends when it doesn't.</summary>
    public float GetFramePosition(float time)
    {
        return GetFramePosition(time, Loop);
    }

    /// <summary>The frame position of a time, wrapped into the clip when <paramref name="loop"/> is set, else held at its ends.</summary>
    public float GetFramePosition(float time, bool loop)
    {
        float duration = Duration;
        if (duration <= 0)
        {
            return 0;
        }

        float local;
        if (loop)
        {
            local = time % duration;
            if (local < 0)
            {
                local += duration;
            }
        }
        else
        {
            local = Math.Clamp(time, 0, duration);
        }

        return MathF.Min(local * FrameRate, FrameCount - 1);
    }

    private JointTransform GetBackwardRootMotion(float from, float to, int wraps)
    {
        JointTransform motion = GetRootMotion(from, 0);
        JointTransform loop = GetRootMotion(Duration, 0);
        for (int wrap = 1; wrap < wraps; wrap++)
        {
            motion = JointTransform.Combine(motion, loop);
        }

        JointTransform last = GetRootMotion(Duration, to);
        return JointTransform.Combine(motion, last);
    }

    private JointTransform GetRootMotion(float from, float to)
    {
        JointTransform start = GetRoot(from);
        JointTransform end = GetRoot(to);
        JointTransform back = start.Inverse();
        return JointTransform.Combine(back, end);
    }
}
