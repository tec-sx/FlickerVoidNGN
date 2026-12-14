using System.Numerics;

using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Compression;
using FlickerVoid.EngineLegacy.Animation.Poses;
using FlickerVoid.EngineLegacy.Animation.Skeletons;

namespace FlickerVoid.EditorLegacy.Assets.Clips;

/// <summary>
/// A clip compressed as a preset says, measured against its source for the Compression dock (board 7): its bytes beside the
/// source's, how far each joint ends up from where the source puts it at every frame, in the rig's space, and the largest of those.
/// </summary>
public sealed class ClipCompressionMeasure
{
    /// <summary>The bytes a frame of a joint takes in the source: a rotation, a position and a scale as floats.</summary>
    public const int SourceJointBytes = 40;

    /// <summary>How far into the clip its last frame is sampled, so a looping clip does not come round to its first.</summary>
    private const float LastFrameShare = 0.99999f;

    private ClipCompressionMeasure(Clip clip, int sourceSize, float sourceRate, Dictionary<string, float[]> errors)
    {
        Clip = clip;
        SourceSize = sourceSize;
        JointErrors = errors;
        foreach ((string joint, float[] frames) in errors)
        {
            for (int frame = 0; frame < frames.Length; frame++)
            {
                if (frames[frame] > LargestError)
                {
                    LargestError = frames[frame];
                    LargestJoint = joint;
                    LargestTime = frame / sourceRate;
                }
            }
        }
    }

    public Clip Clip { get; }

    public int Size => Clip.Size;

    public int SourceSize { get; }

    /// <summary>Each joint's distance from the source at each of the source's frames, in metres.</summary>
    public IReadOnlyDictionary<string, float[]> JointErrors { get; }

    public float LargestError { get; }

    public string LargestJoint { get; } = "";

    public float LargestTime { get; }

    public static ClipCompressionMeasure Measure(RawClip raw, ClipOptions options)
    {
        Clip clip = ClipCompressor.Compress(raw, options);
        int joints = raw.Joints.Length;
        int sourceSize = raw.FrameCount * joints * SourceJointBytes;
        Skeleton skeleton = Skeleton.FromRig(clip.Joints, clip.Parents, clip.SourceRest);
        Body body = new(skeleton);
        ClipBinding binding = new(clip, body);
        PoseBuffer pose = body.CreatePose();
        JointTransform[] lossy = new JointTransform[pose.JointCount];
        JointTransform[] exact = new JointTransform[joints];
        Dictionary<string, float[]> errors = new(StringComparer.Ordinal);
        foreach (string joint in raw.Joints)
        {
            errors[joint] = new float[raw.FrameCount];
        }

        for (int frame = 0; frame < raw.FrameCount; frame++)
        {
            float time = Math.Min(frame / raw.FrameRate, raw.Duration * LastFrameShare);
            ClipSampler.Sample(binding, time, pose);
            PoseMath.ToModel(pose, skeleton.Parents, lossy);
            JointTransform rootMotion = clip.GetRoot(time);
            PutBack(rootMotion, lossy);
            ToModel(raw.GetFrame(frame), raw.Parents, exact);
            for (int joint = 0; joint < joints; joint++)
            {
                int found = skeleton.Find(raw.Joints[joint]);
                if (found < 0)
                {
                    continue;
                }

                float error = Vector3.Distance(exact[joint].Translation, lossy[found].Translation);
                errors[raw.Joints[joint]][frame] = error;
            }
        }

        return new ClipCompressionMeasure(clip, sourceSize, raw.FrameRate, errors);
    }

    /// <summary>Puts the root's motion, which compression takes out of the pose, back above every joint, so it is not counted as error.</summary>
    private static void PutBack(in JointTransform rootMotion, JointTransform[] model)
    {
        for (int joint = 0; joint < model.Length; joint++)
        {
            model[joint] = JointTransform.Combine(rootMotion, model[joint]);
        }
    }

    private static void ToModel(ReadOnlySpan<JointTransform> local, int[] parents, JointTransform[] model)
    {
        for (int joint = 0; joint < local.Length; joint++)
        {
            int parent = parents[joint];
            if (parent < 0)
            {
                model[joint] = local[joint];
                continue;
            }

            model[joint] = JointTransform.Combine(model[parent], local[joint]);
        }
    }
}
