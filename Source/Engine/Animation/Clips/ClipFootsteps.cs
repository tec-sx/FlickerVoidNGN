using FlickerVoid.Engine.Animation.Poses;
using FlickerVoid.Engine.Animation.Skeletons;

namespace FlickerVoid.Engine.Animation.Clips;

/// <summary>
/// Measures when a built clip's feet are planted, for the playback dock's Footsteps lane: a foot is down while it is within a
/// quarter of its lift of its lowest over the clip, which holds for gaits played in place as for those that travel.
/// </summary>
public static class ClipFootsteps
{
    private const float PlantedShare = 0.25f;
    private const float StillLift = 1e-4f;

    /// <summary>How far into the clip its last frame is sampled, so a looping clip does not come round to its first.</summary>
    private const float LastFrameShare = 0.99999f;

    /// <summary>Each side's foot by the names it goes by: the UE5 Mannequin's and the prototypes', then Mixamo's.</summary>
    private static readonly (string[] Joints, string Side)[] Feet = [(["foot_l", "LeftFoot"], "Left"), (["foot_r", "RightFoot"], "Right")];

    /// <summary>Each foot's times on the ground in time order, the left foot's first.</summary>
    public static IReadOnlyList<ClipFootstep> Measure(Clip clip)
    {
        List<ClipFootstep> steps = [];
        int[] feet = new int[Feet.Length];
        bool any = false;
        for (int foot = 0; foot < Feet.Length; foot++)
        {
            feet[foot] = FindFoot(clip, Feet[foot].Joints);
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

    private static float[,] SampleHeights(Clip clip, int[] feet)
    {
        Skeleton skeleton = Skeleton.FromRig(clip.Joints, clip.Parents, clip.SourceRest);
        Body body = new(skeleton);
        ClipBinding binding = new(clip, body);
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
