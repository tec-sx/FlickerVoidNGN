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

namespace Straylight.Extensions.Gameplay.Quadruped.Tests;

/// <summary>The Quadruped extension's dog, a boxy body on the Quadruped skeleton, as a game places, poses and draws it.</summary>
public sealed class DogTests : IDisposable
{
    private readonly CharacterKindTestsBuilder _builder = new CharacterKindTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void TheSkeletonStandsOnFourFeetFacingForwardWithItsSidesMirrored()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Content", "Extensions", "Quadruped", "Quadruped.slskeleton");
        using FileStream stream = File.OpenRead(path);
        Skeleton skeleton = Skeleton.FromFile(SkeletonFile.Read(stream, path));

        ReadOnlySpan<JointTransform> rest = skeleton.ModelRestPose;
        skeleton.JointCount.Should().Be(36);
        rest[skeleton.Find("toe_l")].Translation.Y.Should().BeApproximately(0, 0.001f);
        rest[skeleton.Find("finger_r")].Translation.Y.Should().BeInRange(0, 0.05f);
        rest[skeleton.Find("head")].Translation.Z.Should().BeGreaterThan(rest[skeleton.Find("pelvis")].Translation.Z);
        skeleton.Mirror[skeleton.Find("hand_l")].Should().Be(skeleton.Find("hand_r"));
        skeleton.Mirror[skeleton.Find("tail_04")].Should().Be(skeleton.Find("tail_04"));
        skeleton.Masks.Keys.Should().BeEquivalentTo(["Spine", "Legs", "Tail", "Head"]);
    }

    [Fact]
    public void IsACharacterStandingOnItsLegsAndForelegsLookingAndSwingingItsTail()
    {
        _builder.WithKind(new QuadrupedExtension()).WithActor(QuadrupedExtension.Dog).Build();

        _builder.Run(1);

        ActorRig rig = _builder.Rig;
        Skeleton skeleton = rig.Body.Skeleton;
        rig.Problems.Should().BeEmpty();
        rig.Limbs.Keys.Should().BeEquivalentTo(["Leg.Left", "Leg.Right", "Foreleg.Left", "Foreleg.Right"]);
        RigFeet feet = _builder.Rigging.Feet!;
        feet.Count.Should().Be(4);
        skeleton.Names[feet.Left.End].Should().Be("foot_l");
        skeleton.Names[feet.FrontRight!.End].Should().Be("hand_r");
        RigLook look = rig.Look!;
        look.Joints.Should().HaveCount(3);
        skeleton.Names[look.Joints[^1]].Should().Be("head");
        rig.Jiggle.Should().ContainSingle();
        rig.Jiggle[0].Name.Should().Be("Tail");
        rig.Jiggle[0].Joints.Should().HaveCount(4);
        _builder.CountWarnings().Should().Be(0, _builder.Told());
    }

    [Fact]
    public void StandsItsFourFeetOnAStepOnceASetupStandsThem()
    {
        _builder.WithKind(new QuadrupedExtension()).WithStanding(QuadrupedExtension.Dog, QuadrupedExtension.Skeleton);
        _builder.WithFloor(0.1f).WithActor(CharacterKindTestsBuilder.StandingCharacter).Build();

        _builder.Run(3);

        Skeleton skeleton = _builder.Rig.Body.Skeleton;
        ReadOnlySpan<JointTransform> pose = _builder.Game.Animation.Animators.GetModelPose(_builder.Actor);
        ReadOnlySpan<JointTransform> rest = skeleton.ModelRestPose;
        foreach (string foot in new string[] { "foot_l", "foot_r", "hand_l", "hand_r" })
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
        _builder.WithKind(new QuadrupedExtension()).WithActor(QuadrupedExtension.Dog).Build();

        _builder.Run(1);

        Game game = _builder.Game;
        Rig rig = game.Animation.Library.FindRig(QuadrupedExtension.Folder + "Dog.glb")!;
        Skeleton skeleton = game.Animation.Library.FindSkeleton(QuadrupedExtension.Skeleton)!;
        rig.Skeleton.Should().Be(QuadrupedExtension.Skeleton);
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
    public void IsDrawnAsOneSkinnedPartOnTheQuadrupedSkeleton()
    {
        _builder.WithKind(new QuadrupedExtension()).WithGraphics().WithActor(QuadrupedExtension.Dog);
        Game game = _builder.Build();

        _builder.Run(2);

        Entity dog = _builder.Actor;
        Mesh? mesh = game.Graphics!.Meshes.GetMesh(dog);
        mesh.Should().NotBeNull();
        mesh!.Name.Should().Be(MeshTable.GetBuiltPath(QuadrupedExtension.Folder + "Dog.glb"));
        mesh.PartCount.Should().Be(1, "a character is one draw, its colours a palette in one painting");
        game.Animation.Animators.GetModelPose(dog).Length.Should().Be(36);
        RenderScene scene = game.Graphics.GetScene(RenderLayers.World);
        scene.Skins.Count.Should().Be(1);
        _builder.CountWarnings().Should().Be(0, _builder.Told());
    }

    [Fact]
    public void StandsOnTheGroundAtItsPlace()
    {
        _builder.WithKind(new QuadrupedExtension()).WithGraphics().WithActor(QuadrupedExtension.Dog);
        Game game = _builder.Build();

        _builder.Run(2);

        Mesh mesh = game.Graphics!.Meshes.GetMesh(_builder.Actor)!;
        mesh.Box.Min.Y.Should().BeApproximately(0, 0.001f, "its feet are on its place");
    }
}
