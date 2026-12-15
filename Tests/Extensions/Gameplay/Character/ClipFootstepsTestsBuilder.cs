using System;
using System.Numerics;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using Straylight.Framework.Gameplay.Animation.Tests.Clips;
using Straylight.Framework.Gameplay.Animation.Tests.Procedural;
using Straylight.Framework.Gameplay.Animation.Tests.Skeletons;

namespace Straylight.Extensions.Gameplay.Character.Tests;

/// <summary>Builds clips of a pair of feet stepping: each foot on the ground for some frames, lifted for the rest.</summary>
internal sealed class ClipFootstepsTestsBuilder
{
    private const float FrameRate = 30;

    private string[] _joints = new string[] { "root", "pelvis", "foot_l", "foot_r" };
    private int[] _parents = new int[] { -1, 0, 1, 1 };
    private bool _chains;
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

    /// <summary>
    /// Feet named as the glTF fox's are, two joints each (<c>b_LeftFoot01_017</c> holding <c>b_LeftFoot02_018</c>), only the
    /// lower one stepping.
    /// </summary>
    public ClipFootstepsTestsBuilder WithFoxFeet()
    {
        _joints = new string[] { "b_Root_00", "b_Hip_01", "b_LeftFoot01_017", "b_LeftFoot02_018", "b_RightFoot01_021", "b_RightFoot02_022" };
        _parents = new int[] { -1, 0, 1, 2, 1, 4 };
        _chains = true;
        return this;
    }

    public ClipFootstepsTestsBuilder WithFrames(int frames)
    {
        _frameCount = frames;
        return this;
    }

    public Clip Build()
    {
        JointTransform root = new JointTransform(Quaternion.Identity, Vector3.Zero, Vector3.One);
        JointTransform pelvis = new JointTransform(Quaternion.Identity, new Vector3(0, 1, 0), Vector3.One);
        JointTransform[] frames = new JointTransform[_frameCount * _joints.Length];
        for (int frame = 0; frame < _frameCount; frame++)
        {
            float time = frame / FrameRate;
            int at = frame * _joints.Length;
            frames[at] = root;
            frames[at + 1] = pelvis;
            if (_chains)
            {
                frames[at + 2] = new JointTransform(Quaternion.Identity, new Vector3(0.1f, -0.5f, 0), Vector3.One);
                frames[at + 3] = new JointTransform(Quaternion.Identity, new Vector3(0, _left(time) - 0.5f, 0), Vector3.One);
                frames[at + 4] = new JointTransform(Quaternion.Identity, new Vector3(-0.1f, -0.5f, 0), Vector3.One);
                frames[at + 5] = new JointTransform(Quaternion.Identity, new Vector3(0, _right(time) - 0.5f, 0), Vector3.One);
                continue;
            }

            frames[at + 2] = new JointTransform(Quaternion.Identity, new Vector3(0.1f, _left(time) - 1, 0), Vector3.One);
            frames[at + 3] = new JointTransform(Quaternion.Identity, new Vector3(-0.1f, _right(time) - 1, 0), Vector3.One);
        }

        RawClip raw = new RawClip()
        {
            Name = "Step",
            FrameRate = FrameRate,
            FrameCount = _frameCount,
            Joints = _joints,
            Parents = _parents,
            Rest = frames.AsSpan(0, _joints.Length).ToArray(),
            Frames = frames,
        };
        ClipOptions options = new ClipOptions() { RootMotion = RootMotionMode.None };
        return ClipCompressor.Compress(raw, options);
    }
}
