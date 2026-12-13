using System.Numerics;

using Arch.Core;

using FlickerVoid.EngineLegacy.Animation.Animators;
using FlickerVoid.EngineLegacy.Animation.BlendSpaces;
using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Frames;
using FlickerVoid.EngineLegacy.Animation.Graphs;
using FlickerVoid.EngineLegacy.Animation.Skeletons;
using FlickerVoid.EngineLegacy.Animation.Sockets;
using FlickerVoid.EngineLegacy.Animation.Tests.Clips;
using FlickerVoid.EngineLegacy.Animation.Tests.Skeletons;
using FlickerVoid.EngineLegacy.Rendering.Extraction;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Geometry;
using FlickerVoid.EngineLegacy.Runtime.Loop;

namespace FlickerVoid.EngineLegacy.Animation.Tests.Frames;

public sealed class AnimationSystemTests : IDisposable
{
    private const string Slider = AnimationSystemTestsBuilder.Slider;
    private const string Body = AnimationSystemTestsBuilder.Body;
    private const string Wave = "Wave.fvclip";
    private const string Walk = "Walk.fvclip";
    private const string Run = "Run.fvclip";
    private const string Move = "Move.fvblend";

    private static readonly Vector3 Tip = new(0, 2, 0);
    private static readonly Vector3 LeftHand = new(0.7f, 1.5f, 0);
    private static readonly Quaternion FacingX = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2);
    private static readonly Func<ClipCompressorTestsBuilder, ClipCompressorTestsBuilder> Waving = static clip => clip.WithFrames(31).WithSwing("arm_l", Vector3.UnitZ, 1, 1);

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
    public void CountsTheCharactersItWorkedOutAnewAndThoseThatHeldTheirPose()
    {
        _builder.WithCharacter(Slider, new MeshAnimator { Animation = "Slide" }, out _);
        _builder.WithCharacter(Slider, new MeshAnimator { Animation = "Stand", Speed = 0 }, out _);
        _builder.WithAnimator(Slider, Plays("Slider.glb#Slide"), out _);
        AnimationSystem system = _builder.Build();
        system.Play(0.1f);

        system.Play(0.1f);

        AnimationStatistics statistics = system.Statistics;
        statistics.Characters.Should().Be(3);
        statistics.Changed.Should().Be(2, "the standing take's time does not move");
        statistics.Held.Should().Be(1);
        statistics.Animators.Should().Be(1, "one plays a setup, the others their mesh's own takes");
        statistics.Total.Should().BeGreaterThan(0);
        statistics.Total.Should().Be(statistics.Gathering + statistics.Updating + statistics.Skinning + statistics.Finishing);
    }

    [Fact]
    public void HoldsASetupStoppedByItsSpeedUntilWhatItReadsChanges()
    {
        _builder.WithAnimator(Slider, Plays("Slider.glb#Slide") with { Speed = 0 }, out Entity character);
        AnimationSystem system = _builder.Build();
        system.Play(0.1f);

        system.Play(0.1f);

        system.Statistics.Held.Should().Be(1, "a stopped animator's time does not move and nothing it plays changed");
        _builder.World.Get<Animator>(character).Plays.Clear();
        system.Play(0.1f);
        system.Statistics.Changed.Should().Be(1, "stopping what plays changes the pose");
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
    public void TellsTheSkeletonACharacterIsPosedOnAndItsLastPoseInTheModelsSpace()
    {
        _builder.WithCharacter(Slider, new MeshAnimator { Animation = "Slide", Time = 0.25f }, out Entity character);
        _builder.WithCharacter("Crate.glb", new MeshAnimator(), out Entity crate);
        AnimationSystem system = _builder.Build();

        system.Play(0.25f);

        system.TryGetPose(character, out Skeleton? skeleton, out ReadOnlySpan<JointTransform> pose).Should().BeTrue();
        skeleton!.Names.Should().Equal("root", "bone");
        skeleton.Parents[1].Should().Be(0);
        pose[1].Translation.Should().BeApproximately(new Vector3(0.5f, 1, 0), 0.001f);
        system.TryGetPose(crate, out _, out _).Should().BeFalse("a mesh without a rig is posed by nothing");
    }

    [Fact]
    public void PlaysAClipInMemoryInPlaceOfTheTakeItNames()
    {
        Rig rig = AnimationSystemTestsBuilder.SliderRig();
        Clip slide = rig.FindTake("Slide")!;
        Clip stand = rig.FindTake("Stand")!;
        _builder.WithCharacter(Slider, new MeshAnimator { Animation = "Stand", Clip = slide, Time = 0.25f, Speed = 0 }, out Entity character);
        AnimationSystem system = _builder.Build();

        system.Play(0.1f);
        Vector3 sliding = _builder.Skin(character, 1, Tip);
        _builder.World.Set(character, new MeshAnimator { Animation = "Slide", Clip = stand, Time = 0.25f, Speed = 0 });
        system.Play(0.1f);

        sliding.Should().BeApproximately(new Vector3(0.25f, 2, 0), 0.001f);
        _builder.Skin(character, 1, Tip).Should().BeApproximately(Tip, 0.001f, "another clip in memory plays at once, whatever the take's name");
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
    public void WeighsTheMeshsMorphsByTheCurvesOfTheTakeItPlays()
    {
        Rig rig = new RigTestsBuilder().WithJoint("root", null, Vector3.Zero).WithMorph("Blink").WithMorph("Smile").WithCurveTake("Smile", "Smile", 1).Build();
        _builder.WithRig("Smiler.glb", rig).WithCharacter("Smiler.glb", new MeshAnimator { Animation = "Smile", Time = 0.25f }, out Entity character);
        AnimationSystem system = _builder.Build();

        system.Play(0.25f);

        _builder.Palette.TryGet(character.Id, out SkinPose pose).Should().BeTrue();
        pose.MorphCount.Should().Be(2);
        _builder.Palette.GetMorphs(pose).ToArray().Should().Equal([0, 0.5f], static (weight, expected) => MathF.Abs(weight - expected) < 1e-3f);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WeighsTheMeshsMorphsByTheCurvesOfTheClipsItsSetupPlays(bool onSkeleton)
    {
        Animator animator = Plays("Smile.fvclip");
        if (onSkeleton)
        {
            animator.Skeleton = AnimationSystemTestsBuilder.BodySkeleton;
        }

        _builder.WithRig("Face.glb", AnimationSystemTestsBuilder.BodyRig(morphs: ["Blink", "Smile"])).WithClip("Smile.fvclip", static clip => clip.WithFrames(31).WithCurve("Smile", static time => time));
        _builder.WithAnimator("Face.glb", animator, out Entity hero);
        AnimationSystem system = _builder.Build();

        system.Play(0.25f);

        _builder.Palette.TryGet(hero.Id, out SkinPose pose).Should().BeTrue();
        _builder.Palette.GetMorphs(pose).ToArray().Should().Equal([0, 0.25f], static (weight, expected) => MathF.Abs(weight - expected) < 1e-3f);
    }

    [Fact]
    public void LeavesMeshesWithoutARigOutOfThePalette()
    {
        _builder.WithCharacter("Crate.glb", new MeshAnimator(), out Entity crate);
        AnimationSystem system = _builder.Build();

        system.Play(0.1f);

        _builder.Palette.TryGet(crate.Id, out _).Should().BeFalse();
        system.Statistics.Characters.Should().Be(0);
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
        system.Statistics.Characters.Should().Be(0);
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

    [Fact]
    public void PlaysAClipInTheFullBodyScopeOfAnAnimatorWithoutASetup()
    {
        _builder.WithClip(Wave, Waving).WithAnimator(Body, Plays(Wave), out Entity hero);
        AnimationSystem system = _builder.Build();

        system.Play(0.25f);

        JointTransform hand = PlaceIn(Waving, 0.25f, "hand_l");
        _builder.SkinJoint(hero, "hand_l").Should().BeApproximately(hand.Translation, 1e-4f);
        _builder.SkinJoint(hero, "hand_r").Should().BeApproximately(new Vector3(-0.7f, 1.5f, 0), 1e-4f);
        system.Statistics.Characters.Should().Be(1);
    }

    [Fact]
    public void PlaysAModelsTakeNamedAfterItsModelOrTheFirstForTheModelAlone()
    {
        _builder.WithAnimator(Slider, Plays("Slider.glb#Stand"), out Entity standing);
        _builder.WithAnimator(Slider, Plays(Slider), out Entity sliding);
        AnimationSystem system = _builder.Build();

        system.Play(0.25f);

        _builder.Skin(standing, 1, Tip).Should().BeApproximately(Tip, 1e-4f);
        _builder.Skin(sliding, 1, Tip).Should().BeApproximately(new Vector3(0.25f, 2, 0), 0.001f, "Slide is the rig's first take");
    }

    [Fact]
    public void CrossFadesFromWhatPlayedWhenTheAnimatorPlaysSomethingElse()
    {
        _builder.WithAnimator(Slider, Plays("Slider.glb#Slide Once"), out Entity hero);
        AnimationSystem system = _builder.Build();
        system.Play(1);

        _builder.World.Get<Animator>(hero).Plays[Animator.FullBody] = "Slider.glb#Stand";
        system.Play(0.1f);
        Vector3 halfway = _builder.Skin(hero, 1, Tip);
        system.Play(0.1f);

        halfway.Should().BeApproximately(new Vector3(0.5f, 2, 0), 0.001f, "half the fade has passed");
        _builder.Skin(hero, 1, Tip).Should().BeApproximately(Tip, 1e-4f);
    }

    [Fact]
    public void FadesAScopeToRestWhenNothingPlaysInIt()
    {
        _builder.WithAnimator(Slider, Plays("Slider.glb#Slide Once"), out Entity hero);
        AnimationSystem system = _builder.Build();
        system.Play(1);

        _builder.World.Get<Animator>(hero).Plays.Clear();
        system.Play(0.1f);
        Vector3 halfway = _builder.Skin(hero, 1, Tip);
        system.Play(0.1f);

        halfway.Should().BeApproximately(new Vector3(0.5f, 2, 0), 0.001f);
        _builder.Skin(hero, 1, Tip).Should().BeApproximately(Tip, 1e-4f);
    }

    [Fact]
    public void AHiddenCharacterKeepsItsPlayAndPlaysOnWhenShownAgain()
    {
        _builder.WithAnimator(Slider, Plays("Slider.glb#Slide Once"), out Entity hero);
        AnimationSystem system = _builder.Build();
        system.Play(1);
        PoseGraphInstance played = system.FindInstance(hero)!;

        _builder.World.Add(hero, new Hidden());
        system.Play(0.1f);
        _builder.World.Remove<Hidden>(hero);
        system.Play(0.1f);

        system.FindInstance(hero).Should().BeSameAs(played);
        _builder.Skin(hero, 1, Tip).Should().BeApproximately(new Vector3(1, 2, 0), 0.001f, "the clip held at its end, not played again");
    }

    [Fact]
    public void ForgetsACharacterOnceNothingPosesIt()
    {
        _builder.WithAnimator(Slider, Plays("Slider.glb#Slide Once"), out Entity hero);
        AnimationSystem system = _builder.Build();
        system.Play(0.1f);

        _builder.World.Remove<Animator>(hero);
        system.Play(0.1f);

        system.FindInstance(hero).Should().BeNull();
    }

    [Fact]
    public void DrivesABlendSpaceByTheCharactersParameters()
    {
        WithLocomotion(RootMotionMode.Mover);
        Animator animator = Plays(Move) with { MeasureMotion = false };
        _builder.WithAnimator(Body, animator, out Entity hero);
        _builder.WithParameters(hero, new AnimationParameters { Values = { ["Speed"] = 4 } });
        AnimationSystem system = _builder.Build();

        system.Play(0.2f);

        JointTransform hand = PlaceIn(Running(RootMotionMode.Mover), 0.2f, "hand_r");
        _builder.SkinJoint(hero, "hand_r").Should().BeApproximately(hand.Translation, 1e-4f, "at the run's own speed only the run plays, 0.2 s into its half-second loop");
    }

    [Fact]
    public void MeasuresTheSpeedAndDirectionTheCharacterMovesAt()
    {
        _builder.WithClip(Wave, Waving).WithAnimator(Body, Plays(Wave), out Entity hero, new Transform { Rotation = FacingX });
        AnimationSystem system = _builder.Build();

        for (int frame = 0; frame < 40; frame++)
        {
            ref Transform transform = ref _builder.World.Get<Transform>(hero);
            transform.Position += new Vector3(0, 0, -0.1f);
            system.Play(0.05f);
        }

        PoseGraphInstance instance = system.FindInstance(hero)!;
        instance.GetParameter("Speed").Should().BeApproximately(2, 1e-3f);
        instance.GetParameter("Direction").Should().BeApproximately(90, 0.01f, "facing +X, the character's left is -Z");
    }

    [Fact]
    public void MovesTheCharacterByTheRootMotionOfWhatItPlays()
    {
        _builder.WithClip(Walk, Walking(RootMotionMode.Animation));
        Transform start = new() { Position = new Vector3(1, 0, 0), Rotation = FacingX, Scale = new Vector3(2) };
        _builder.WithAnimator(Body, Plays(Walk), out Entity hero, start);
        AnimationSystem system = _builder.Build();

        system.Play(0.5f);

        Transform moved = _builder.TransformOf(hero);
        moved.Position.Should().BeApproximately(new Vector3(2.5f, 0, 0), 0.002f, "the walk goes 0.75 m forward in its half second, twice that at twice the size, and forward is +X");
        moved.Rotation.Should().BeApproximately(FacingX, 1e-4f);
    }

    [Fact]
    public void HandsTheRootMotionToTheCharactersMoverInPlaceOfMovingItsTransform()
    {
        _builder.WithClip(Walk, Walking(RootMotionMode.Animation));
        Transform start = new() { Position = new Vector3(1, 0, 0), Rotation = FacingX, Scale = new Vector3(2) };
        _builder.WithAnimator(Body, Plays(Walk), out Entity hero, start);
        _builder.World.Add(hero, new RootMotionHandover());
        AnimationSystem system = _builder.Build();

        system.Play(0.25f);
        system.Play(0.25f);

        _builder.TransformOf(hero).Position.Should().Be(new Vector3(1, 0, 0));
        RootMotionHandover handover = _builder.World.Get<RootMotionHandover>(hero);
        handover.Moved.Should().BeApproximately(new Vector3(1.5f, 0, 0), 0.002f, "the walk's half second, as it would have moved the transform");
        handover.Turned.Should().BeApproximately(Quaternion.Identity, 1e-4f);
    }

    [Fact]
    public void SendsThePassedEventsOnTheGamesEventsInTheOrderThatTheyWerePassed()
    {
        _builder.WithClip(Walk, Walking(RootMotionMode.Mover));
        _builder.WithAnimator(Body, Plays(Walk), out Entity slow);
        _builder.WithAnimator(Body, Plays(Walk) with { Speed = 2 }, out Entity fast, name: "Fast");
        AnimationSystem system = _builder.Build();

        system.Play(0.2f);

        _builder.DispatchEvents().Should().Equal(new AnimationEvent(fast, "Step", "Test", 0.05f), new AnimationEvent(slow, "Step", "Test", 0.1f));
    }

    [Fact]
    public void FindsASocketsTargetOnceItComes()
    {
        _builder.WithClip(Wave, Waving).WithSocket(new SocketAttachment { Target = "Hero", Socket = "hand_l" }, out Entity lantern);
        AnimationSystem system = _builder.Build();
        system.Play(0.25f);
        system.Play(0.25f);

        Transform placed = new() { Position = new Vector3(5, 0, 0) };
        _builder.WithAnimator(Body, Plays(Wave), out _, placed);
        system.Play(0.25f);

        _builder.TransformOf(lantern).Position.X.Should().BeGreaterThan(4, "the lantern hangs on the hero that came after it");
    }

    [Fact]
    public void PlacesWhatHangsOnASocketAtItsJoint()
    {
        Transform placed = new() { Position = new Vector3(5, 0, 0), Rotation = FacingX };
        _builder.WithClip(Wave, Waving).WithAnimator(Body, Plays(Wave), out Entity hero, placed);
        SocketAttachment lanternSocket = new() { Target = "Hero", Socket = "hand_l", Offset = new Vector3(0, 0.1f, 0) };
        _builder.WithSocket(lanternSocket, out Entity lantern);
        _builder.WithSocket(new SocketAttachment { Socket = "hand_r" }, out Entity sword, parent: "Hero");
        AnimationSystem system = _builder.Build();

        system.Play(0.25f);

        JointTransform hand = PlaceIn(Waving, 0.25f, "hand_l");
        Quaternion turned = FacingX * hand.Rotation;
        Vector3 handPlace = Vector3.Transform(hand.Translation, FacingX);
        Vector3 above = Vector3.Transform(new Vector3(0, 0.1f, 0), turned);
        Transform lanternPlace = _builder.TransformOf(lantern);
        lanternPlace.Position.Should().BeApproximately(placed.Position + handPlace + above, 1e-4f);
        lanternPlace.Rotation.Should().BeApproximately(turned, 1e-4f);
        _builder.TransformOf(sword).Position.Should().BeApproximately(new Vector3(5, 1.5f, 0.7f), 1e-4f, "the entity it is nested under carries the socket");
    }

    [Fact]
    public void BoundsEachCharactersPosedSkinInThePalette()
    {
        _builder.WithCharacter(Slider, new MeshAnimator { Animation = "Slide", Time = 0.25f }, out Entity mesh);
        _builder.WithAnimator(Slider, Plays("Slider.glb#Slide Once"), out Entity animated);
        Rig unmeasured = new RigTestsBuilder().WithJoint("root", null, Vector3.Zero).Build();
        _builder.WithRig("Unmeasured.glb", unmeasured).WithCharacter("Unmeasured.glb", new MeshAnimator(), out Entity bare);
        AnimationSystem system = _builder.Build();

        system.Play(0.25f);

        _builder.Palette.TryGetBounds(mesh.Id, out Bounds meshBounds).Should().BeTrue();
        meshBounds.Min.Should().BeApproximately(new Vector3(0, 0.5f, -0.5f), 0.002f);
        meshBounds.Max.Should().BeApproximately(new Vector3(1, 1.5f, 0.5f), 0.002f);
        _builder.Palette.TryGetBounds(animated.Id, out Bounds animatedBounds).Should().BeTrue();
        animatedBounds.Min.Should().BeApproximately(new Vector3(-0.25f, 0.5f, -0.5f), 0.002f);
        animatedBounds.Max.Should().BeApproximately(new Vector3(0.75f, 1.5f, 0.5f), 0.002f);
        _builder.Palette.TryGetBounds(bare.Id, out _).Should().BeFalse("its rig's reach was never measured, so it is never culled");
    }

    [Fact]
    public void ReadsAClipAgainWhenItsFileChanges()
    {
        _builder.WithClip(Wave, Waving).WithAnimator(Body, Plays(Wave), out Entity hero);
        AnimationSystem system = _builder.Build();
        system.Play(0.25f);

        _builder.WithClip(Wave, static clip => clip.WithFrames(31));
        _builder.NotifyChanged(Wave + ".bin");
        system.Play(0.25f);

        _builder.SkinJoint(hero, "hand_l").Should().BeApproximately(LeftHand, 1e-4f, "the new clip holds the arm still");
    }

    [Fact]
    public void HoldsEveryAnimatorWhileTheGameIsPaused()
    {
        _builder.WithClip(Walk, Walking(RootMotionMode.Animation)).WithAnimator(Body, Plays(Walk), out Entity hero);
        AnimationSystem system = _builder.Build();
        system.Update(AnimationSystemTestsBuilder.Frame(seconds: 0.05f));
        Vector3 hand = _builder.SkinJoint(hero, "hand_l");
        Transform before = _builder.TransformOf(hero);
        _builder.DispatchEvents();
        GameTime paused = AnimationSystemTestsBuilder.Frame(seconds: 0.2f) with { Paused = true };

        system.Update(paused);

        _builder.SkinJoint(hero, "hand_l").Should().Be(hand);
        _builder.TransformOf(hero).Should().Be(before);
        _builder.DispatchEvents().Should().BeEmpty();
        _builder.Palette.TryGet(hero.Id, out SkinPose pose);
        pose.Changed.Should().BeFalse();
    }

    [Fact]
    public void LaysTheSetupsScopesOverEachOtherOnItsSkeleton()
    {
        Func<ClipCompressorTestsBuilder, ClipCompressorTestsBuilder> travelling = static clip => clip.WithFrames(31).WithRootTravel(new Vector3(0, 0, 1.5f)).WithSwing("arm_l", Vector3.UnitZ, 1, 1);
        Func<ClipCompressorTestsBuilder, ClipCompressorTestsBuilder> waving = static clip => clip.WithFrames(31).WithSwing("arm_r", Vector3.UnitZ, 1, 1);
        _builder.WithClip(Walk, travelling).WithClip(Wave, waving).WithSetup("Body.fvanim", AnimationSystemTestsBuilder.LayeredSetup());
        Animator animator = new() { Setup = "Body.fvanim", Plays = { [Animator.FullBody] = Walk, ["UpperBody"] = Wave } };
        _builder.WithAnimator(Body, animator, out Entity hero);
        AnimationSystem system = _builder.Build();

        system.Play(0.25f);

        Vector3 forward = new(0, 0, 0.375f);
        JointTransform waved = PlaceIn(waving, 0.25f, "hand_r");
        _builder.SkinJoint(hero, "hand_r").Should().BeApproximately(waved.Translation + forward, 0.002f, "the upper body waves");
        _builder.SkinJoint(hero, "hand_l").Should().BeApproximately(LeftHand + forward, 0.002f, "the walk's swinging arm is under the upper body, but its root carries everything");
    }

    [Fact]
    public void FitsTheSkeletonToTheProportionsOfTheMeshsRig()
    {
        Rig tall = AnimationSystemTestsBuilder.BodyRig(pelvis: 1.2f);
        _builder.WithRig("Tall.glb", tall).WithAnimator("Tall.glb", new Animator { Skeleton = AnimationSystemTestsBuilder.BodySkeleton }, out Entity hero);
        AnimationSystem system = _builder.Build();

        system.Play(0.1f);

        Vector3 hand = new(0.7f, 1.7f, 0);
        _builder.Skin(hero, 4, hand).Should().BeApproximately(hand, 1e-4f, "at rest the skin keeps the mesh as it was bound");
    }

    [Fact]
    public void PosesAMeshOnTheSkeletonItsRigNamesWhenItsAnimatorAndSetupNameNone()
    {
        PoseGraphFile layered = AnimationSystemTestsBuilder.LayeredSetup();
        layered.Skeleton = "";
        Rig body = AnimationSystemTestsBuilder.BodyRig();
        Rig named = body.WithSkeleton(AnimationSystemTestsBuilder.BodySkeleton);
        _builder.WithRig("Named.glb", named).WithSetup("Layered.fvanim", layered).WithAnimator("Named.glb", new Animator { Setup = "Layered.fvanim" }, out Entity hero);
        AnimationSystem system = _builder.Build();

        system.Play(0.1f);

        _builder.Palette.TryGet(hero.Id, out _).Should().BeTrue("the setup's UpperBody mask is the named skeleton's, which the mesh's own joints lack");
    }

    [Fact]
    public void LeavesOutACharacterWhoseSetupCannotBeFound()
    {
        Animator animator = Plays(Wave) with { Setup = "Missing.fvanim" };
        _builder.WithClip(Wave, Waving).WithAnimator(Body, animator, out Entity hero);
        AnimationSystem system = _builder.Build();

        system.Play(0.1f);
        system.Play(0.1f);

        _builder.Palette.TryGet(hero.Id, out _).Should().BeFalse();
        system.Statistics.Characters.Should().Be(0);
    }

    [Fact]
    public void PosesAnimatorsTheSameOnOneThreadAndOnMany()
    {
        float[] posed = PoseAnimatedCrowd(workers: 0);
        float[] threaded = PoseAnimatedCrowd(workers: 3);

        threaded.Should().Equal(posed);
    }

    private static Animator Plays(string path)
    {
        return new Animator { Plays = { [Animator.FullBody] = path } };
    }

    /// <summary>A second's walk forward at 1.5 m/s swinging the left arm, a step 0.1 s in.</summary>
    private static Func<ClipCompressorTestsBuilder, ClipCompressorTestsBuilder> Walking(RootMotionMode mode)
    {
        ClipOptions options = new() { RootMotion = mode, Events = [new ClipEvent("Step", 0.1f)] };
        return clip => clip.WithFrames(31).WithRootTravel(new Vector3(0, 0, 1.5f)).WithSwing("arm_l", Vector3.UnitZ, 1, 1).WithOptions(options);
    }

    /// <summary>Half a second's run forward at 4 m/s swinging the right arm once.</summary>
    private static Func<ClipCompressorTestsBuilder, ClipCompressorTestsBuilder> Running(RootMotionMode mode)
    {
        ClipOptions options = new() { RootMotion = mode };
        return clip => clip.WithFrames(16).WithRootTravel(new Vector3(0, 0, 4)).WithSwing("arm_r", Vector3.UnitZ, 1, 2).WithOptions(options);
    }

    /// <summary>The walk, the run and a blend space between them by speed.</summary>
    private void WithLocomotion(RootMotionMode mode)
    {
        BlendSpaceFile move = new()
        {
            Axes = [new BlendSpaceAxis { Name = "Speed", Measure = BlendSpaceMeasure.Speed }],
            Examples = [new BlendSpaceExample { Clip = Walk }, new BlendSpaceExample { Clip = Run }],
        };
        _builder.WithClip(Walk, Walking(mode)).WithClip(Run, Running(mode)).WithBlendSpace(Move, move);
    }

    /// <summary>The joint's place in the model when the clip the shape makes plays on the small test body at the time.</summary>
    private static JointTransform PlaceIn(Func<ClipCompressorTestsBuilder, ClipCompressorTestsBuilder> shape, float time, string joint)
    {
        ClipCompressorTestsBuilder builder = new();
        Clip clip = shape(builder).Build();
        Body body = builder.CreateBody();
        ClipBinding binding = new(clip, body);
        JointTransform[] model = ClipCompressorTestsBuilder.SampleModel(binding, time);
        int index = body.Skeleton.Find(joint);
        return model[index];
    }

    private static float[] PoseAnimatedCrowd(int workers)
    {
        using AnimationSystemTestsBuilder builder = new();
        if (workers > 0)
        {
            builder.WithWorkers(workers);
        }

        BlendSpaceFile move = new()
        {
            Axes = [new BlendSpaceAxis { Name = "Speed", Measure = BlendSpaceMeasure.Speed }],
            Examples = [new BlendSpaceExample { Clip = Walk }, new BlendSpaceExample { Clip = Run }],
        };
        builder.WithClip(Walk, Walking(RootMotionMode.Animation)).WithClip(Run, Running(RootMotionMode.Animation)).WithBlendSpace(Move, move);
        for (int index = 0; index < 40; index++)
        {
            Animator animator = Plays(Move) with { Speed = 0.5f + (index * 0.05f), MeasureMotion = index % 2 == 0 };
            Transform placed = new() { Position = new Vector3(index, 0, 0) };
            builder.WithAnimator(Body, animator, out Entity character, placed, $"Walker {index}");
            builder.WithParameters(character, new AnimationParameters { Values = { ["Speed"] = 1 + (index % 7 * 0.5f) } });
        }

        AnimationSystem system = builder.Build();
        List<float> results = [];
        for (int frame = 0; frame < 3; frame++)
        {
            system.Play(0.1f);
            IReadOnlyList<AnimationEvent> events = builder.DispatchEvents();
            foreach (AnimationEvent passed in events)
            {
                results.Add(passed.Character.Id);
                results.Add(passed.Delay);
            }
        }

        foreach (Vector4 joint in builder.Palette.Joints)
        {
            results.AddRange([joint.X, joint.Y, joint.Z, joint.W]);
        }

        QueryDescription characters = new QueryDescription().WithAll<Transform, Animator>();
        builder.World.Query(in characters, (ref Transform transform) => results.AddRange([transform.Position.X, transform.Position.Z]));
        return [.. results];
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
