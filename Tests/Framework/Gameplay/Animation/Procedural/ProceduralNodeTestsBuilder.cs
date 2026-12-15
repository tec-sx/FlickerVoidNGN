using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Framework.Gameplay.Animation.BlendSpaces;
using Straylight.Framework.Gameplay.Animation.Characters;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Graphs.Nodes;
using Straylight.Framework.Gameplay.Animation.Poses;
using Straylight.Framework.Gameplay.Animation.Procedural;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using Straylight.Framework.Gameplay.Animation.Tests.Clips;
using Straylight.Framework.Gameplay.Animation.Tests.Skeletons;
using Straylight.Framework.Gameplay.Animation.Traits;

namespace Straylight.Framework.Gameplay.Animation.Tests.Procedural;

/// <summary>
/// Builds a pose graph that plays the FullBody scope (the rest pose until a clip plays there) through one procedural node into
/// the output, on a small humanoid standing on the floor and facing +Z, with a character file that rigs it: the left arm, both
/// legs (two bones), the left leg to the ball (three bones) and the spine (a chain) as limbs, the left arm's animation-driven
/// target, a look through the chest, neck and head with an eye, a braid that jiggles off a head proxy, and a
/// flinch, a twist joint halfway along the left forearm, and forelegs hanging from the chest as limbs; its mask Head weighs the head
/// alone. Traits an extension adds give it their parts (<see cref="WithTrait"/>). At rest the left hand is at (0.8, 1.5, 0), the left foot at
/// (0.1, 0.1, 0), the left forefoot at (0.12, 0.1, 0.3), the chest at (0, 1.35, 0) and the head at (0, 1.7, 0).
/// </summary>
internal sealed class ProceduralNodeTestsBuilder : IAnimationAssets
{
    public const string Scope = "FullBody";

    private readonly PoseGraphFile _file = new() { Skeleton = "Humanoid.slskeleton", Scopes = [Scope] };
    private readonly Dictionary<string, Clip> _clips = new(StringComparer.Ordinal);
    private readonly List<TurnJointNode> _turns = [];
    private readonly List<AnimationTrait> _traits = [];
    private float _drivenWeight = 1;
    private Vector3 _drivenTarget = new(0.6f, 1.3f, 0.2f);
    private Skeleton? _skeleton;
    private Body? _body;

    public CharacterFile Character { get; } = new()
    {
        Skeleton = "Humanoid.slskeleton",
        Ik = new CharacterIk
        {
            Limbs =
            {
                ["Arm.Left"] = new CharacterLimb { Root = "upperarm_l", End = "hand_l" },
                ["Leg.Left"] = new CharacterLimb { Root = "thigh_l", End = "foot_l" },
                ["Leg.Right"] = new CharacterLimb { Root = "thigh_r", End = "foot_r" },
                ["Leg.Long"] = new CharacterLimb { Root = "thigh_l", End = "ball_l", Solver = IkSolver.ThreeBone },
                ["Spine"] = new CharacterLimb { Root = "spine", End = "head", Solver = IkSolver.Chain },
                ["Foreleg.Left"] = new CharacterLimb { Root = "foreleg_l", End = "forefoot_l" },
                ["Foreleg.Right"] = new CharacterLimb { Root = "foreleg_r", End = "forefoot_r" },
            },
            AnimationDriven = { ["Arm.Left"] = new CharacterDrivenTarget { Target = "ik_hand_l", Weight = "ik_weight_l" } },
            Look = new CharacterLook { Joints = { ["chest"] = 0.2f, ["neck"] = 0.3f, ["head"] = 0.5f }, Eyes = { "eye_l" } },
        },
        Parts = { ["HeadProxy"] = new CharacterPart { Kind = CharacterPartKind.Proxy, Joint = "head", Shape = ProxyShape.Sphere, Radius = 0.12f } },
        Jiggle = { ["Braid"] = new CharacterJiggle { Joints = { "braid_01", "braid_02" }, Collides = { "HeadProxy" } } },
        Impulses =
        {
            ["Flinch"] = new CharacterImpulse
            {
                Joints = { new CharacterImpulseJoint { Joint = "spine", Weight = 1 }, new CharacterImpulseJoint { Joint = "neck", Weight = 0.5f, Delay = 0.1f } },
            },
        },
    };

    public Skeleton Skeleton => _skeleton ??= BuildSkeleton();

    public Body Body => _body ??= new Body(Skeleton);

    /// <summary>
    /// Gives the character the traits, registered in <see cref="Types"/>, each with its part of the file made by
    /// <paramref name="part"/>; the instance gets what the rig's part makes for an animator, as an animator made by the game does.
    /// </summary>
    public ProceduralNodeTestsBuilder WithTrait(AnimationTrait trait, object part)
    {
        if (trait.Slot < 0)
        {
            Types.RegisterTrait(trait);
        }

        _traits.Add(trait);
        Character.SetTrait(trait.Slot, part);
        return this;
    }

    /// <summary>The kinds the traits are registered with.</summary>
    public AnimationTypes Types { get; } = new();

    public ProceduralNodeTestsBuilder WithDrivenTarget(Vector3 position, float weight)
    {
        _drivenTarget = position;
        _drivenWeight = weight;
        return this;
    }

    public ProceduralNodeTestsBuilder WithClip(string path, Func<ClipCompressorTestsBuilder, ClipCompressorTestsBuilder> shape)
    {
        ClipCompressorTestsBuilder builder = new();
        _clips[path] = shape(builder).Build();
        return this;
    }

    /// <summary>Turns a joint in its parent before the node, call it before <see cref="With"/>.</summary>
    public ProceduralNodeTestsBuilder WithTurn(string joint, Quaternion rotation)
    {
        _turns.Add(new TurnJointNode { Id = $"turn{_turns.Count}", Joint = joint, Rotation = rotation });
        return this;
    }

    /// <summary>The node between the FullBody scope, with the turns after it, and the output, its pose pin fed by the last.</summary>
    public ProceduralNodeTestsBuilder With(PoseNode node)
    {
        node.Id = "node";
        _file.Nodes.Add(new ScopeNode { Id = "body", Scope = Scope });
        string from = "body";
        foreach (TurnJointNode turn in _turns)
        {
            _file.Nodes.Add(turn);
            _file.Links.Add(new GraphLink { From = from, To = turn.Id, Input = "Pose" });
            from = turn.Id;
        }

        _file.Nodes.Add(node);
        _file.Nodes.Add(new OutputNode { Id = "output" });
        _file.Links.Add(new GraphLink { From = from, To = "node", Input = "Pose" });
        _file.Links.Add(new GraphLink { From = "node", To = "output", Input = "Pose" });
        return this;
    }

    /// <summary>Feeds the node's value pin from a parameter of the same name.</summary>
    public ProceduralNodeTestsBuilder WithParameter(string pin)
    {
        _file.Nodes.Add(new ParameterNode { Id = pin, Name = pin });
        _file.Links.Add(new GraphLink { From = pin, To = "node", Input = pin });
        return this;
    }

    public PoseGraphInstance BuildInstance()
    {
        PoseGraph graph = PoseGraph.Compile(_file, Body, this);
        CharacterRig rig = CharacterRig.Build(Character, Body, _traits);
        PoseGraphInstance instance = new(graph) { Rig = rig };
        foreach (AnimationTrait trait in _traits)
        {
            object? part = rig.GetTrait(trait.Slot);
            if (part is not null)
            {
                instance.Inputs.SetTrait(trait.Slot, trait.Create(part));
            }
        }

        return instance;
    }

    public int Joint(string name) => Skeleton.Find(name);

    /// <summary>A clip of the builder's own, bound to the body.</summary>
    public ClipBinding Bind(string path) => new(_clips[path], Body);

    /// <summary>Steps the character on and works out its pose, seen in the skeleton's space.</summary>
    public ModelPose Run(PoseGraphInstance instance, float seconds = 1 / 60f)
    {
        instance.Update(seconds);
        PoseBuffer pose = instance.Evaluate();
        return Read(pose);
    }

    /// <summary>The rest pose seen in the skeleton's space.</summary>
    public ModelPose Rest()
    {
        PoseBuffer pose = Body.CreatePose();
        pose.SetPose(Skeleton.RestPose);
        return Read(pose);
    }

    private ModelPose Read(PoseBuffer pose)
    {
        PoseBuffer copy = Body.CreatePose();
        copy.CopyFrom(pose);
        ModelPose model = new(Skeleton);
        model.Read(copy);
        return model;
    }

    private Skeleton BuildSkeleton()
    {
        Quaternion held = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.5f);
        return new SkeletonTestsBuilder()
            .WithJoint("root", null, Vector3.Zero)
            .WithJoint("pelvis", "root", new Vector3(0, 1, 0))
            .WithJoint("spine", "pelvis", new Vector3(0, 0.15f, 0))
            .WithJoint("chest", "spine", new Vector3(0, 0.2f, 0))
            .WithJoint("neck", "chest", new Vector3(0, 0.25f, 0))
            .WithJoint("head", "neck", new Vector3(0, 0.1f, 0))
            .WithJoint("eye_l", "head", new Vector3(0.03f, 0.08f, 0.08f))
            .WithJoint("braid_01", "head", new Vector3(0, 0.05f, -0.1f))
            .WithJoint("braid_02", "braid_01", new Vector3(0, -0.15f, 0))
            .WithJoint("braid_03", "braid_02", new Vector3(0, -0.15f, 0))
            .WithJoint("upperarm_l", "chest", new Vector3(0.2f, 0.15f, 0))
            .WithJoint("lowerarm_l", "upperarm_l", new Vector3(0.3f, 0, -0.03f))
            .WithJoint("hand_l", "lowerarm_l", new Vector3(0.3f, 0, 0.03f))
            .WithJoint("thigh_l", "pelvis", new Vector3(0.1f, 0, 0))
            .WithJoint("calf_l", "thigh_l", new Vector3(0, -0.45f, 0.03f))
            .WithJoint("foot_l", "calf_l", new Vector3(0, -0.45f, -0.03f))
            .WithJoint("ball_l", "foot_l", new Vector3(0, -0.08f, 0.12f))
            .WithJoint("thigh_r", "pelvis", new Vector3(-0.1f, 0, 0))
            .WithJoint("calf_r", "thigh_r", new Vector3(0, -0.45f, 0.03f))
            .WithJoint("foot_r", "calf_r", new Vector3(0, -0.45f, -0.03f))
            .WithJoint("ball_r", "foot_r", new Vector3(0, -0.08f, 0.12f))
            .WithJoint("ik_hand_l", "root", _drivenTarget, held)
            .WithJoint("ik_weight_l", "root", new Vector3(_drivenWeight, 0, 0))
            .WithJoint("twist_l", "lowerarm_l", new Vector3(0.15f, 0, 0.015f))
            .WithJoint("foreleg_l", "chest", new Vector3(0.12f, 0, 0.3f))
            .WithJoint("forecalf_l", "foreleg_l", new Vector3(0, -0.6f, 0.03f))
            .WithJoint("forefoot_l", "forecalf_l", new Vector3(0, -0.65f, -0.03f))
            .WithJoint("foreleg_r", "chest", new Vector3(-0.12f, 0, 0.3f))
            .WithJoint("forecalf_r", "foreleg_r", new Vector3(0, -0.6f, 0.03f))
            .WithJoint("forefoot_r", "forecalf_r", new Vector3(0, -0.65f, -0.03f))
            .WithMaskJoint("Head", "head", 1)
            .Build();
    }

    Clip? IAnimationAssets.FindClip(string path) => _clips.GetValueOrDefault(path);

    BlendSpace? IAnimationAssets.FindBlendSpace(string path) => null;
}
