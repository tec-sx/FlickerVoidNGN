using System;
using System.IO;
using System.Numerics;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Animation.Animators;
using Straylight.Framework.Animation.Clips;
using Straylight.Framework.Animation.Skeletons;

namespace Straylight.Samples.Courtyard;

/// <summary>
/// What the content build would make for the keepers, made as the program starts and kept in memory where the animation library
/// looks for it, as a sample has no content build: the rig beside the keeper's model, bound where the skeleton rests, and clips
/// of a few swinging joints. Idle breathes over two seconds, Walk strides at 1.2 m a second with a Step as each foot lands, and
/// Bow bends forward and back in 1.2 seconds; their parts in the acts are <see cref="KeeperActs"/>'.
/// </summary>
public static class KeeperBody
{
    public const string SkeletonPath = "Characters/Keeper.slskeleton";
    public const string Model = "Models/Keeper.glb";
    public const string Idle = "Clips/Idle.slclip";
    public const string Walk = "Clips/Walk.slclip";
    public const string Bow = "Clips/Bow.slclip";
    public const string StepEvent = "Step";

    private const float FrameRate = 30;
    private const float WalkSpeed = 1.2f;

    /// <summary>
    /// One joint turning about an axis of its own over a clip of <c>T</c> seconds: back and forth, at the angle
    /// <c>Amplitude * sin(2 pi (t / T + Phase))</c>, or one way and back once, at <c>Amplitude * sin(pi t / T)</c>.
    /// </summary>
    private struct Swing
    {
        public int Joint;
        public Vector3 Axis;
        public float Middle;
        public float Amplitude;
        public float Phase;
        public bool IsOnce;

        public Swing(int joint, Vector3 axis, float amplitude, float phase)
        {
            Joint = joint;
            Axis = axis;
            Middle = 0;
            Amplitude = amplitude;
            Phase = phase;
            IsOnce = false;
        }

        public static Swing Around(int joint, Vector3 axis, float middle, float amplitude, float phase)
        {
            Swing swing = new Swing(joint, axis, amplitude, phase);
            swing.Middle = middle;
            return swing;
        }

        public static Swing Once(int joint, Vector3 axis, float amplitude)
        {
            Swing swing = new Swing(joint, axis, amplitude, 0);
            swing.IsOnce = true;
            return swing;
        }
    }

    public static Skeleton ReadSkeleton(string content)
    {
        string path = Path.Combine(content, SkeletonPath);
        using FileStream stream = File.OpenRead(path);
        SkeletonFile file = SkeletonFile.Read(stream, SkeletonPath);
        return Skeleton.FromFile(file);
    }

    /// <summary>Adds the rig, with how far the skin reaches from each joint, and the clips.</summary>
    public static void Add(Skeleton skeleton, float[] reach, MemoryFileSource files)
    {
        AddRig(skeleton, reach, files);
        Swing[] breathing = new Swing[]
        {
            new Swing(skeleton.Find("chest"), Vector3.UnitX, 0.03f, 0),
            new Swing(skeleton.Find("upperarm_l"), Vector3.UnitZ, 0.02f, 0.25f),
            new Swing(skeleton.Find("upperarm_r"), Vector3.UnitZ, -0.02f, 0.25f),
        };
        ClipOptions idle = new ClipOptions();
        idle.RootMotion = RootMotionMode.None;
        RawClip idleClip = Make(skeleton, "Idle", 2, breathing, 0);
        Write(files, Idle, idleClip, idle);

        Swing[] stride = new Swing[]
        {
            new Swing(skeleton.Find("thigh_l"), Vector3.UnitX, 0.37f, 0),
            new Swing(skeleton.Find("thigh_r"), Vector3.UnitX, 0.37f, 0.5f),
            Swing.Around(skeleton.Find("calf_l"), Vector3.UnitX, 0.3f, 0.3f, 0.85f),
            Swing.Around(skeleton.Find("calf_r"), Vector3.UnitX, 0.3f, 0.3f, 0.35f),
            new Swing(skeleton.Find("upperarm_l"), Vector3.UnitX, 0.3f, 0.5f),
            new Swing(skeleton.Find("upperarm_r"), Vector3.UnitX, 0.3f, 0),
            Swing.Around(skeleton.Find("lowerarm_l"), Vector3.UnitX, -0.25f, 0.1f, 0.5f),
            Swing.Around(skeleton.Find("lowerarm_r"), Vector3.UnitX, -0.25f, 0.1f, 0),
            new Swing(skeleton.Find("chest"), Vector3.UnitY, 0.08f, 0.5f),
        };
        ClipOptions walk = new ClipOptions();
        walk.RootMotion = RootMotionMode.Mover;
        walk.Events = new ClipEvent[] { new ClipEvent(StepEvent, 0.25f), new ClipEvent(StepEvent, 0.75f) };
        RawClip walkClip = Make(skeleton, "Walk", 1, stride, WalkSpeed);
        SinkBetweenSteps(skeleton, walkClip);
        Write(files, Walk, walkClip, walk);

        Swing[] bend = new Swing[]
        {
            Swing.Once(skeleton.Find("spine"), Vector3.UnitX, 0.7f),
            Swing.Once(skeleton.Find("head"), Vector3.UnitX, 0.25f),
        };
        ClipOptions bow = new ClipOptions();
        bow.Loop = false;
        bow.RootMotion = RootMotionMode.None;
        RawClip bowClip = Make(skeleton, "Bow", 1.2f, bend, 0);
        Write(files, Bow, bowClip, bow);
        KeeperActs.Add(skeleton, files);
    }

    private static void AddRig(Skeleton skeleton, float[] reach, MemoryFileSource files)
    {
        int joints = skeleton.JointCount;
        Rig rig = new Rig();
        rig.Names = new string[joints];
        rig.Parents = skeleton.Parents.ToArray();
        rig.Rest = skeleton.RestPose.ToArray();
        rig.InverseBinds = new JointTransform[joints];
        rig.Radii = reach;
        rig.Skeleton = SkeletonPath;
        ReadOnlySpan<JointTransform> model = skeleton.ModelRestPose;
        for (int joint = 0; joint < joints; joint++)
        {
            rig.Names[joint] = skeleton.Names[joint];
            rig.InverseBinds[joint] = model[joint].Inverse();
        }

        using MemoryStream stream = new MemoryStream();
        RigFile.Write(rig, stream);
        string path = Rig.GetPath(Model);
        files.Add(path, stream.ToArray());
    }

    /// <summary>A clip of the seconds given, every joint at rest but for the swings and the root going forward at the speed.</summary>
    private static RawClip Make(Skeleton skeleton, string name, float seconds, Swing[] swings, float speed)
    {
        RawClip clip = MakeRest(skeleton, name, seconds);
        int joints = skeleton.JointCount;
        int root = skeleton.Find("root");
        for (int frame = 0; frame < clip.FrameCount; frame++)
        {
            float time = frame / FrameRate;
            Span<JointTransform> pose = clip.Frames.AsSpan(frame * joints, joints);
            for (int i = 0; i < swings.Length; i++)
            {
                Swing swing = swings[i];
                float angle;
                if (swing.IsOnce)
                {
                    angle = swing.Amplitude * MathF.Sin(time / seconds * MathF.PI);
                }
                else
                {
                    float turns = time / seconds + swing.Phase;
                    angle = swing.Middle + swing.Amplitude * MathF.Sin(turns * MathF.Tau);
                }

                JointTransform rest = pose[swing.Joint];
                Quaternion turn = Quaternion.CreateFromAxisAngle(swing.Axis, angle);
                Quaternion rotation = Quaternion.Normalize(rest.Rotation * turn);
                pose[swing.Joint] = new JointTransform(rotation, rest.Translation, rest.Scale);
            }

            JointTransform start = pose[root];
            Vector3 forward = start.Translation + new Vector3(0, 0, speed * time);
            pose[root] = new JointTransform(start.Rotation, forward, start.Scale);
        }

        return clip;
    }

    /// <summary>The hips lowest as each foot lands, so that the legs reach the ground at both ends of a stride.</summary>
    private static void SinkBetweenSteps(Skeleton skeleton, RawClip clip)
    {
        const float depth = 0.04f;
        int pelvis = skeleton.Find("pelvis");
        for (int frame = 0; frame < clip.FrameCount; frame++)
        {
            float stride = frame / (clip.FrameCount - 1f);
            float apart = MathF.Sin(stride * MathF.Tau);
            int index = frame * skeleton.JointCount + pelvis;
            JointTransform hips = clip.Frames[index];
            Vector3 lowered = hips.Translation - new Vector3(0, depth * apart * apart, 0);
            clip.Frames[index] = new JointTransform(hips.Rotation, lowered, hips.Scale);
        }
    }

    /// <summary>A clip of the seconds given with every joint at rest.</summary>
    internal static RawClip MakeRest(Skeleton skeleton, string name, float seconds)
    {
        int joints = skeleton.JointCount;
        int frames = (int)MathF.Round(seconds * FrameRate) + 1;
        RawClip clip = new RawClip();
        clip.Name = name;
        clip.FrameRate = FrameRate;
        clip.FrameCount = frames;
        clip.Joints = new string[joints];
        clip.Parents = skeleton.Parents.ToArray();
        clip.Rest = skeleton.RestPose.ToArray();
        clip.Frames = new JointTransform[joints * frames];
        for (int joint = 0; joint < joints; joint++)
        {
            clip.Joints[joint] = skeleton.Names[joint];
        }

        for (int frame = 0; frame < frames; frame++)
        {
            Span<JointTransform> pose = clip.Frames.AsSpan(frame * joints, joints);
            clip.Rest.AsSpan().CopyTo(pose);
        }

        return clip;
    }

    internal static void Write(MemoryFileSource files, string path, RawClip raw, ClipOptions options)
    {
        Clip clip = ClipCompressor.Compress(raw, options);
        using MemoryStream stream = new MemoryStream();
        ClipBinary.Write(clip, stream);
        files.Add(path + AnimationLibrary.BuiltClipSuffix, stream.ToArray());
    }
}
