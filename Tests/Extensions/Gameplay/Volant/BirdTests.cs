using System;
using System.IO;
using System.Numerics;
using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Managers.Graphics.Scene;
using Straylight.Extensions.Gameplay.Biped.Tests;
using Straylight.Extensions.Gameplay.Character.Feet;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation.Procedural;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using Straylight.Framework.Presentation.Graphics.Views;

namespace Straylight.Extensions.Gameplay.Volant.Tests;

/// <summary>The Volant extension's bird, a boxy body on the Volant skeleton, as a game places, poses and draws it.</summary>
public sealed class BirdTests : IDisposable
{
    private readonly CharacterKindTestsBuilder _builder = new CharacterKindTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void TheSkeletonStandsOnTwoFeetFacingForwardWithItsWingsSpreadAndItsSidesMirrored()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Content", "Extensions", "Volant", "Volant.slskeleton");
        using FileStream stream = File.OpenRead(path);
        Skeleton skeleton = Skeleton.FromFile(SkeletonFile.Read(stream, path));

        ReadOnlySpan<JointTransform> rest = skeleton.ModelRestPose;
        skeleton.JointCount.Should().Be(44);
        rest[skeleton.Find("toe_l")].Translation.Y.Should().BeApproximately(0, 0.001f);
        rest[skeleton.Find("wing_tip_l")].Translation.X.Should().BeGreaterThan(0.9f, "the wings are spread level");
        rest[skeleton.Find("head")].Translation.Z.Should().BeGreaterThan(rest[skeleton.Find("pelvis")].Translation.Z);
        skeleton.Mirror[skeleton.Find("wing_02_l")].Should().Be(skeleton.Find("wing_02_r"));
        skeleton.Masks.Keys.Should().BeEquivalentTo(["Spine", "Wings", "Legs", "Tail", "Head"]);
    }

    [Fact]
    public void IsACharacterStandingOnItsLegsWithWingsAndLooking()
    {
        _builder.WithKind(new VolantExtension()).WithActor(VolantExtension.Bird).Build();

        _builder.Run(1);

        ActorRig rig = _builder.Rig;
        Skeleton skeleton = rig.Body.Skeleton;
        rig.Problems.Should().BeEmpty();
        rig.Limbs.Keys.Should().BeEquivalentTo(["Leg.Left", "Leg.Right", "Wing.Left", "Wing.Right"]);
        rig.Limbs["Wing.Left"].Joints.Should().HaveCount(4, "a wing is a chain from the shoulder to the tip");
        skeleton.Names[rig.Limbs["Wing.Right"].End].Should().Be("wing_tip_r");
        RigFeet feet = _builder.Rigging.Feet!;
        feet.Count.Should().Be(2);
        skeleton.Names[feet.Right.End].Should().Be("foot_r");
        RigLook look = rig.Look!;
        look.Joints.Should().HaveCount(3);
        skeleton.Names[look.Joints[^1]].Should().Be("head");
        _builder.CountWarnings().Should().Be(0, _builder.Told());
    }

    [Fact]
    public void StandsItsFeetOnAStepOnceASetupStandsThem()
    {
        _builder.WithKind(new VolantExtension()).WithStanding(VolantExtension.Bird, VolantExtension.Skeleton);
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
        _builder.WithKind(new VolantExtension()).WithActor(VolantExtension.Bird).Build();

        _builder.Run(1);

        Game game = _builder.Game;
        Rig rig = game.Animation.Library.FindRig(VolantExtension.Folder + "Bird.glb")!;
        Skeleton skeleton = game.Animation.Library.FindSkeleton(VolantExtension.Skeleton)!;
        rig.Skeleton.Should().Be(VolantExtension.Skeleton);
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
    public void IsDrawnAsOneSkinnedPartOnTheVolantSkeleton()
    {
        _builder.WithKind(new VolantExtension()).WithGraphics().WithActor(VolantExtension.Bird);
        Game game = _builder.Build();

        _builder.Run(2);

        Entity bird = _builder.Actor;
        Mesh? mesh = game.Graphics!.Meshes.GetMesh(bird);
        mesh.Should().NotBeNull();
        mesh!.Name.Should().Be(MeshTable.GetBuiltPath(VolantExtension.Folder + "Bird.glb"));
        mesh.PartCount.Should().Be(1, "a character is one draw, its colours a palette in one painting");
        game.Animation.Animators.GetModelPose(bird).Length.Should().Be(44);
        RenderScene scene = game.Graphics.GetScene(RenderLayers.World);
        scene.Skins.Count.Should().Be(1);
        _builder.CountWarnings().Should().Be(0, _builder.Told());
    }

    [Fact]
    public void StandsOnTheGroundAtItsPlace()
    {
        _builder.WithKind(new VolantExtension()).WithGraphics().WithActor(VolantExtension.Bird);
        Game game = _builder.Build();

        _builder.Run(2);

        Mesh mesh = game.Graphics!.Meshes.GetMesh(_builder.Actor)!;
        mesh.Box.Min.Y.Should().BeApproximately(0, 0.001f, "its feet are on its place");
    }
}
