using System;
using System.Collections.Generic;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Poses;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Extensions.Gameplay.Character.Feet;

/// <summary>
/// Measures when a built clip's feet are planted, for the playback dock's Footsteps lane and the blend spaces' phases: a foot is
/// down while it is within a quarter of its lift of its lowest over the clip, which holds for gaits played in place as for those
/// that travel. A foot is found by its usual names, else as the lowest joint of its side whose name says foot
/// (<c>b_LeftFoot02_018</c>, <c>DEF-foot.L</c>).
/// </summary>
public static class ClipFootsteps
{
    private const float PlantedShare = 0.25f;
    private const float StillLift = 1e-4f;

    /// <summary>How far into the clip its last frame is sampled, so a looping clip does not come round to its first.</summary>
    private const float LastFrameShare = 0.99999f;

    /// <summary>Each side's foot by the names it goes by: the UE5 Mannequin's and the prototypes', then Mixamo's.</summary>
    private static readonly (string[] Joints, string Side)[] Feet = new (string[] Joints, string Side)[] { (new string[] { "foot_l", "LeftFoot" }, "Left"), (new string[] { "foot_r", "RightFoot" }, "Right") };

    /// <summary>How each side shows in a joint's name, in lower case: as a word, or a letter after or before a separator.</summary>
    private static readonly string[][] SideMarks = new string[][] { new string[] { "left", "_l", ".l", "-l", " l" }, new string[] { "right", "_r", ".r", "-r", " r" } };

    private static readonly string[][] SidePrefixes = new string[][] { new string[] { "l_", "l." }, new string[] { "r_", "r." } };

    /// <summary>Each foot's times on the ground in time order, the left foot's first.</summary>
    public static IReadOnlyList<ClipFootstep> Measure(Clip clip)
    {
        List<ClipFootstep> steps = new List<ClipFootstep>();
        int[] feet = new int[Feet.Length];
        bool any = false;
        for (int foot = 0; foot < Feet.Length; foot++)
        {
            feet[foot] = FindFoot(clip, Feet[foot].Joints);
            if (feet[foot] < 0)
            {
                feet[foot] = FindFootBySide(clip, foot);
            }

            any |= feet[foot] >= 0;
        }

        if (!any || clip.FrameCount < 1)
        {
            return steps;
        }

        float[,] heights = SampleHeights(clip, feet);
        for (int foot = 0; foot < Feet.Length; foot++)
        {
            if (feet[foot] >= 0)
            {
                AddSteps(steps, clip, heights, foot, Feet[foot].Side);
            }
        }

        return steps;
    }

    private static int FindFoot(Clip clip, string[] names)
    {
        foreach (string name in names)
        {
            int joint = Array.IndexOf(clip.Joints, name);
            if (joint >= 0)
            {
                return joint;
            }
        }

        return -1;
    }

    /// <summary>The deepest joint whose name says foot and the side, -1 for none.</summary>
    private static int FindFootBySide(Clip clip, int side)
    {
        int found = -1;
        int foundDepth = -1;
        for (int joint = 0; joint < clip.Joints.Length; joint++)
        {
            string name = clip.Joints[joint].ToLowerInvariant();
            if (!name.Contains("foot", StringComparison.Ordinal) || !IsOnSide(name, side))
            {
                continue;
            }

            int depth = GetDepth(clip.Parents, joint);
            if (depth > foundDepth)
            {
                found = joint;
                foundDepth = depth;
            }
        }

        return found;
    }

    private static bool IsOnSide(string name, int side)
    {
        foreach (string mark in SideMarks[side])
        {
            if (mark.Length > 2)
            {
                if (name.Contains(mark, StringComparison.Ordinal))
                {
                    return true;
                }

                continue;
            }

            string between = mark + "_";
            if (name.EndsWith(mark, StringComparison.Ordinal) || name.Contains(between, StringComparison.Ordinal))
            {
                return true;
            }
        }

        foreach (string prefix in SidePrefixes[side])
        {
            if (name.StartsWith(prefix, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static int GetDepth(int[] parents, int joint)
    {
        int depth = 0;
        for (int at = parents[joint]; at >= 0; at = parents[at])
        {
            depth++;
        }

        return depth;
    }

    private static float[,] SampleHeights(Clip clip, int[] feet)
    {
        Skeleton skeleton = Skeleton.FromRig(clip.Joints, clip.Parents, clip.SourceRest);
        Body body = new Body(skeleton);
        ClipBinding binding = new ClipBinding(clip, body);
        PoseBuffer pose = body.CreatePose();
        JointTransform[] model = new JointTransform[pose.JointCount];
        float[,] heights = new float[feet.Length, clip.FrameCount];
        for (int frame = 0; frame < clip.FrameCount; frame++)
        {
            float time = Math.Min(frame / clip.FrameRate, clip.Duration * LastFrameShare);
            ClipSampler.Sample(binding, time, pose);
            PoseMath.ToModel(pose, skeleton.Parents, model);
            for (int foot = 0; foot < feet.Length; foot++)
            {
                if (feet[foot] >= 0)
                {
                    heights[foot, frame] = model[feet[foot]].Translation.Y;
                }
            }
        }

        return heights;
    }

    private static void AddSteps(List<ClipFootstep> steps, Clip clip, float[,] heights, int foot, string side)
    {
        float lowest = float.MaxValue;
        float highest = float.MinValue;
        for (int frame = 0; frame < clip.FrameCount; frame++)
        {
            lowest = Math.Min(lowest, heights[foot, frame]);
            highest = Math.Max(highest, heights[foot, frame]);
        }

        float lift = highest - lowest;
        float limit = lowest + Math.Max(lift * PlantedShare, StillLift);
        int start = -1;
        for (int frame = 0; frame <= clip.FrameCount; frame++)
        {
            bool planted = frame < clip.FrameCount && heights[foot, frame] <= limit;
            if (planted && start < 0)
            {
                start = frame;
            }
            else if (!planted && start >= 0)
            {
                double from = start / clip.FrameRate;
                double to = Math.Min(frame / clip.FrameRate, clip.Duration);
                steps.Add(new ClipFootstep(side, from, to));
                start = -1;
            }
        }
    }
}
