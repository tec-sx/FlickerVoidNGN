using System;
using System.Linq;
using System.Numerics;
using Straylight.Extensions.Gameplay.Character.Styles;
using Straylight.Framework.Gameplay.Animation.Actors;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Procedural;
using Straylight.Framework.Gameplay.Animation.Tests;
using Straylight.Framework.Gameplay.Animation.Tests.Procedural;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Gameplay.Character.Tests.Styles;

public sealed class LocomotionStyleNodeTests
{
    private static readonly TagRegistry Tags = new TagRegistry();

    private const float Sway = 0.2f;

    private static readonly Quaternion Swayed = Quaternion.CreateFromAxisAngle(Vector3.UnitY, Sway);

    private static readonly Quaternion Hung = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -MathF.PI / 2);

    [Fact]
    public void ChangesNothingInTheNeutralStyle()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new LocomotionStyle());
        ModelPose before = Unstyled();

        ModelPose pose = builder.Run(instance);

        foreach (string joint in new[] { "pelvis", "head", "hand_l", "foot_l", "foot_r" })
        {
            pose.GetPosition(builder.Joint(joint)).Should().BeApproximately(before.GetPosition(builder.Joint(joint)), 1e-5f, joint);
        }
    }

    [Fact]
    public void ScalesThePelvissTurnFromRestByTheHipSwing()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new LocomotionStyle { HipSwing = 1.5f, SpineCompensation = 0 });

        ModelPose pose = builder.Run(instance);

        Yaw(pose.GetRotation(builder.Joint("pelvis"))).Should().BeApproximately(Sway * 1.5f, 1e-4f);
    }

    [Fact]
    public void KeepsTheFeetWhereTheClipPutThemWhileThePelvisSways()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new LocomotionStyle { HipSwing = 2, HipBob = 0 });
        ModelPose before = Unstyled();

        ModelPose pose = builder.Run(instance);

        pose.GetPosition(builder.Joint("foot_l")).Should().BeApproximately(before.GetPosition(builder.Joint("foot_l")), 1e-3f);
        pose.GetPosition(builder.Joint("foot_r")).Should().BeApproximately(before.GetPosition(builder.Joint("foot_r")), 1e-3f);
    }

    [Fact]
    public void TurnsTheSpineBackAgainstThePelvissChange()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new LocomotionStyle { HipSwing = 2, SpineCompensation = 1 });

        ModelPose pose = builder.Run(instance);

        Yaw(pose.GetRotation(builder.Joint("pelvis"))).Should().BeApproximately(Sway * 2, 1e-4f);
        Yaw(pose.GetRotation(builder.Joint("chest"))).Should().BeApproximately(Sway, 1e-4f, "the upper body keeps the turn the clip gave it");
    }

    [Fact]
    public void LeansTheSpineForward()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new LocomotionStyle { SpineLean = 1 }, sway: false);

        ModelPose pose = builder.Run(instance);

        Vector3 up = Vector3.Transform(Vector3.UnitY, pose.GetRotation(builder.Joint("chest")));
        float.RadiansToDegrees(MathF.Asin(up.Z)).Should().BeApproximately(15, 0.01f);
    }

    [Fact]
    public void SwingsTheLeftArmBackWhenTheCyclePutsTheRightForward()
    {
        LocomotionStyle style = new() { ArmSwing = 1, ArmStiffness = 1, Randomness = 0 };
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(style, sway: false, hang: true);
        instance.SetPhase(ProceduralNodeTestsBuilder.Scope, 0.25f);
        Vector3 hand = Unstyled(sway: false, hang: true).GetPosition(builder.Joint("hand_l"));

        ModelPose pose = RunFor(builder, instance, 10);

        Vector3 swung = pose.GetPosition(builder.Joint("hand_l")) - hand;
        swung.Z.Should().BeApproximately(-0.18f, 0.002f, "a full swing back of 20 cm, stiff arms swinging 0.9 of it");
        swung.Y.Should().BeApproximately(0.054f, 0.002f);
        swung.X.Should().BeApproximately(0.036f, 0.002f, "outward");
    }

    [Fact]
    public void SwingsARelaxedArmPastItsMarkBeforeItSettles()
    {
        LocomotionStyle style = new() { ArmSwing = 1, ArmStiffness = 0, Randomness = 0 };
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(style, sway: false, hang: true);
        instance.SetPhase(ProceduralNodeTestsBuilder.Scope, 0.25f);
        float hung = Unstyled(sway: false, hang: true).GetPosition(builder.Joint("hand_l")).Z;
        float furthest = 0;

        for (int frame = 0; frame < 120; frame++)
        {
            ModelPose pose = builder.Run(instance);
            furthest = MathF.Min(furthest, pose.GetPosition(builder.Joint("hand_l")).Z - hung);
        }

        furthest.Should().BeLessThan(-0.20f * 1.15f, "a relaxed arm overshoots its swing");
    }

    [Fact]
    public void NarrowsTheStepOfPlantedFeetByLessThanOfSwingingOnes()
    {
        LocomotionStyle style = new() { StepWidth = -1, LegStiffness = 1, Randomness = 0 };
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(style, sway: false);
        ModelPose rest = builder.Rest();

        ModelPose pose = RunFor(builder, instance, 10);

        float left = pose.GetPosition(builder.Joint("foot_l")).X - rest.GetPosition(builder.Joint("foot_l")).X;
        float right = pose.GetPosition(builder.Joint("foot_r")).X - rest.GetPosition(builder.Joint("foot_r")).X;
        left.Should().BeApproximately(-0.045f, 0.001f, "15 cm, a planted foot taking 0.3 of it");
        right.Should().BeApproximately(0.045f, 0.001f);
    }

    [Fact]
    public void KeepsTheFeetApartByTheLeastSeparation()
    {
        LocomotionStyle style = new() { StepWidth = -1, LegStiffness = 1, Randomness = 0, MinStepSeparation = 0.18f };
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(style, sway: false);

        ModelPose pose = RunFor(builder, instance, 10);

        float apart = pose.GetPosition(builder.Joint("foot_l")).X - pose.GetPosition(builder.Joint("foot_r")).X;
        apart.Should().BeApproximately(0.18f, 0.002f);
    }

    [Fact]
    public void WalksInTheStyleOfATagTheCharacterHolds()
    {
        TaggedStyle drunk = new() { Tag = Tags.Declare("Status.Drunk"), Style = new StyleChoice { Preset = "Drunk" } };
        LocomotionStyleNode node = Node();
        node.Styles.Add(drunk);
        node.BlendTime = 0;
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new LocomotionStyle(), node: node);
        instance.AddTag(Tags.Declare("Status.Drunk"));

        ModelPose pose = builder.Run(instance);

        Yaw(pose.GetRotation(builder.Joint("pelvis"))).Should().BeApproximately(Sway * 1.6f, 1e-3f);
    }

    [Fact]
    public void BlendsIntoANewStyleOverItsBlendTime()
    {
        TaggedStyle drunk = new() { Tag = Tags.Declare("Status.Drunk"), Style = new StyleChoice { Values = new LocomotionStyle { HipSwing = 2, SpineCompensation = 0 } } };
        LocomotionStyleNode node = Node();
        node.Styles.Add(drunk);
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new LocomotionStyle { SpineCompensation = 0 }, node: node);
        builder.Run(instance);
        instance.AddTag(Tags.Declare("Status.Drunk"));

        ModelPose pose = builder.Run(instance, 0.5f);

        float share = 1 - MathF.Exp(-1);
        Yaw(pose.GetRotation(builder.Joint("pelvis"))).Should().BeApproximately(Sway * (1 + share), 1e-3f);
    }

    [Fact]
    public void TakesTheCharacterFilesPreset()
    {
        StyleChoice feminine = new() { Preset = "Feminine" };

        LocomotionStyle style = feminine.Resolve();

        style.HipSwing.Should().Be(1.5f);
        style.StepWidth.Should().Be(-0.3f);
        new StyleChoice().Resolve().HipSwing.Should().Be(1, "no preset is the neutral style");
    }

    private static LocomotionStyleNode Node() => new(CharacterNodeTestsBuilder.Trait) { Spine = ["spine", "chest"] };

    /// <summary>The node in the style over the rest pose, the pelvis swayed by <see cref="Sway"/> and the left arm hung down when asked.</summary>
    private static (ProceduralNodeTestsBuilder Builder, PoseGraphInstance Instance) Build(LocomotionStyle style, bool sway = true, LocomotionStyleNode? node = null, bool hang = false)
    {
        ProceduralNodeTestsBuilder builder = CharacterNodeTestsBuilder.Create(style: style);
        Turn(builder, sway, hang);
        builder.With(node ?? Node());
        return (builder, builder.BuildInstance());
    }

    /// <summary>The pose the node is given: the rest pose with the pelvis swayed and the arm hung as asked.</summary>
    private static ModelPose Unstyled(bool sway = true, bool hang = false)
    {
        ProceduralNodeTestsBuilder plain = CharacterNodeTestsBuilder.Create();
        Turn(plain, sway, hang);
        LocomotionStyleNode node = Node();
        node.Weight = 0;
        plain.With(node);
        return plain.Run(plain.BuildInstance());
    }

    private static void Turn(ProceduralNodeTestsBuilder builder, bool sway, bool hang)
    {
        if (sway)
        {
            builder.WithTurn("pelvis", Swayed);
        }

        if (hang)
        {
            builder.WithTurn("upperarm_l", Hung);
        }
    }

    private static ModelPose RunFor(ProceduralNodeTestsBuilder builder, PoseGraphInstance instance, float seconds)
    {
        ModelPose pose = builder.Run(instance);
        for (float time = 1 / 60f; time < seconds; time += 1 / 60f)
        {
            pose = builder.Run(instance);
        }

        return pose;
    }

    /// <summary>The turn about the up axis of a rotation that turns about little else.</summary>
    private static float Yaw(Quaternion rotation)
    {
        Vector3 ahead = Vector3.Transform(Vector3.UnitZ, rotation);
        return MathF.Atan2(ahead.X, ahead.Z);
    }
}
