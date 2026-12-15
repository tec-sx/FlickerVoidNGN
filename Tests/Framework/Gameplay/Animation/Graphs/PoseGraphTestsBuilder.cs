using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Framework.Gameplay.Animation.BlendSpaces;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Graphs.Nodes;
using Straylight.Framework.Gameplay.Animation.Poses;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using Straylight.Framework.Gameplay.Animation.Tests.Clips;
using Straylight.Framework.Gameplay.Animation.Tests.Skeletons;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Animation.Tests.Graphs;

/// <summary>
/// Builds pose graphs over a small body whose four looping clips swing different joints (Wave the arms, Nod the spine and a
/// leg, Kick a leg and an arm, Sway the pelvis and an arm), compiles and plays them, and samples the clips straight for the
/// poses the graphs should give. The body's masks are Arms (both arms), Spine (the spine and all above it) and Upper (the same
/// with the spine itself at half).
/// </summary>
internal sealed class PoseGraphTestsBuilder : IAnimationAssets
{
    public const string Wave = "Wave.fvclip";
    public const string Nod = "Nod.fvclip";
    public const string Kick = "Kick.fvclip";
    public const string Sway = "Sway.fvclip";

    private readonly PoseGraphFile _file = new() { Skeleton = "Body.fvskeleton", Scopes = ["FullBody", "UpperBody"] };
    private readonly Dictionary<string, Clip> _clips = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ClipBinding> _bindings = new(StringComparer.Ordinal);

    public PoseGraphTestsBuilder()
    {
        Skeleton = new SkeletonTestsBuilder().WithBody()
            .WithBranch("Arms", "arm_l", 1)
            .WithBranch("Arms", "arm_r", 1)
            .WithBranch("Spine", "spine", 1)
            .WithBranch("Upper", "spine", 1)
            .WithMaskJoint("Upper", "spine", 0.5f)
            .Build();
        Body = new Body(Skeleton);
        WithClip(Wave, clip => clip.WithSwing("arm_l", Vector3.UnitZ, 1.2f, 1).WithSwing("arm_r", Vector3.UnitZ, -0.8f, 1));
        WithClip(Nod, clip => clip.WithSwing("spine", Vector3.UnitX, 0.5f, 1).WithSwing("leg_l", Vector3.UnitX, 0.4f, 2));
        WithClip(Kick, clip => clip.WithSwing("leg_l", Vector3.UnitX, 1.1f, 1).WithSwing("arm_l", Vector3.UnitY, 0.6f, 1));
        WithClip(Sway, clip => clip.WithSwing("pelvis", Vector3.UnitZ, 0.3f, 1).WithSwing("arm_r", Vector3.UnitX, 0.7f, 2));
    }

    public Skeleton Skeleton { get; }

    /// <summary>The game's tags the graphs' switches and the instances' held tags are declared in.</summary>
    public TagRegistry Tags { get; } = new TagRegistry();

    public Body Body { get; }

    public PoseGraphFile File => _file;

    public PoseGraphTestsBuilder WithClip(string path, Func<ClipCompressorTestsBuilder, ClipCompressorTestsBuilder> shape)
    {
        ClipCompressorTestsBuilder builder = new();
        Clip clip = shape(builder).Build();
        _clips[path] = clip;
        _bindings[path] = new ClipBinding(clip, Body);
        return this;
    }

    public PoseGraphTestsBuilder With(GraphNode node)
    {
        _file.Nodes.Add(node);
        return this;
    }

    public PoseGraphTestsBuilder WithClipNode(string id, string clip) => With(new ClipNode { Id = id, Clip = clip });

    public PoseGraphTestsBuilder WithParameter(string id, string name) => With(new ParameterNode { Id = id, Name = name });

    public PoseGraphTestsBuilder Link(string from, string to, string input)
    {
        _file.Links.Add(new GraphLink { From = from, To = to, Input = input });
        return this;
    }

    public PoseGraphTestsBuilder WithOutput(string from) => With(new OutputNode { Id = "output" }).Link(from, "output", "Pose");

    /// <summary>A blend of the clips Wave and Nod whose weight is the value of the node <paramref name="weight"/>.</summary>
    public PoseGraphTestsBuilder WithBlendBy(string weight)
    {
        return WithClipNode("wave", Wave)
            .WithClipNode("nod", Nod)
            .With(new BlendNode { Id = "blend" })
            .Link("wave", "blend", "A")
            .Link("nod", "blend", "B")
            .Link(weight, "blend", "Weight")
            .WithOutput("blend");
    }

    /// <summary>Makes the graph faulty in the named way, for the compiler to refuse.</summary>
    public PoseGraphTestsBuilder WithFault(string fault)
    {
        switch (fault)
        {
            case "NoOutput":
                return WithClipNode("wave", Wave);
            case "TwoOutputs":
                return WithClipNode("wave", Wave).WithOutput("wave").With(new OutputNode { Id = "second" });
            case "MissingPin":
                return WithClipNode("wave", Wave).With(new BlendNode { Id = "blend" }).Link("wave", "blend", "C").WithOutput("blend");
            case "ValueIntoPose":
                return WithParameter("lean", "Lean").With(new BlendNode { Id = "blend" }).Link("lean", "blend", "A").WithOutput("blend");
            case "PoseIntoValue":
                return WithClipNode("wave", Wave).With(new BlendNode { Id = "blend" }).Link("wave", "blend", "Weight").WithOutput("blend");
            case "TwoLinks":
                return WithClipNode("wave", Wave).WithClipNode("nod", Nod).With(new BlendNode { Id = "blend" })
                    .Link("wave", "blend", "A").Link("nod", "blend", "A").WithOutput("blend");
            case "Loop":
                return WithClipNode("wave", Wave).With(new BlendNode { Id = "first" }).With(new BlendNode { Id = "second" })
                    .Link("second", "first", "A").Link("first", "second", "A").Link("wave", "first", "B")
                    .Link("wave", "second", "B").WithOutput("second");
            case "UnknownNode":
                return With(new BlendNode { Id = "blend" }).Link("ghost", "blend", "A").WithOutput("blend");
            case "UnknownMask":
                return WithClipNode("wave", Wave).With(new LodMaskNode { Id = "far", Mask = "Tail" }).Link("wave", "far", "Pose").WithOutput("far");
            case "UnknownClip":
                return WithClipNode("missing", "Missing.fvclip").WithOutput("missing");
            case "UnknownScope":
                return With(new ScopeNode { Id = "tail", Scope = "Tail" }).WithOutput("tail");
            default:
                return WithClipNode("wave", Wave).WithClipNode("wave", Nod).WithOutput("wave");
        }
    }

    public PoseGraph Build() => PoseGraph.Compile(_file, Body, this);

    public PoseGraphInstance BuildInstance()
    {
        PoseGraph graph = Build();
        return CreateInstance(graph);
    }

    /// <summary>A character's instance of the graph, which knows the tags' tree.</summary>
    public PoseGraphInstance CreateInstance(PoseGraph graph)
    {
        PoseGraphInstance instance = new PoseGraphInstance(graph);
        instance.Registry = Tags;
        return instance;
    }

    public ClipBinding Bind(string clip) => _bindings[clip];

    /// <summary>The clip's pose at the time, sampled straight from it.</summary>
    public PoseBuffer Sample(string clip, float time)
    {
        PoseBuffer pose = Body.CreatePose();
        ClipSampler.Sample(_bindings[clip], time, pose);
        return pose;
    }

    public PoseBuffer Blend(PoseBuffer from, PoseBuffer to, float weight)
    {
        PoseBuffer output = Body.CreatePose();
        PoseMath.Blend(from, to, weight, output);
        return output;
    }

    public PoseBuffer Copy(PoseBuffer pose)
    {
        PoseBuffer copy = Body.CreatePose();
        copy.CopyFrom(pose);
        return copy;
    }

    /// <summary>The poses summed by weight joint by joint, each rotation turned the short way round to the sum so far, then normalised.</summary>
    public PoseBuffer WeightedSum(params (PoseBuffer Pose, float Weight)[] parts)
    {
        PoseBuffer output = Body.CreatePose();
        for (int joint = 0; joint < output.JointCount; joint++)
        {
            Quaternion rotation = default;
            Vector3 translation = Vector3.Zero;
            Vector3 scale = Vector3.Zero;
            foreach ((PoseBuffer pose, float weight) in parts)
            {
                JointTransform transform = pose.GetJoint(joint);
                Quaternion turn = transform.Rotation;
                if (Quaternion.Dot(rotation, turn) < 0)
                {
                    turn = -turn;
                }

                rotation += turn * weight;
                translation += transform.Translation * weight;
                scale += transform.Scale * weight;
            }

            JointTransform summed = new(Quaternion.Normalize(rotation), translation, scale);
            output.SetJoint(joint, summed);
        }

        return output;
    }

    Clip? IAnimationAssets.FindClip(string path) => _clips.GetValueOrDefault(path);

    BlendSpace? IAnimationAssets.FindBlendSpace(string path) => null;

    /// <summary>Asserts two poses turn, move and scale every joint alike and hold the same channels.</summary>
    public static void ShouldMatch(PoseBuffer actual, PoseBuffer expected, float precision = 1e-5f)
    {
        for (int joint = 0; joint < expected.JointCount; joint++)
        {
            JointTransform actualJoint = actual.GetJoint(joint);
            JointTransform expectedJoint = expected.GetJoint(joint);
            actualJoint.Rotation.Should().BeApproximately(expectedJoint.Rotation, precision);
            actualJoint.Translation.Should().BeApproximately(expectedJoint.Translation, precision, $"at joint {joint}");
            actualJoint.Scale.Should().BeApproximately(expectedJoint.Scale, precision, $"at joint {joint}");
        }

        for (int channel = 0; channel < expected.ChannelCount; channel++)
        {
            actual.Channels[channel].Should().BeApproximately(expected.Channels[channel], precision);
        }
    }
}
