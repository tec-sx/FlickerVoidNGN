using System.Numerics;

using Arch.Core;

using FlickerVoid.Engine.Animation.Animators;
using FlickerVoid.Engine.Animation.Frames;
using FlickerVoid.Engine.Animation.Skeletons;
using FlickerVoid.Engine.Animation.Tests.Skeletons;
using FlickerVoid.Engine.Rendering.Extraction;
using FlickerVoid.Engine.Rendering.Meshes;
using FlickerVoid.Engine.Runtime.Loop;

namespace FlickerVoid.Engine.Animation.Tests.Frames;

public sealed class AnimationSystemTests : IDisposable
{
    private const string Slider = AnimationSystemTestsBuilder.Slider;

    private static readonly Vector3 Tip = new(0, 2, 0);

    private readonly AnimationSystemTestsBuilder _builder = new();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void AdvancesEachAnimatorByTheFrameTimeAtItsSpeed()
    {
        _builder.WithCharacter(Slider, new MeshAnimator { Time = 0.25f }, out Entity first);
        _builder.WithCharacter(Slider, new MeshAnimator { Speed = 0.5f }, out Entity second);
        AnimationSystem system = _builder.Build();
        GameTime frame = AnimationSystemTestsBuilder.Frame(seconds: 0.2f);

        system.Update(frame);

        _builder.TimeOf(first).Should().BeApproximately(0.45f, 1e-5f);
        _builder.TimeOf(second).Should().BeApproximately(0.1f, 1e-5f);
    }

    [Fact]
    public void HoldsEveryAnimatorAndPoseWhileTheGameIsPaused()
    {
        _builder.WithCharacter(Slider, new MeshAnimator { Time = 0.5f }, out Entity character);
        AnimationSystem system = _builder.Build();
        system.Update(AnimationSystemTestsBuilder.Frame(seconds: 0.2f));
        Vector3 before = _builder.Skin(character, 1, Tip);
        GameTime paused = AnimationSystemTestsBuilder.Frame(seconds: 0.2f) with { Paused = true };

        system.Update(paused);

        _builder.TimeOf(character).Should().BeApproximately(0.7f, 1e-5f);
        _builder.Skin(character, 1, Tip).Should().Be(before);
        _builder.Palette.TryGet(character.Id, out SkinPose pose);
        pose.Changed.Should().BeFalse("the pose held, so the renderer neither skins nor refits it again");
    }

    [Fact]
    public void FillsThePaletteWithEachCharactersSkinAtItsTime()
    {
        _builder.WithCharacter(Slider, new MeshAnimator { Animation = "Slide", Time = 0.25f }, out Entity character);
        AnimationSystem system = _builder.Build();

        system.Play(0.25f);

        _builder.Palette.TryGet(character.Id, out SkinPose pose).Should().BeTrue();
        pose.JointCount.Should().Be(2);
        pose.ScaleOffset.Should().Be(-1, "nothing in the rig or the take scales");
        pose.Changed.Should().BeTrue();
        _builder.Skin(character, 1, Tip).Should().BeApproximately(new Vector3(0.5f, 2, 0), 0.001f);
        _builder.Skin(character, 0, Vector3.UnitY).Should().BeApproximately(Vector3.UnitY, 1e-5f);
    }

    [Fact]
    public void WrapsALoopingTakesTimeAndHoldsAnotherAtItsEnd()
    {
        _builder.WithCharacter(Slider, new MeshAnimator { Animation = "Slide", Time = 0.9f }, out Entity looping);
        _builder.WithCharacter(Slider, new MeshAnimator { Animation = "Slide Once", Time = 0.9f }, out Entity once);
        AnimationSystem system = _builder.Build();

        system.Play(0.2f);

        _builder.TimeOf(looping).Should().BeApproximately(0.1f, 1e-5f);
        _builder.TimeOf(once).Should().Be(1);
        _builder.Skin(looping, 1, Tip).Should().BeApproximately(new Vector3(0.1f, 2, 0), 0.001f);
        _builder.Skin(once, 1, Tip).Should().BeApproximately(new Vector3(1, 2, 0), 0.001f);
    }

    [Fact]
    public void PlaysTheRigsFirstTakeWhenTheAnimatorNamesNone()
    {
        _builder.WithCharacter(Slider, new MeshAnimator { Time = 0.5f }, out Entity character);
        AnimationSystem system = _builder.Build();

        system.Play(0);

        _builder.Skin(character, 1, Tip).Should().BeApproximately(new Vector3(0.5f, 2, 0), 0.001f, "Slide is the rig's first take");
    }

    [Fact]
    public void HoldsTheRestPoseForATakeTheRigLacks()
    {
        _builder.WithCharacter(Slider, new MeshAnimator { Animation = "Jump", Time = 0.5f }, out Entity character);
        AnimationSystem system = _builder.Build();

        system.Play(0.1f);

        _builder.Skin(character, 1, Tip).Should().BeApproximately(Tip, 1e-5f);
    }

    [Fact]
    public void WritesScalesBesideTheJointsOfATakeThatScales()
    {
        _builder.WithCharacter(Slider, new MeshAnimator { Animation = "Grow", Time = 0.5f }, out Entity character);
        AnimationSystem system = _builder.Build();

        system.Play(0);

        _builder.Palette.TryGet(character.Id, out SkinPose pose);
        pose.ScaleOffset.Should().BeGreaterThanOrEqualTo(0);
        Vector3 near = new(0, 1.1f, 0);
        _builder.Skin(character, 1, near).Should().BeApproximately(new Vector3(0, 1.15f, 0), 0.001f, "the bone grew by half, so a point a tenth of a metre out stands half as far again");
    }

    [Fact]
    public void LeavesMeshesWithoutARigOutOfThePalette()
    {
        _builder.WithCharacter("Crate.glb", new MeshAnimator(), out Entity crate);
        AnimationSystem system = _builder.Build();

        system.Play(0.1f);

        _builder.Palette.TryGet(crate.Id, out _).Should().BeFalse();
        system.CharacterCount.Should().Be(0);
    }

    [Fact]
    public void LeavesHiddenMeshesOutOfThePalette()
    {
        _builder.WithCharacter(Slider, new MeshAnimator(), out Entity character);
        AnimationSystem system = _builder.Build();
        system.Play(0.1f);

        _builder.World.Add(character, new Hidden());
        system.Play(0.1f);

        _builder.Palette.TryGet(character.Id, out _).Should().BeFalse();
        system.CharacterCount.Should().Be(0);
    }

    [Fact]
    public void ReadsARigAgainWhenItsFileChanges()
    {
        _builder.WithCharacter(Slider, new MeshAnimator { Animation = "Slide", Time = 0.5f }, out Entity character);
        AnimationSystem system = _builder.Build();
        system.Play(0);
        Rig longer = new RigTestsBuilder().WithJoint("root", null, Vector3.Zero).WithJoint("bone", "root", new Vector3(0, 1, 0)).WithTake("Slide", "bone", new Vector3(2, 0, 0)).Build();
        _builder.WithRig(Slider, longer);

        _builder.NotifyRigChanged(Slider);
        system.Play(0);

        _builder.Skin(character, 1, Tip).Should().BeApproximately(new Vector3(1, 2, 0), 0.001f, "the new take slides twice as far");
    }

    [Fact]
    public void PosesTheSameOnOneThreadAndOnMany()
    {
        float[] posed = PoseCrowd(workers: 0);
        float[] threaded = PoseCrowd(workers: 3);

        threaded.Should().Equal(posed);
    }

    private static float[] PoseCrowd(int workers)
    {
        using AnimationSystemTestsBuilder builder = new();
        if (workers > 0)
        {
            builder.WithWorkers(workers);
        }

        string[] takes = ["Slide", "Slide Once", "Grow"];
        for (int index = 0; index < 50; index++)
        {
            MeshAnimator animator = new() { Animation = takes[index % takes.Length], Time = index * 0.037f };
            builder.WithCharacter(Slider, animator, out _);
        }

        AnimationSystem system = builder.Build();
        system.Play(0.1f);
        system.Play(0.1f);
        float[] joints = [.. builder.Palette.Joints.ToArray().SelectMany(static joint => new[] { joint.X, joint.Y, joint.Z, joint.W })];
        float[] scales = [.. builder.Palette.Scales.ToArray().SelectMany(static scale => new[] { scale.X, scale.Y, scale.Z })];
        return [.. joints, .. scales];
    }
}
