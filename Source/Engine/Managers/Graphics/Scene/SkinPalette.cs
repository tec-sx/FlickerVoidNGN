using System;
using System.Numerics;

using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Managers.Graphics.Scene;

/// <summary>
/// The frame's poses, which move the skinned parts of the meshes whose rows name them (<see cref="MeshInstances.Pose"/>), one row
/// across the pose arrays. A pose's joints are dual quaternions, two float4s each (the rotation, then half the translation times
/// it), all poses' joints in one layout the renderer uploads once a frame; beside them a float4 scale per joint for a pose whose
/// joints scale (x, y, z, unused) and a weight per morph. Whatever animates starts each frame with <see cref="Begin"/>, reserves
/// every pose on one thread, as a reservation may move the arrays, then may fill the reserved rooms on many; or lends a pose its own
/// arrays, which the upload reads where they are, so they are never copied into the palette. The renderer marks the poses it drew in
/// view, so the next frame can leave unseen ones still.
/// </summary>
public sealed class SkinPalette
{
    /// <summary>The start of a pose without scales or morphs.</summary>
    public const int None = -1;

    public int Count;

    /// <summary>The pose's first joint and how many it has.</summary>
    public int[] JointStart = Array.Empty<int>();
    public int[] JointCount = Array.Empty<int>();

    /// <summary>The pose's first scale, one per joint, or <see cref="None"/> for joints that don't scale.</summary>
    public int[] ScaleStart = Array.Empty<int>();

    /// <summary>The pose's first morph weight and how many, or <see cref="None"/> and 0.</summary>
    public int[] MorphStart = Array.Empty<int>();
    public int[] MorphCount = Array.Empty<int>();

    /// <summary>Whether the pose differs from the one its mesh had the frame before; an unchanged pose is not skinned again.</summary>
    public bool[] Changed = Array.Empty<bool>();

    /// <summary>Whether a view drew the pose's mesh this frame; set by the renderer.</summary>
    public bool[] Seen = Array.Empty<bool>();

    /// <summary>Every pose's joints, two float4s each, in order; <see cref="JointTotal"/> joints are in use.</summary>
    public Vector4[] Joints = new Vector4[512];
    public int JointTotal;

    public Vector4[] Scales = new Vector4[64];
    public int ScaleTotal;

    /// <summary>The owner's arrays a lent pose's joints and scales are read from, from their start; null for a reserved pose.</summary>
    public Vector4[]?[] LentJoints = Array.Empty<Vector4[]?>();
    public Vector4[]?[] LentScales = Array.Empty<Vector4[]?>();

    /// <summary>How many of this frame's poses are lent.</summary>
    public int LentCount;

    public float[] Morphs = new float[64];
    public int MorphTotal;

    private bool[] _wasSeen = Array.Empty<bool>();
    private int _wasCount;
    private bool _drawn;
    private bool _wasDrawn;

    /// <summary>Counts the frames begun, so the renderer can tell a new frame's poses from those it has uploaded.</summary>
    public int Frame;

    /// <summary>Starts a frame: no pose yet, and what was seen this frame becomes what was seen the frame before.</summary>
    public void Begin()
    {
        bool[] swapped = _wasSeen;
        _wasSeen = Seen;
        Seen = swapped;
        _wasCount = Count;
        _wasDrawn = _drawn;
        _drawn = false;
        Count = 0;
        JointTotal = 0;
        ScaleTotal = 0;
        MorphTotal = 0;
        LentCount = 0;
        Frame++;
    }

    /// <summary>
    /// Reserves room for a pose of that many joints, their scales when they scale, and that many morph weights, cleared; returns the
    /// pose for the mesh's row to name. Reserve every pose before filling any: a reservation may move the joints already reserved.
    /// </summary>
    public int Reserve(int jointCount, bool scaled, bool changed, int morphCount)
    {
        int pose = Place(jointCount, scaled, changed, morphCount);
        int joints = JointTotal * 2;
        if (joints > Joints.Length)
        {
            int capacity = TableArrays.Grown(Joints.Length, joints);
            TableArrays.Resize(ref Joints, capacity);
        }

        if (ScaleTotal > Scales.Length)
        {
            int capacity = TableArrays.Grown(Scales.Length, ScaleTotal);
            TableArrays.Resize(ref Scales, capacity);
        }

        LentJoints[pose] = null;
        LentScales[pose] = null;
        return pose;
    }

    /// <summary>
    /// A pose whose joints, and scales when it has them, stay in its owner's arrays (from their start, two float4s a joint) and are
    /// read there when the palette is uploaded, so they are never copied into it; the owner leaves them as they are until the frame
    /// is drawn. Its morph weights get room, cleared, as a reserved pose's do.
    /// </summary>
    public int Lend(Vector4[] joints, int jointCount, Vector4[]? scales, bool changed, int morphCount)
    {
        bool scaled = scales is not null;
        int pose = Place(jointCount, scaled, changed, morphCount);
        LentJoints[pose] = joints;
        LentScales[pose] = scales;
        LentCount++;
        return pose;
    }

    public bool IsLent(int pose)
    {
        return LentJoints[pose] is not null;
    }

    /// <summary>The pose's joints where they are: its room, or its owner's array when lent.</summary>
    public ReadOnlySpan<Vector4> ReadJoints(int pose)
    {
        Vector4[]? lent = LentJoints[pose];
        if (lent is not null)
        {
            return new ReadOnlySpan<Vector4>(lent, 0, JointCount[pose] * 2);
        }

        return new ReadOnlySpan<Vector4>(Joints, JointStart[pose] * 2, JointCount[pose] * 2);
    }

    /// <summary>The pose's scales where they are; empty for one whose joints don't scale.</summary>
    public ReadOnlySpan<Vector4> ReadScales(int pose)
    {
        int start = ScaleStart[pose];
        if (start == None)
        {
            return ReadOnlySpan<Vector4>.Empty;
        }

        Vector4[]? lent = LentScales[pose];
        if (lent is not null)
        {
            return new ReadOnlySpan<Vector4>(lent, 0, JointCount[pose]);
        }

        return new ReadOnlySpan<Vector4>(Scales, start, JointCount[pose]);
    }

    /// <summary>
    /// Whether every joint, scale and morph weight of the frame's poses is finite: one pass over the palette's own arrays, and
    /// over each lent pose's. The renderer asks it once a frame and looks pose by pose only in a frame that is not whole.
    /// </summary>
    public bool IsWhole()
    {
        ReadOnlySpan<float> morphs = new ReadOnlySpan<float>(Morphs, 0, MorphTotal);
        if (!Finite.Is(morphs))
        {
            return false;
        }

        if (LentCount == 0)
        {
            ReadOnlySpan<Vector4> joints = new ReadOnlySpan<Vector4>(Joints, 0, JointTotal * 2);
            ReadOnlySpan<Vector4> scales = new ReadOnlySpan<Vector4>(Scales, 0, ScaleTotal);
            return Finite.Is(joints) && Finite.Is(scales);
        }

        for (int pose = 0; pose < Count; pose++)
        {
            ReadOnlySpan<Vector4> joints = ReadJoints(pose);
            ReadOnlySpan<Vector4> scales = ReadScales(pose);
            if (!Finite.Is(joints) || !Finite.Is(scales))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Whether the pose's joints, scales and morph weights are all finite.</summary>
    public bool IsWhole(int pose)
    {
        ReadOnlySpan<Vector4> joints = ReadJoints(pose);
        ReadOnlySpan<Vector4> scales = ReadScales(pose);
        ReadOnlySpan<float> morphs = ReadOnlySpan<float>.Empty;
        if (MorphStart[pose] != None)
        {
            morphs = new ReadOnlySpan<float>(Morphs, MorphStart[pose], MorphCount[pose]);
        }

        return Finite.Is(joints) && Finite.Is(scales) && Finite.Is(morphs);
    }

    // The pose's place in the layout and its cleared morph weights; its joints' and scales' rooms are the caller's.
    private int Place(int jointCount, bool scaled, bool changed, int morphCount)
    {
        int pose = Count;
        if (pose == JointStart.Length)
        {
            int capacity = TableArrays.Grown(JointStart.Length, pose + 1);
            EnsurePoses(capacity);
        }

        JointStart[pose] = JointTotal;
        JointCount[pose] = jointCount;
        JointTotal += jointCount;
        ScaleStart[pose] = None;
        if (scaled)
        {
            ScaleStart[pose] = ScaleTotal;
            ScaleTotal += jointCount;
        }

        MorphStart[pose] = None;
        MorphCount[pose] = 0;
        if (morphCount > 0)
        {
            int morphs = MorphTotal + morphCount;
            if (morphs > Morphs.Length)
            {
                int capacity = TableArrays.Grown(Morphs.Length, morphs);
                TableArrays.Resize(ref Morphs, capacity);
            }

            Span<float> weights = new Span<float>(Morphs, MorphTotal, morphCount);
            weights.Clear();
            MorphStart[pose] = MorphTotal;
            MorphCount[pose] = morphCount;
            MorphTotal = morphs;
        }

        Changed[pose] = changed;
        Seen[pose] = false;
        Count = pose + 1;
        return pose;
    }

    /// <summary>The pose's joints, two float4s each: the rotation, then the dual part.</summary>
    public Span<Vector4> GetJoints(int pose)
    {
        return new Span<Vector4>(Joints, JointStart[pose] * 2, JointCount[pose] * 2);
    }

    /// <summary>The pose's scales; empty for one whose joints don't scale.</summary>
    public Span<Vector4> GetScales(int pose)
    {
        int start = ScaleStart[pose];
        if (start == None)
        {
            return Span<Vector4>.Empty;
        }

        return new Span<Vector4>(Scales, start, JointCount[pose]);
    }

    /// <summary>The pose's morph weights; empty for one without morphs.</summary>
    public Span<float> GetMorphs(int pose)
    {
        int start = MorphStart[pose];
        if (start == None)
        {
            return Span<float>.Empty;
        }

        return new Span<float>(Morphs, start, MorphCount[pose]);
    }

    /// <summary>Tells the palette a view was drawn from it this frame, so the poses it did not see were off screen.</summary>
    public void MarkDrawn()
    {
        _drawn = true;
    }

    /// <summary>
    /// Whether a view saw the pose of that number in the frame before this one; true when no view was drawn then, as nothing put it
    /// off screen, and for a number beyond that frame's poses.
    /// </summary>
    public bool WasSeen(int pose)
    {
        if (!_wasDrawn || pose >= _wasCount)
        {
            return true;
        }

        return _wasSeen[pose];
    }

    /// <summary>Grows the arrays outside a frame, so reserving never allocates.</summary>
    public void EnsureCapacity(int poses, int joints, int scales, int morphs)
    {
        EnsurePoses(poses);
        TableArrays.Resize(ref Joints, joints * 2);
        TableArrays.Resize(ref Scales, scales);
        TableArrays.Resize(ref Morphs, morphs);
    }

    /// <summary>Holds the poses <paramref name="other"/> holds, as its frame; what was seen stays this palette's own.</summary>
    public void CopyFrom(SkinPalette other)
    {
        int count = other.Count;
        TableArrays.Copy(other.JointStart, ref JointStart, count);
        TableArrays.Copy(other.JointCount, ref JointCount, count);
        TableArrays.Copy(other.ScaleStart, ref ScaleStart, count);
        TableArrays.Copy(other.MorphStart, ref MorphStart, count);
        TableArrays.Copy(other.MorphCount, ref MorphCount, count);
        TableArrays.Copy(other.Changed, ref Changed, count);
        TableArrays.Copy(other.LentJoints, ref LentJoints, count);
        TableArrays.Copy(other.LentScales, ref LentScales, count);
        TableArrays.Copy(other.Joints, ref Joints, Math.Min(other.JointTotal * 2, other.Joints.Length));
        TableArrays.Copy(other.Scales, ref Scales, Math.Min(other.ScaleTotal, other.Scales.Length));
        TableArrays.Copy(other.Morphs, ref Morphs, other.MorphTotal);
        EnsurePoses(JointStart.Length);
        Array.Clear(Seen, 0, count);
        Count = count;
        LentCount = other.LentCount;
        JointTotal = other.JointTotal;
        ScaleTotal = other.ScaleTotal;
        MorphTotal = other.MorphTotal;
        Frame = other.Frame;
    }

    private void EnsurePoses(int poses)
    {
        TableArrays.Resize(ref JointStart, poses);
        TableArrays.Resize(ref JointCount, poses);
        TableArrays.Resize(ref ScaleStart, poses);
        TableArrays.Resize(ref MorphStart, poses);
        TableArrays.Resize(ref MorphCount, poses);
        TableArrays.Resize(ref Changed, poses);
        TableArrays.Resize(ref LentJoints, poses);
        TableArrays.Resize(ref LentScales, poses);
        TableArrays.Resize(ref Seen, poses);
        TableArrays.Resize(ref _wasSeen, poses);
    }
}
