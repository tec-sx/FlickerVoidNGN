using System.Numerics;

using FlickerVoid.Engine.Animation.Clips;
using FlickerVoid.Engine.Animation.Compression;
using FlickerVoid.Engine.Animation.Skeletons;

namespace FlickerVoid.Engine.Animation.Tests.Clips;

/// <summary>Builds clips of a pair of feet stepping: each foot on the ground for some frames, lifted for the rest.</summary>
internal sealed class ClipFootstepsTestsBuilder
{
    private const float FrameRate = 30;

    private readonly string[] _joints = ["root", "pelvis", "foot_l", "foot_r"];
    private readonly int[] _parents = [-1, 0, 1, 1];
    private Func<float, float> _left = static _ => 0;
    private Func<float, float> _right = static _ => 0;
    private int _frameCount = 31;

    /// <summary>The left foot down for the first half second and the right one for the second, each lifted 20 cm off the ground.</summary>
    public ClipFootstepsTestsBuilder WithStep()
    {
        _left = static time => time < 0.5f ? 0 : 0.2f;
        _right = static time => time < 0.5f ? 0.2f : 0;
        return this;
    }

    /// <summary>Each foot down while its own test of the time in seconds holds, lifted 20 cm off the ground otherwise.</summary>
    public ClipFootstepsTestsBuilder WithPlants(Func<float, bool> left, Func<float, bool> right)
    {
        _left = time => left(time) ? 0 : 0.2f;
        _right = time => right(time) ? 0 : 0.2f;
        return this;
    }

    public ClipFootstepsTestsBuilder WithFrames(int frames)
    {
        _frameCount = frames;
        return this;
    }

    public Clip Build()
    {
        JointTransform root = new(Quaternion.Identity, Vector3.Zero, Vector3.One);
        JointTransform pelvis = new(Quaternion.Identity, new Vector3(0, 1, 0), Vector3.One);
        JointTransform[] frames = new JointTransform[_frameCount * _joints.Length];
        for (int frame = 0; frame < _frameCount; frame++)
        {
            float time = frame / FrameRate;
            int at = frame * _joints.Length;
            frames[at] = root;
            frames[at + 1] = pelvis;
            frames[at + 2] = new JointTransform(Quaternion.Identity, new Vector3(0.1f, _left(time) - 1, 0), Vector3.One);
            frames[at + 3] = new JointTransform(Quaternion.Identity, new Vector3(-0.1f, _right(time) - 1, 0), Vector3.One);
        }

        RawClip raw = new()
        {
            Name = "Step",
            FrameRate = FrameRate,
            FrameCount = _frameCount,
            Joints = _joints,
            Parents = _parents,
            Rest = frames[.._joints.Length],
            Frames = frames,
        };
        ClipOptions options = new() { RootMotion = RootMotionMode.None };
        return ClipCompressor.Compress(raw, options);
    }
}
