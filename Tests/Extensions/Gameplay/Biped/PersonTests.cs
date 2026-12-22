using System;
using System.Numerics;
using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Managers.Graphics.Scene;
using Straylight.Extensions.Gameplay.Character.Feet;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation.Procedural;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using Straylight.Framework.Presentation.Graphics.Views;

namespace Straylight.Extensions.Gameplay.Biped.Tests;

/// <summary>The Biped extension's person, a boxy body on the Humanoid skeleton, as a game places, poses and draws it.</summary>
public sealed class PersonTests : IDisposable
{
    private readonly CharacterKindTestsBuilder _builder = new CharacterKindTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void IsACharacterWithArmsAndLegsTheMannequinsIkJointsDriveStandingOnItsLegsAndLooking()
    {
        _builder.WithKind(new BipedExtension()).WithActor(BipedExtension.Person).Build();

        _builder.Run(1);

        ActorRig rig = _builder.Rig;
        Skeleton skeleton = rig.Body.Skeleton;
        rig.Problems.Should().BeEmpty();
        rig.Limbs.Keys.Should().BeEquivalentTo(["Arm.Left", "Arm.Right", "Leg.Left", "Leg.Right"]);
        skeleton.Names[rig.Limbs["Arm.Right"].End].Should().Be("hand_r");
        rig.Driven.Keys.Should().BeEquivalentTo(["Arm.Left", "Arm.Right", "Leg.Left", "Leg.Right"]);
        RigLook look = rig.Look!;
        look.Joints.Should().HaveCount(4);
        skeleton.Names[look.Joints[^1]].Should().Be("head");
        RigFeet feet = _builder.Rigging.Feet!;
        feet.Count.Should().Be(2);
        skeleton.Names[feet.Left.End].Should().Be("foot_l");
        skeleton.Names[feet.Right.End].Should().Be("foot_r");
        _builder.CountWarnings().Should().Be(0, _builder.Told());
    }

    [Fact]
    public void StandsItsFeetOnAStepOnceASetupStandsThem()
    {
        _builder.WithKind(new BipedExtension()).WithStanding(BipedExtension.Person, BipedExtension.Skeleton);
        _builder.WithFloor(0.1f).WithActor(CharacterKindTestsBuilder.StandingCharacter).Build();

        _builder.Run(3);

        Skeleton skeleton = _builder.Rig.Body.Skeleton;
        ReadOnlySpan<JointTransform> pose = _builder.Game.Animation.Animators.GetModelPose(_builder.Actor);
        ReadOnlySpan<JointTransform> rest = skeleton.ModelRestPose;
        foreach (string foot in new string[] { "foot_l", "foot_r" })
        {
            int joint = skeleton.Find(foot);
            float raised = pose[joint].Translation.Y - rest[joint].Translation.Y;
            raised.Should().BeApproximately(0.1f, 0.01f, foot + " stands on the step");
        }

        _builder.CountWarnings().Should().Be(0, _builder.Told());
    }

    [Fact]
    public void IsBoundWhereItsSkeletonRests()
    {
        _builder.WithKind(new BipedExtension()).WithActor(BipedExtension.Person).Build();

        _builder.Run(1);

        Game game = _builder.Game;
        Rig rig = game.Animation.Library.FindRig(BipedExtension.Folder + "Person.glb")!;
        Skeleton skeleton = game.Animation.Library.FindSkeleton(BipedExtension.Skeleton)!;
        rig.Skeleton.Should().Be(BipedExtension.Skeleton);
        rig.Names.Should().Equal(skeleton.Names, "every joint of the skeleton is the rig's, in its order");
        ReadOnlySpan<JointTransform> rest = skeleton.ModelRestPose;
        for (int joint = 0; joint < rig.JointCount; joint++)
        {
            JointTransform atRest = JointTransform.Combine(rest[joint], rig.InverseBinds[joint]);
            atRest.Translation.Length().Should().BeLessThan(0.0001f, rig.Names[joint] + " is bound where the skeleton rests");
            float turned = MathF.Abs(Quaternion.Dot(atRest.Rotation, Quaternion.Identity));
            turned.Should().BeApproximately(1, 0.0001f, rig.Names[joint] + " is bound unturned");
        }
    }

    [Fact]
    public void IsDrawnAsOneSkinnedPartOnTheHumanoidSkeleton()
    {
        _builder.WithKind(new BipedExtension()).WithGraphics().WithActor(BipedExtension.Person);
        Game game = _builder.Build();

        _builder.Run(2);

        Entity person = _builder.Actor;
        Mesh? mesh = game.Graphics!.Meshes.GetMesh(person);
        mesh.Should().NotBeNull();
        mesh!.Name.Should().Be(MeshTable.GetBuiltPath(BipedExtension.Folder + "Person.glb"));
        mesh.PartCount.Should().Be(1, "a character is one draw, its colours a palette in one painting");
        game.Animation.Animators.GetModelPose(person).Length.Should().Be(93);
        RenderScene scene = game.Graphics.GetScene(RenderLayers.World);
        scene.Skins.Count.Should().Be(1);
        _builder.CountWarnings().Should().Be(0, _builder.Told());
    }

    [Fact]
    public void StandsOnTheGroundAtItsPlace()
    {
        _builder.WithKind(new BipedExtension()).WithGraphics().WithActor(BipedExtension.Person);
        Game game = _builder.Build();

        _builder.Run(2);

        Mesh mesh = game.Graphics!.Meshes.GetMesh(_builder.Actor)!;
        mesh.Box.Min.Y.Should().BeApproximately(0, 0.001f, "its feet are on its place");
    }
}
