using System.Collections.Generic;
using System.Numerics;

using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Tests.Skeletons;

/// <summary>
/// Builds rigs as the content build bakes them: joints in their parents' space, each bound where it rests unless told
/// otherwise, with takes made frame by frame and compressed.
/// </summary>
internal sealed class RigTestsBuilder
{
    private readonly List<string> _names = new List<string>();
    private readonly List<int> _parents = new List<int>();
    private readonly List<JointTransform> _rest = new List<JointTransform>();
    private readonly Dictionary<int, JointTransform> _binds = new Dictionary<int, JointTransform>();
    private readonly List<Clip> _takes = new List<Clip>();
    private readonly Dictionary<int, float> _radii = new Dictionary<int, float>();
    private readonly List<string> _morphs = new List<string>();

    public RigTestsBuilder WithJoint(string name, string? parent, Vector3 translation)
    {
        return WithJoint(name, parent, new JointTransform(Quaternion.Identity, translation, Vector3.One));
    }

    public RigTestsBuilder WithJoint(string name, string? parent, JointTransform rest)
    {
        int parentIndex = -1;
        if (parent is not null)
        {
            parentIndex = _names.IndexOf(parent);
        }

        _names.Add(name);
        _parents.Add(parentIndex);
        _rest.Add(rest);
        return this;
    }

    /// <summary>Binds the joint where it stands in the model at <paramref name="bind"/>, in place of where it rests.</summary>
    public RigTestsBuilder WithBind(string name, JointTransform bind)
    {
        int joint = _names.IndexOf(name);
        _binds[joint] = bind;
        return this;
    }

    /// <summary>Has the joint's skin reach <paramref name="radius"/> from where it is bound, as a mesh's farthest vertex on it would.</summary>
    public RigTestsBuilder WithRadius(string name, float radius)
    {
        int joint = _names.IndexOf(name);
        _radii[joint] = radius;
        return this;
    }

    /// <summary>Adds a morph of the model the rig skins, which its body has a channel for.</summary>
    public RigTestsBuilder WithMorph(string name)
    {
        _morphs.Add(name);
        return this;
    }

    /// <summary>A take holding every joint at rest while its curve of that name rises from 0 to <paramref name="to"/> over a second, at 30 frames a second.</summary>
    public RigTestsBuilder WithCurveTake(string name, string curve, float to)
    {
        const int frameCount = 31;
        JointTransform[] frames = new JointTransform[frameCount * _names.Count];
        float[] values = new float[frameCount];
        for (int frame = 0; frame < frameCount; frame++)
        {
            _rest.CopyTo(frames, frame * _names.Count);
            values[frame] = to * frame / 30f;
        }

        RawClip raw = new RawClip()
        {
            Name = name,
            FrameRate = 30,
            FrameCount = frameCount,
            Joints = _names.ToArray(),
            Parents = _parents.ToArray(),
            Rest = _rest.ToArray(),
            Frames = frames,
            Curves = { [curve] = values },
        };
        ClipOptions options = new ClipOptions() { RootMotion = RootMotionMode.None, Compression = CompressionSettings.Fine };
        Clip take = ClipCompressor.Compress(raw, options);
        _takes.Add(take);
        return this;
    }

    /// <summary>
    /// A take moving the joint from where it rests by <paramref name="offset"/> and scaling it to <paramref name="scale"/> over a
    /// second, at 30 frames a second.
    /// </summary>
    public RigTestsBuilder WithTake(string name, string joint, Vector3 offset, bool loop = true, float scale = 1)
    {
        int moving = _names.IndexOf(joint);
        const int frameCount = 31;
        JointTransform[] frames = new JointTransform[frameCount * _names.Count];
        for (int frame = 0; frame < frameCount; frame++)
        {
            float progress = frame / 30f;
            for (int index = 0; index < _names.Count; index++)
            {
                JointTransform rest = _rest[index];
                if (index == moving)
                {
                    Vector3 translation = rest.Translation + (offset * progress);
                    Vector3 scaled = Vector3.Lerp(Vector3.One, new Vector3(scale), progress);
                    rest = new JointTransform(rest.Rotation, translation, scaled);
                }

                frames[(frame * _names.Count) + index] = rest;
            }
        }

        RawClip raw = new RawClip()
        {
            Name = name,
            FrameRate = 30,
            FrameCount = frameCount,
            Joints = _names.ToArray(),
            Parents = _parents.ToArray(),
            Rest = _rest.ToArray(),
            Frames = frames,
        };
        ClipOptions options = new ClipOptions() { Loop = loop, RootMotion = RootMotionMode.None, Compression = CompressionSettings.Fine };
        Clip take = ClipCompressor.Compress(raw, options);
        _takes.Add(take);
        return this;
    }

    public Rig Build()
    {
        JointTransform[] model = new JointTransform[_names.Count];
        JointTransform[] inverseBinds = new JointTransform[_names.Count];
        for (int joint = 0; joint < model.Length; joint++)
        {
            int parent = _parents[joint];
            model[joint] = _rest[joint];
            if (parent >= 0)
            {
                model[joint] = JointTransform.Combine(model[parent], _rest[joint]);
            }

            JointTransform bind = model[joint];
            if (_binds.TryGetValue(joint, out JointTransform placed))
            {
                bind = placed;
            }

            inverseBinds[joint] = bind.Inverse();
        }

        float[] radii = new float[_names.Count];
        foreach ((int joint, float radius) in _radii)
        {
            radii[joint] = radius;
        }

        return new Rig { Names = _names.ToArray(), Parents = _parents.ToArray(), Rest = _rest.ToArray(), InverseBinds = inverseBinds, Takes = _takes.ToArray(), Radii = radii, Morphs = _morphs.ToArray() };
    }
}
