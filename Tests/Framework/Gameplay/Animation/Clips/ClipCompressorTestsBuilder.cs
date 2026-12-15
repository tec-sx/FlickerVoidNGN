using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Poses;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using Straylight.Framework.Gameplay.Animation.Tests.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Tests.Clips;

/// <summary>Makes raw clips of a small body whose joints swing in waves, compresses them, and plays them back.</summary>
public sealed class ClipCompressorTestsBuilder
{
    private readonly List<Func<int, float, JointTransform, JointTransform>> _motions = new List<Func<int, float, JointTransform, JointTransform>>();
    private readonly Dictionary<string, float[]> _curves = new Dictionary<string, float[]>(StringComparer.Ordinal);
    private ClipOptions _options = new ClipOptions() { RootMotion = RootMotionMode.None };
    private int _frameCount = 61;

    public ClipCompressorTestsBuilder()
    {
        Skeleton = new SkeletonTestsBuilder().WithBody().Build();
    }

    public Skeleton Skeleton { get; }

    public float FrameRate
    {
        get
        {
            return 30;
        }
    }

    public ClipCompressorTestsBuilder WithFrames(int count)
    {
        _frameCount = count;
        return this;
    }

    /// <summary>Swings the joint about the axis, up to the angle, the number of times a second.</summary>
    public ClipCompressorTestsBuilder WithSwing(string joint, Vector3 axis, float angle, float rate)
    {
        int index = Skeleton.Find(joint);
        _motions.Add((target, time, value) =>
        {
            if (target != index)
            {
                return value;
            }

            float swing = MathF.Sin(time * rate * MathF.Tau) * angle;
            Quaternion turn = Quaternion.CreateFromAxisAngle(axis, swing);
            return new JointTransform(value.Rotation * turn, value.Translation, value.Scale);
        });
        return this;
    }

    /// <summary>Holds the joint turned about the axis for the whole clip.</summary>
    public ClipCompressorTestsBuilder WithHeld(string joint, Vector3 axis, float angle)
    {
        int index = Skeleton.Find(joint);
        Quaternion turn = Quaternion.CreateFromAxisAngle(axis, angle);
        _motions.Add((target, _, value) => target == index ? new JointTransform(value.Rotation * turn, value.Translation, value.Scale) : value);
        return this;
    }

    /// <summary>Bobs the joint up and down by the height, twice a second.</summary>
    public ClipCompressorTestsBuilder WithBob(string joint, float height)
    {
        int index = Skeleton.Find(joint);
        _motions.Add((target, time, value) =>
        {
            if (target != index)
            {
                return value;
            }

            float bob = MathF.Sin(time * 2 * MathF.Tau) * height;
            return new JointTransform(value.Rotation, value.Translation + new Vector3(0, bob, 0), value.Scale);
        });
        return this;
    }

    /// <summary>Walks the root forward at the speed while turning at the rate.</summary>
    public ClipCompressorTestsBuilder WithRootWalk(float speed, float turnRate)
    {
        _motions.Add((target, time, value) =>
        {
            if (target != 0)
            {
                return value;
            }

            Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, turnRate * time);
            return new JointTransform(turn, new Vector3(0, 0, speed * time), Vector3.One);
        });
        return this;
    }

    /// <summary>Moves the root at the velocity, in metres a second, without turning it.</summary>
    public ClipCompressorTestsBuilder WithRootTravel(Vector3 velocity)
    {
        _motions.Add((target, time, value) => target == 0 ? new JointTransform(Quaternion.Identity, velocity * time, Vector3.One) : value);
        return this;
    }

    /// <summary>
    /// A second's walk of a rig whose first joint is its hips, a metre up, as Mixamo's is: the hips go forward at the speed and
    /// sway from side to side by <paramref name="sway"/> once a second.
    /// </summary>
    public static RawClip HipsRootedWalk(float speed, float sway = 0)
    {
        const int frameCount = 31;
        JointTransform hips = new JointTransform(Quaternion.Identity, new Vector3(0, 1, 0), Vector3.One);
        JointTransform spine = new JointTransform(Quaternion.Identity, new Vector3(0, 0.3f, 0), Vector3.One);
        JointTransform[] frames = new JointTransform[frameCount * 2];
        for (int frame = 0; frame < frameCount; frame++)
        {
            float time = frame / 30f;
            float side = sway * MathF.Sin(2 * MathF.PI * time);
            frames[frame * 2] = new JointTransform(hips.Rotation, new Vector3(side, 1, speed * time), hips.Scale);
            frames[(frame * 2) + 1] = spine;
        }

        return new RawClip
        {
            Name = "Walk",
            FrameRate = 30,
            FrameCount = frameCount,
            Joints = new string[] { "Hips", "Spine" },
            Parents = new int[] { -1, 0 },
            Rest = new JointTransform[] { hips, spine },
            Frames = frames,
        };
    }

    public ClipCompressorTestsBuilder WithCurve(string name, Func<float, float> value)
    {
        float[] values = new float[_frameCount];
        for (int frame = 0; frame < _frameCount; frame++)
        {
            values[frame] = value(frame / FrameRate);
        }

        _curves[name] = values;
        return this;
    }

    public ClipCompressorTestsBuilder WithOptions(ClipOptions options)
    {
        _options = options;
        return this;
    }

    public RawClip BuildRaw()
    {
        int joints = Skeleton.JointCount;
        JointTransform[] frames = new JointTransform[_frameCount * joints];
        for (int frame = 0; frame < _frameCount; frame++)
        {
            float time = frame / FrameRate;
            for (int joint = 0; joint < joints; joint++)
            {
                JointTransform value = Skeleton.RestPose[joint];
                foreach (Func<int, float, JointTransform, JointTransform> motion in _motions)
                {
                    value = motion(joint, time, value);
                }

                frames[(frame * joints) + joint] = value;
            }
        }

        return new RawClip
        {
            Name = "Test",
            FrameRate = FrameRate,
            FrameCount = _frameCount,
            Joints = Skeleton.Names.ToArray(),
            Parents = Skeleton.Parents.ToArray(),
            Rest = Skeleton.RestPose.ToArray(),
            Frames = frames,
            Curves = new Dictionary<string, float[]>(_curves, StringComparer.Ordinal),
        };
    }

    /// <summary>The clip with its root's rest turned and scaled, as a rig made Z up in Blender comes, its motion on top of that rest.</summary>
    public static RawClip WithRootRest(RawClip raw, JointTransform rest)
    {
        int joints = raw.Joints.Length;
        for (int frame = 0; frame < raw.FrameCount; frame++)
        {
            JointTransform moved = raw.Frames[frame * joints];
            raw.Frames[frame * joints] = JointTransform.Combine(moved, rest);
        }

        raw.Rest[0] = rest;
        return raw;
    }

    public Clip Build()
    {
        RawClip raw = BuildRaw();
        return ClipCompressor.Compress(raw, _options);
    }

    /// <summary>A body of the clip's own rig, as a model's takes play on it, with the curves' channels.</summary>
    public Body CreateBody(params string[] channels)
    {
        Skeleton rig = Skeleton.FromRig(Skeleton.Names.ToArray(), Skeleton.Parents.ToArray(), Skeleton.RestPose.ToArray());
        return new Body(rig, null, channels);
    }

    /// <summary>Every joint's place in the skeleton's space when the clip is sampled at the time.</summary>
    public static JointTransform[] SampleModel(ClipBinding binding, float time)
    {
        PoseBuffer pose = binding.Body.CreatePose();
        ClipSampler.Sample(binding, time, pose);
        JointTransform[] model = new JointTransform[pose.JointCount];
        PoseMath.ToModel(pose, binding.Body.Skeleton.Parents, model);
        return model;
    }

    /// <summary>Every joint's place in the skeleton's space at a raw frame.</summary>
    public JointTransform[] RawModel(RawClip raw, int frame)
    {
        ReadOnlySpan<JointTransform> local = raw.GetFrame(frame);
        JointTransform[] model = new JointTransform[local.Length];
        for (int joint = 0; joint < local.Length; joint++)
        {
            int parent = raw.Parents[joint];
            model[joint] = parent < 0 ? local[joint] : JointTransform.Combine(model[parent], local[joint]);
        }

        return model;
    }

    /// <summary>
    /// The farthest the joint and points 3 cm out from it along its axes are apart, so a leaf joint's turn, which moves no child,
    /// is measured as the compressor measures it.
    /// </summary>
    public static float PointsError(JointTransform sampled, JointTransform exact)
    {
        float worst = Vector3.Distance(sampled.Translation, exact.Translation);
        Vector3[] points = new Vector3[] { new Vector3(0.03f, 0, 0), new Vector3(0, 0.03f, 0), new Vector3(0, 0, 0.03f) };
        foreach (Vector3 point in points)
        {
            Vector3 placed = sampled.TransformPoint(point);
            Vector3 source = exact.TransformPoint(point);
            worst = MathF.Max(worst, Vector3.Distance(placed, source));
        }

        return worst;
    }

    public static CompressionSettings Tolerance(float metres)
    {
        return new CompressionSettings("Test", metres);
    }
}
