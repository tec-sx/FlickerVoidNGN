using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Animation.Animators;
using Straylight.Framework.Animation.Clips;
using Straylight.Framework.Animation.Graphs;
using Straylight.Framework.Animation.Skeletons;
using Straylight.Framework.Animation.Tests.Clips;
using Straylight.Framework.Animation.Tests.Skeletons;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Movers;

namespace Straylight.Framework.Animation.Tests.Frames;

public sealed class AnimationManagerTests : IDisposable
{
    private const string Slider = AnimationManagerTestsBuilder.Slider;
    private const string Body = AnimationManagerTestsBuilder.Body;
    private const string Wave = "Wave.slclip";
    private const string Walk = "Walk.slclip";
    private const string Run = "Run.slclip";
    private const string Move = "Move.slblend";

    private static readonly Vector3 Tip = new Vector3(0, 2, 0);
    private static readonly Vector3 LeftHand = new Vector3(0.7f, 1.5f, 0);
    private static readonly Quaternion FacingX = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2);
    private static readonly Func<ClipCompressorTestsBuilder, ClipCompressorTestsBuilder> Waving = static clip => clip.WithFrames(31).WithSwing("arm_l", Vector3.UnitZ, 1, 1);

    private readonly AnimationManagerTestsBuilder _builder = new AnimationManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void PlaysEachAnimatorAtItsSpeed()
    {
        _builder.Build();
        Entity first = _builder.Actor(Plays(Slider, "Slider.glb#Slide"));
        AnimatorDescription slow = Plays(Slider, "Slider.glb#Slide");
        slow.Speed = 0.5f;
        Entity second = _builder.Actor(slow);

        _builder.Frame(0.2f);

        _builder.Skin(first, 1, Tip).Should().BeApproximately(new Vector3(0.2f, 2, 0), 0.001f);
        _builder.Skin(second, 1, Tip).Should().BeApproximately(new Vector3(0.1f, 2, 0), 0.001f);
    }

    [Fact]
    public void HoldsEveryPoseThroughAFrameOfNoTime()
    {
        _builder.Build();
        Entity actor = _builder.Actor(Plays(Slider, "Slider.glb#Slide"));
        _builder.Frame(0.2f);
        Vector3 before = _builder.Skin(actor, 1, Tip);
        int version = _builder.Animation.Animators.GetPoseVersion(actor);

        _builder.Frame(0);

        _builder.Skin(actor, 1, Tip).Should().Be(before);
        _builder.Animation.Animators.GetPoseVersion(actor).Should().Be(version, "the pose held, so nothing that draws it needs it again");
        _builder.Animation.Posed.Length.Should().Be(0);
    }

    [Fact]
    public void PlaysAnAnimatorThatKeepsRealTimeThroughAFrameOfNoGameTime()
    {
        _builder.Build();
        Entity onStage = _builder.Actor(Plays(Slider, "Slider.glb#Slide"));
        Entity inTheWorld = _builder.Actor(Plays(Slider, "Slider.glb#Slide"));
        _builder.Animation.Animators.SetRealTime(onStage, true);

        _builder.Frame(0, 0.2f);

        _builder.Animation.Animators.IsRealTime(onStage).Should().BeTrue();
        _builder.Animation.Animators.IsRealTime(inTheWorld).Should().BeFalse();
        _builder.Skin(onStage, 1, Tip).Should().BeApproximately(new Vector3(0.2f, 2, 0), 0.001f);
        _builder.Skin(inTheWorld, 1, Tip).Should().BeApproximately(Tip, 0.001f);
    }

    [Fact]
    public void HoldsAStillAnimatorWhereItsTimeIsSetAsAScrubDoes()
    {
        _builder.Build();
        AnimatorDescription still = Plays(Slider, "Slider.glb#Slide");
        still.Speed = 0;
        Entity actor = _builder.Actor(still);
        AnimatorTable animators = _builder.Animation.Animators;
        _builder.Frame(0.1f);

        bool set = animators.SetTime(actor, AnimatorDescription.FullBody, 0.2f);
        _builder.Frame(0.1f);

        set.Should().BeTrue();
        animators.GetTime(actor, AnimatorDescription.FullBody).Should().BeApproximately(0.2f, 0.0001f);
        _builder.Skin(actor, 1, Tip).Should().BeApproximately(new Vector3(0.2f, 2, 0), 0.001f);
        animators.SetTime(actor, "Nowhere", 0.1f).Should().BeFalse("the setup has no such scope");
        animators.SetPhase(actor, AnimatorDescription.FullBody, 0.5f).Should().BeTrue();
    }

    [Fact]
    public void ShowsToolsTheActorsGraphAsItPlaysOnceTheActorIsMade()
    {
        _builder.Build();
        Entity actor = _builder.Actor(Plays(Slider, "Slider.glb#Slide"));
        AnimatorTable animators = _builder.Animation.Animators;
        animators.GetInstance(actor).Should().BeNull("the actor is made in the next update");

        _builder.Frame(0.1f);

        PoseGraphInstance? instance = animators.GetInstance(actor);
        instance.Should().NotBeNull();
        instance!.Graph.NodeIds.Should().NotBeEmpty();
        string output = "";
        foreach (string id in instance.Graph.NodeIds)
        {
            if (instance.HasRun(id))
            {
                output = id;
            }
        }

        output.Should().NotBeEmpty("a node ran to pose the actor");
        instance.HasRun("Nowhere").Should().BeFalse();
        instance.GetNodeValue("Nowhere").Should().Be(0);
        animators.GetLogic(actor).Should().BeNull("a setup that plays a clip straight has no machines");
    }

    [Fact]
    public void ReadsAnAnimatorsSkinInOneLookUp()
    {
        _builder.Build();
        _builder.Actor(Plays(Slider, "Slider.glb#Slide"));
        Entity actor = _builder.Actor(Plays(Slider, "Slider.glb#Slide"));
        _builder.Frame(0.2f);
        AnimatorTable animators = _builder.Animation.Animators;
        int row = animators.Entities.IndexOf(actor);

        AnimatorSkin skin;
        bool posed = animators.GetSkin(row, out skin);

        posed.Should().BeTrue();
        skin.Joints!.AsSpan(0, skin.JointCount * 2).SequenceEqual(animators.GetPose(actor)).Should().BeTrue();
        skin.Version.Should().Be(animators.GetPoseVersion(actor));
        skin.Bounds.Should().Be(animators.GetBounds(actor));
        skin.Scales.Should().BeNull("nothing it plays scales a joint");
        skin.Morphs.Length.Should().Be(animators.GetMorphWeights(actor).Length);
    }

    [Fact]
    public void CountsTheActorsItAnimatedAndThoseWhosePoseChanged()
    {
        AnimationManager animation = _builder.Build();
        _builder.Actor(Plays(Slider, "Slider.glb#Slide"));
        AnimatorDescription standing = Plays(Slider, "Slider.glb#Stand");
        standing.Speed = 0;
        _builder.Actor(standing);
        _builder.Frame(0.1f);
        AnimationStatistics first = animation.Statistics;

        _builder.Frame(0.1f);

        AnimationStatistics statistics = animation.Statistics;
        first.ActorsMade.Should().Be(2);
        first.FilesRead.Should().Be(1, "both are of one model");
        statistics.ActorsMade.Should().Be(0);
        statistics.FilesRead.Should().Be(0);
        statistics.Animators.Should().Be(2);
        statistics.Animated.Should().Be(2);
        statistics.Posed.Should().Be(1, "the stopped animator's time does not move");
        statistics.UpdateMilliseconds.Should().BeGreaterThan(0);
        statistics.UpdateMilliseconds.Should().BeApproximately(statistics.GatherMilliseconds + statistics.PoseMilliseconds + statistics.FinishMilliseconds, 1e-6);
    }

    [Fact]
    public void HoldsASetupStoppedByItsSpeedUntilWhatItReadsChanges()
    {
        AnimationManager animation = _builder.Build();
        AnimatorDescription stopped = Plays(Slider, "Slider.glb#Slide");
        stopped.Speed = 0;
        Entity actor = _builder.Actor(stopped);
        _builder.Frame(0.1f);

        _builder.Frame(0.1f);

        animation.Statistics.Posed.Should().Be(0, "a stopped animator's time does not move and nothing it plays changed");
        animation.Animators.GetDescription(actor).Plays.Clear();
        _builder.Frame(0.1f);
        animation.Statistics.Posed.Should().Be(1, "stopping what plays changes the pose");
        animation.Posed.ToArray().Should().Equal(actor);
    }

    [Fact]
    public void SkinsEachActorAtItsTime()
    {
        AnimationManager animation = _builder.Build();
        Entity actor = _builder.Actor(Plays(Slider, "Slider.glb#Slide"));

        _builder.Frame(0.25f);

        animation.Animators.GetPose(actor).Length.Should().Be(4, "two joints, each a dual quaternion of two rows");
        animation.Animators.GetScales(actor).ToArray().Should().AllBeEquivalentTo(Vector4.One, "nothing in the rig or the take scales");
        _builder.Skin(actor, 1, Tip).Should().BeApproximately(new Vector3(0.25f, 2, 0), 0.001f);
        _builder.Skin(actor, 0, Vector3.UnitY).Should().BeApproximately(Vector3.UnitY, 1e-5f);
    }

    [Fact]
    public void KeepsItsLastPoseInTheSkeletonsSpaceAndPlacesItsJointsInTheWorld()
    {
        AnimationManager animation = _builder.Build();
        Entity actor = _builder.Actor(Plays(Slider, "Slider.glb#Slide"), AnimationManagerTestsBuilder.At(new Vector3(5, 0, 0), FacingX, 2));

        _builder.Frame(0.5f);

        ReadOnlySpan<JointTransform> pose = animation.Animators.GetModelPose(actor);
        pose[1].Translation.Should().BeApproximately(new Vector3(0.5f, 1, 0), 0.001f);
        animation.Animators.TryGetJoint(actor, "bone", out Vector3 position, out Quaternion _).Should().BeTrue();
        position.Should().BeApproximately(new Vector3(5, 2, -1), 0.002f, "half a metre along X at twice the size, and the actor's X is the world's -Z");
        animation.Animators.TryGetJoint(actor, "tail", out _, out _).Should().BeFalse();
    }

    [Fact]
    public void WrapsALoopingTakesTimeAndHoldsAnotherAtItsEnd()
    {
        _builder.Build();
        Entity looping = _builder.Actor(Plays(Slider, "Slider.glb#Slide"));
        Entity once = _builder.Actor(Plays(Slider, "Slider.glb#Slide Once"));
        _builder.Frame(0.9f);

        _builder.Frame(0.2f);

        _builder.Skin(looping, 1, Tip).Should().BeApproximately(new Vector3(0.1f, 2, 0), 0.001f);
        _builder.Skin(once, 1, Tip).Should().BeApproximately(new Vector3(1, 2, 0), 0.001f);
    }

    [Fact]
    public void PlaysAModelsTakeNamedAfterItsModelOrTheFirstForTheModelAlone()
    {
        _builder.Build();
        Entity standing = _builder.Actor(Plays(Slider, "Slider.glb#Stand"));
        Entity sliding = _builder.Actor(Plays(Slider, Slider));

        _builder.Frame(0.25f);

        _builder.Skin(standing, 1, Tip).Should().BeApproximately(Tip, 1e-4f);
        _builder.Skin(sliding, 1, Tip).Should().BeApproximately(new Vector3(0.25f, 2, 0), 0.001f, "Slide is the rig's first take");
    }

    [Fact]
    public void HoldsTheRestPoseForATakeTheRigLacks()
    {
        _builder.Build();
        Entity actor = _builder.Actor(Plays(Slider, "Slider.glb#Jump"));

        _builder.Frame(0.5f);

        _builder.Skin(actor, 1, Tip).Should().BeApproximately(Tip, 1e-5f);
    }

    [Fact]
    public void WritesScalesBesideTheJointsOfATakeThatScales()
    {
        AnimationManager animation = _builder.Build();
        Entity actor = _builder.Actor(Plays(Slider, "Slider.glb#Grow"));

        _builder.Frame(0.5f);

        animation.Animators.GetScales(actor)[1].X.Should().BeGreaterThan(1);
        Vector3 near = new Vector3(0, 1.1f, 0);
        _builder.Skin(actor, 1, near).Should().BeApproximately(new Vector3(0, 1.15f, 0), 0.001f, "the bone grew by half, so a point a tenth of a metre out stands half as far again");
    }

    [Fact]
    public void WeighsTheModelsMorphsByTheCurvesOfTheTakeItPlays()
    {
        Rig rig = new RigTestsBuilder().WithJoint("root", null, Vector3.Zero).WithMorph("Blink").WithMorph("Smile").WithCurveTake("Smile", "Smile", 1).Build();
        _builder.WithRig("Smiler.glb", rig);
        AnimationManager animation = _builder.Build();
        Entity actor = _builder.Actor(Plays("Smiler.glb", "Smiler.glb#Smile"));

        _builder.Frame(0.25f);

        animation.Animators.GetMorphWeights(actor).ToArray().Should().Equal(new float[] { 0, 0.25f }, static (weight, expected) => MathF.Abs(weight - expected) < 1e-3f);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WeighsTheModelsMorphsByTheCurvesOfTheClipsItsSetupPlays(bool onSkeleton)
    {
        AnimatorDescription description = Plays("Face.glb", "Smile.slclip");
        if (onSkeleton)
        {
            description.Skeleton = AnimationManagerTestsBuilder.BodySkeleton;
        }

        _builder.WithRig("Face.glb", AnimationManagerTestsBuilder.BodyRig(1, "Blink", "Smile")).WithClip("Smile.slclip", static clip => clip.WithFrames(31).WithCurve("Smile", static time => time));
        AnimationManager animation = _builder.Build();
        Entity hero = _builder.Actor(description);

        _builder.Frame(0.25f);

        animation.Animators.GetMorphWeights(hero).ToArray().Should().Equal(new float[] { 0, 0.25f }, static (weight, expected) => MathF.Abs(weight - expected) < 1e-3f);
    }

    [Fact]
    public void LeavesAModelWithoutARigUnposedAndSaysSoOnce()
    {
        AnimationManager animation = _builder.Build();
        Entity crate = _builder.Actor(Plays("Crate.glb", "Crate.glb#Open"));

        _builder.Frame(0.1f);
        _builder.Frame(0.1f);

        animation.Animators.IsPosed(crate).Should().BeFalse();
        animation.Animators.GetPose(crate).Length.Should().Be(0);
        animation.Statistics.Animated.Should().Be(0);
        string told = _builder.Told();
        told.Should().Contain("Crate.glb has no rig");
        told.IndexOf("Crate.glb has no rig", StringComparison.Ordinal).Should().Be(told.LastIndexOf("Crate.glb has no rig", StringComparison.Ordinal), "it is tried again only once a file changes");
    }

    [Fact]
    public void HoldsAnInactiveActorWhichPlaysOnWhereItStoppedWhenActiveAgain()
    {
        AnimationManager animation = _builder.Build();
        Entity hero = _builder.Actor(Plays(Slider, "Slider.glb#Slide"));
        _builder.Frame(0.25f);

        _builder.Entities.SetActive(hero, false);
        _builder.Frame(0.25f);
        animation.Statistics.Animated.Should().Be(0);
        _builder.Entities.SetActive(hero, true);
        _builder.Frame(0.25f);

        _builder.Skin(hero, 1, Tip).Should().BeApproximately(new Vector3(0.5f, 2, 0), 0.001f, "the time it was inactive did not pass for it");
    }

    [Fact]
    public void ReadsARigAgainWhenItsFileChanges()
    {
        _builder.Build();
        Entity actor = _builder.Actor(Plays(Slider, "Slider.glb#Slide"));
        _builder.Frame(0.5f);
        Rig longer = new RigTestsBuilder().WithJoint("root", null, Vector3.Zero).WithJoint("bone", "root", new Vector3(0, 1, 0)).WithTake("Slide", "bone", new Vector3(2, 0, 0)).Build();
        _builder.WithRig(Slider, longer);

        _builder.NotifyChanged(Rig.GetPath(Slider));
        _builder.Frame(0);

        _builder.Skin(actor, 1, Tip).Should().BeApproximately(new Vector3(1, 2, 0), 0.001f, "the new take slides twice as far, and the actor plays on where it was");
    }

    [Fact]
    public void PlaysAClipInTheFullBodyScopeOfAnAnimatorWithoutASetup()
    {
        _builder.WithClip(Wave, Waving);
        AnimationManager animation = _builder.Build();
        Entity hero = _builder.Actor(Plays(Body, Wave));

        _builder.Frame(0.25f);

        JointTransform hand = AnimationManagerTestsBuilder.PlaceIn(Waving, 0.25f, "hand_l");
        _builder.SkinJoint(hero, "hand_l").Should().BeApproximately(hand.Translation, 1e-4f);
        _builder.SkinJoint(hero, "hand_r").Should().BeApproximately(new Vector3(-0.7f, 1.5f, 0), 1e-4f);
        animation.Statistics.Animated.Should().Be(1);
    }

    [Fact]
    public void CrossFadesFromWhatPlayedWhenTheAnimatorPlaysSomethingElse()
    {
        AnimationManager animation = _builder.Build();
        Entity hero = _builder.Actor(Plays(Slider, "Slider.glb#Slide Once"));
        _builder.Frame(1);

        animation.Animators.GetDescription(hero).Plays[AnimatorDescription.FullBody] = "Slider.glb#Stand";
        _builder.Frame(0.1f);
        Vector3 halfway = _builder.Skin(hero, 1, Tip);
        _builder.Frame(0.1f);

        halfway.Should().BeApproximately(new Vector3(0.5f, 2, 0), 0.001f, "half the fade has passed");
        _builder.Skin(hero, 1, Tip).Should().BeApproximately(Tip, 1e-4f);
    }

    [Fact]
    public void FadesAScopeToRestWhenNothingPlaysInIt()
    {
        AnimationManager animation = _builder.Build();
        Entity hero = _builder.Actor(Plays(Slider, "Slider.glb#Slide Once"));
        _builder.Frame(1);

        animation.Animators.GetDescription(hero).Plays.Clear();
        _builder.Frame(0.1f);
        Vector3 halfway = _builder.Skin(hero, 1, Tip);
        _builder.Frame(0.1f);

        halfway.Should().BeApproximately(new Vector3(0.5f, 2, 0), 0.001f);
        _builder.Skin(hero, 1, Tip).Should().BeApproximately(Tip, 1e-4f);
    }

    [Fact]
    public void ForgetsAnActorOnceItsAnimatorIsTakenOff()
    {
        AnimationManager animation = _builder.Build();
        Entity hero = _builder.Actor(Plays(Slider, "Slider.glb#Slide Once"));
        _builder.Frame(0.1f);

        animation.Animators.Remove(hero).Should().BeTrue();
        _builder.Frame(0.1f);

        animation.Animators.Has(hero).Should().BeFalse();
        animation.Statistics.Animators.Should().Be(0);
    }

    [Fact]
    public void ForgetsADestroyedActor()
    {
        AnimationManager animation = _builder.Build();
        Entity hero = _builder.Actor(Plays(Slider, "Slider.glb#Slide Once"));
        _builder.Frame(0.1f);

        _builder.Entities.Destroy(hero);
        animation.RemoveDestroyed(_builder.Entities.Destroyed);
        _builder.Frame(0.1f);

        animation.Animators.Has(hero).Should().BeFalse();
    }

    [Fact]
    public void DrivesABlendSpaceByTheActorsParameters()
    {
        WithLocomotion(RootMotionMode.Mover);
        AnimationManager animation = _builder.Build();
        AnimatorDescription description = Plays(Body, Move);
        description.MeasureMotion = false;
        Entity hero = _builder.Actor(description);
        animation.Animators.SetParameter(hero, "Speed", 4);

        _builder.Frame(0.2f);

        JointTransform hand = AnimationManagerTestsBuilder.PlaceIn(Running(RootMotionMode.Mover), 0.2f, "hand_r");
        _builder.SkinJoint(hero, "hand_r").Should().BeApproximately(hand.Translation, 1e-4f, "at the run's own speed only the run plays, 0.2 s into its half-second loop");
        animation.Animators.GetParameter(hero, "Speed").Should().Be(4);
    }

    [Fact]
    public void MeasuresTheSpeedAndDirectionTheActorMovesAt()
    {
        _builder.WithClip(Wave, Waving);
        AnimationManager animation = _builder.Build();
        Entity hero = _builder.Actor(Plays(Body, Wave), AnimationManagerTestsBuilder.At(Vector3.Zero, FacingX));

        for (int frame = 0; frame < 40; frame++)
        {
            Transform place = _builder.Transforms.GetLocal(hero);
            place.Position += new Vector3(0, 0, -0.1f);
            _builder.Transforms.SetLocal(hero, place);
            _builder.Frame(0.05f);
        }

        animation.Animators.GetParameter(hero, AnimatorDescription.SpeedParameter).Should().BeApproximately(2, 1e-3f);
        animation.Animators.GetParameter(hero, AnimatorDescription.DirectionParameter).Should().BeApproximately(90, 0.01f, "facing +X, the actor's left is -Z");
    }

    [Fact]
    public void MovesTheActorByTheRootMotionOfWhatItPlays()
    {
        _builder.WithClip(Walk, Walking(RootMotionMode.Animation));
        AnimationManager animation = _builder.Build();
        Entity hero = _builder.Actor(Plays(Body, Walk), AnimationManagerTestsBuilder.At(new Vector3(1, 0, 0), FacingX, 2));

        _builder.Frame(0.5f);

        _builder.Transforms.GetWorldPosition(hero).Should().BeApproximately(new Vector3(2.5f, 0, 0), 0.002f, "the walk goes 0.75 m forward in its half second, twice that at twice the size, and forward is +X");
        _builder.Transforms.GetWorldRotation(hero).Should().BeApproximately(FacingX, 1e-4f);
    }

    [Fact]
    public void HandsTheRootMotionToTheActorsMoverInPlaceOfMovingItsTransform()
    {
        _builder.WithClip(Walk, static clip => clip.WithFrames(31).WithRootWalk(0, MathF.PI / 2).WithOptions(Options(RootMotionMode.Animation)));
        AnimationManager animation = _builder.Build();
        Entity hero = _builder.Actor(Plays(Body, Walk), AnimationManagerTestsBuilder.At(new Vector3(1, 0, 0), Quaternion.Identity));
        MoverDescription mover = MoverDescription.Of(1.4f);
        mover.UsesRootMotion = true;
        _builder.Navigation.Movers.Add(hero, mover);

        _builder.Frame(0.5f);
        _builder.Transforms.GetWorldRotation(hero).Should().BeApproximately(Quaternion.Identity, 1e-5f);
        _builder.Navigation.Update(0.5f);

        _builder.Transforms.GetWorldPosition(hero).Should().BeApproximately(new Vector3(1, 0, 0), 1e-4f);
        // The clip turns a quarter turn a second, and a standing mover turns as it says.
        Quaternion turned = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 4);
        _builder.Transforms.GetWorldRotation(hero).Should().BeApproximately(turned, 0.002f);
    }

    [Fact]
    public void ListsThePassedEventsInTheOrderThatTheyWerePassed()
    {
        _builder.WithClip(Walk, Walking(RootMotionMode.Mover));
        AnimationManager animation = _builder.Build();
        Entity slow = _builder.Actor(Plays(Body, Walk));
        AnimatorDescription quick = Plays(Body, Walk);
        quick.Speed = 2;
        Entity fast = _builder.Actor(quick);

        _builder.Frame(0.2f);

        animation.Events.ToArray().Should().Equal(new AnimationEvent(fast, "Step", "Test", 0.05f), new AnimationEvent(slow, "Step", "Test", 0.1f));
        _builder.Frame(0.2f);
        animation.Events.Length.Should().Be(0);
    }

    [Fact]
    public void HangsOnItsCarrierOnceTheCarrierIsAnimated()
    {
        _builder.WithClip(Wave, Waving);
        AnimationManager animation = _builder.Build();
        Entity hero = _builder.Place(new Vector3(5, 0, 0));
        Entity lantern = _builder.Place(Vector3.Zero);
        animation.Sockets.Add(lantern, hero, "hand_l", Vector3.Zero, Quaternion.Identity);
        _builder.Frame(0.25f);
        _builder.Transforms.GetWorldPosition(lantern).Should().Be(Vector3.Zero, "nothing is posed to hang it on");

        animation.Animators.Add(hero, Plays(Body, Wave));
        _builder.Frame(0.25f);

        _builder.Transforms.GetWorldPosition(lantern).X.Should().BeGreaterThan(4, "the lantern hangs on the hero once it is animated");
    }

    [Fact]
    public void PlacesWhatHangsOnASocketAtItsJoint()
    {
        _builder.WithClip(Wave, Waving);
        AnimationManager animation = _builder.Build();
        Transform placed = AnimationManagerTestsBuilder.At(new Vector3(5, 0, 0), FacingX);
        Entity hero = _builder.Actor(Plays(Body, Wave), placed);
        Entity lantern = _builder.Place(Vector3.Zero);
        animation.Sockets.Add(lantern, hero, "hand_l", new Vector3(0, 0.1f, 0), Quaternion.Identity);
        Entity sword = _builder.Entities.Create();
        _builder.Transforms.Add(sword, Transform.Identity, hero);
        animation.Sockets.Add(sword, Entity.None, "hand_r", Vector3.Zero, Quaternion.Identity);

        _builder.Frame(0.25f);

        JointTransform hand = AnimationManagerTestsBuilder.PlaceIn(Waving, 0.25f, "hand_l");
        Quaternion turned = FacingX * hand.Rotation;
        Vector3 handPlace = Vector3.Transform(hand.Translation, FacingX);
        Vector3 above = Vector3.Transform(new Vector3(0, 0.1f, 0), turned);
        _builder.Transforms.GetWorldPosition(lantern).Should().BeApproximately(placed.Position + handPlace + above, 1e-4f);
        _builder.Transforms.GetWorldRotation(lantern).Should().BeApproximately(turned, 1e-4f);
        _builder.Transforms.GetWorldPosition(sword).Should().BeApproximately(new Vector3(5, 1.5f, 0.7f), 1e-4f, "the parent carries a socket that names no carrier");
        _builder.Transforms.GetCarrier(sword).Should().Be(sword, "a hand moves it, and not all of the hero");
    }

    [Fact]
    public void BoundsEachActorsPosedSkin()
    {
        Rig unmeasured = new RigTestsBuilder().WithJoint("root", null, Vector3.Zero).Build();
        _builder.WithRig("Unmeasured.glb", unmeasured);
        AnimationManager animation = _builder.Build();
        Entity animated = _builder.Actor(Plays(Slider, "Slider.glb#Slide Once"));
        Entity bare = _builder.Actor(Plays("Unmeasured.glb", "Unmeasured.glb"));

        _builder.Frame(0.25f);

        Bounds bounds = animation.Animators.GetBounds(animated);
        bounds.Min.Should().BeApproximately(new Vector3(-0.25f, 0.5f, -0.5f), 0.002f);
        bounds.Max.Should().BeApproximately(new Vector3(0.75f, 1.5f, 0.5f), 0.002f);
        animation.Animators.GetBounds(bare).IsEmpty.Should().BeTrue("its rig's reach was never measured, so it is never culled");
    }

    [Fact]
    public void ReadsAClipAgainWhenItsFileChanges()
    {
        _builder.WithClip(Wave, Waving);
        _builder.Build();
        Entity hero = _builder.Actor(Plays(Body, Wave));
        _builder.Frame(0.25f);

        _builder.WithClip(Wave, static clip => clip.WithFrames(31));
        _builder.NotifyChanged(Wave + AnimationLibrary.BuiltClipSuffix);
        _builder.Frame(0.25f);

        _builder.SkinJoint(hero, "hand_l").Should().BeApproximately(LeftHand, 1e-4f, "the new clip holds the arm still");
    }

    [Fact]
    public void HoldsEveryAnimatorThroughAFrameOfNoTime()
    {
        _builder.WithClip(Walk, Walking(RootMotionMode.Animation));
        AnimationManager animation = _builder.Build();
        Entity hero = _builder.Actor(Plays(Body, Walk));
        _builder.Frame(0.05f);
        Vector3 hand = _builder.SkinJoint(hero, "hand_l");
        Vector3 before = _builder.Transforms.GetWorldPosition(hero);

        _builder.Frame(0);

        _builder.SkinJoint(hero, "hand_l").Should().Be(hand);
        _builder.Transforms.GetWorldPosition(hero).Should().Be(before);
        animation.Events.Length.Should().Be(0);
        animation.Posed.Length.Should().Be(0);
    }

    [Fact]
    public void LaysTheSetupsScopesOverEachOtherOnItsSkeleton()
    {
        Func<ClipCompressorTestsBuilder, ClipCompressorTestsBuilder> travelling = static clip => clip.WithFrames(31).WithRootTravel(new Vector3(0, 0, 1.5f)).WithSwing("arm_l", Vector3.UnitZ, 1, 1);
        Func<ClipCompressorTestsBuilder, ClipCompressorTestsBuilder> waving = static clip => clip.WithFrames(31).WithSwing("arm_r", Vector3.UnitZ, 1, 1);
        _builder.WithClip(Walk, travelling).WithClip(Wave, waving).WithFile("Body.slanim", AnimationManagerTestsBuilder.LayeredSetupJson());
        _builder.Build();
        AnimatorDescription description = new AnimatorDescription();
        description.Model = Body;
        description.Setup = "Body.slanim";
        description.Plays[AnimatorDescription.FullBody] = Walk;
        description.Plays["UpperBody"] = Wave;
        Entity hero = _builder.Actor(description);

        _builder.Frame(0.25f);

        Vector3 forward = new Vector3(0, 0, 0.375f);
        JointTransform waved = AnimationManagerTestsBuilder.PlaceIn(waving, 0.25f, "hand_r");
        _builder.SkinJoint(hero, "hand_r").Should().BeApproximately(waved.Translation + forward, 0.002f, "the upper body waves");
        _builder.SkinJoint(hero, "hand_l").Should().BeApproximately(LeftHand + forward, 0.002f, "the walk's swinging arm is under the upper body, but its root carries everything");
    }

    [Fact]
    public void FitsTheSkeletonToTheProportionsOfTheModelsRig()
    {
        _builder.WithRig("Tall.glb", AnimationManagerTestsBuilder.BodyRig(1.2f));
        _builder.Build();
        AnimatorDescription description = new AnimatorDescription();
        description.Model = "Tall.glb";
        description.Skeleton = AnimationManagerTestsBuilder.BodySkeleton;
        Entity hero = _builder.Actor(description);

        _builder.Frame(0.1f);

        Vector3 hand = new Vector3(0.7f, 1.7f, 0);
        _builder.Skin(hero, 4, hand).Should().BeApproximately(hand, 1e-4f, "at rest the skin keeps the model as it was bound");
    }

    [Fact]
    public void PosesAModelOnTheSkeletonItsRigNamesWhenItsAnimatorAndSetupNameNone()
    {
        Rig named = AnimationManagerTestsBuilder.BodyRig().WithSkeleton(AnimationManagerTestsBuilder.BodySkeleton);
        _builder.WithRig("Named.glb", named).WithFile("Layered.slanim", AnimationManagerTestsBuilder.LayeredSetupJson(""));
        AnimationManager animation = _builder.Build();
        AnimatorDescription description = new AnimatorDescription();
        description.Model = "Named.glb";
        description.Setup = "Layered.slanim";
        Entity hero = _builder.Actor(description);

        _builder.Frame(0.1f);

        animation.Animators.IsPosed(hero).Should().BeTrue("the setup's UpperBody mask is the named skeleton's, which the model's own joints lack");
    }

    [Fact]
    public void LeavesOutAnActorWhoseSetupCannotBeFound()
    {
        _builder.WithClip(Wave, Waving);
        AnimationManager animation = _builder.Build();
        AnimatorDescription description = Plays(Body, Wave);
        description.Setup = "Missing.slanim";
        Entity hero = _builder.Actor(description);

        _builder.Frame(0.1f);
        _builder.Frame(0.1f);

        animation.Animators.IsPosed(hero).Should().BeFalse();
        animation.Statistics.Animated.Should().Be(0);
    }

    [Fact]
    public void PosesTheSameOnOneThreadAndOnMany()
    {
        float[] posed = PoseCrowd(0);
        float[] threaded = PoseCrowd(3);

        threaded.Should().Equal(posed);
    }

    [Fact]
    public void StepsMachinesTheSameOnOneThreadAndOnMany()
    {
        float[] stepped = StepCrowd(0);
        float[] threaded = StepCrowd(3);

        threaded.Should().Equal(stepped);
    }

    [Fact]
    public void AnActorNothingDrawsPlaysOnButIsPosedEveryEighthFrameUntilItIsDrawn()
    {
        _builder.WithClip(Walk, Walking(RootMotionMode.Animation));
        AnimationManager animation = _builder.Build();
        Entity seen = _builder.Actor(Plays(Body, Walk));
        Entity unseen = _builder.Actor(Plays(Body, Walk));
        _builder.Frame(0.01f);
        animation.Animators.SetDrawn(unseen, false);
        int before = animation.Animators.GetPoseVersion(unseen);
        int steps = 0;
        for (int frame = 0; frame < 16; frame++)
        {
            _builder.Frame(0.01f);
            foreach (AnimationEvent passed in animation.Events)
            {
                steps += passed.Actor == unseen ? 1 : 0;
            }
        }

        int posed = animation.Animators.GetPoseVersion(unseen) - before;
        animation.Animators.SetDrawn(unseen, true);
        _builder.Frame(0.01f);

        posed.Should().Be(2);
        steps.Should().Be(1, "the step 0.1 s into the walk is told all the same");
        _builder.Skin(unseen, 4, LeftHand).Should().BeApproximately(_builder.Skin(seen, 4, LeftHand), 1e-5f, "it played on by the same time");
        _builder.Transforms.GetWorldPosition(unseen).Z.Should().Be(_builder.Transforms.GetWorldPosition(seen).Z);
    }

    private static AnimatorDescription Plays(string model, string path)
    {
        return AnimationManagerTestsBuilder.Plays(model, path);
    }

    private static ClipOptions Options(RootMotionMode mode)
    {
        ClipOptions options = new ClipOptions();
        options.RootMotion = mode;
        return options;
    }

    /// <summary>A second's walk forward at 1.5 m/s swinging the left arm, a step 0.1 s in.</summary>
    private static Func<ClipCompressorTestsBuilder, ClipCompressorTestsBuilder> Walking(RootMotionMode mode)
    {
        ClipOptions options = Options(mode);
        options.Events = new ClipEvent[] { new ClipEvent("Step", 0.1f) };
        return clip => clip.WithFrames(31).WithRootTravel(new Vector3(0, 0, 1.5f)).WithSwing("arm_l", Vector3.UnitZ, 1, 1).WithOptions(options);
    }

    /// <summary>Half a second's run forward at 4 m/s swinging the right arm once.</summary>
    private static Func<ClipCompressorTestsBuilder, ClipCompressorTestsBuilder> Running(RootMotionMode mode)
    {
        ClipOptions options = Options(mode);
        return clip => clip.WithFrames(16).WithRootTravel(new Vector3(0, 0, 4)).WithSwing("arm_r", Vector3.UnitZ, 1, 2).WithOptions(options);
    }

    private const string MoveSpace = """
        { "axes": [{ "name": "Speed", "measure": "speed" }], "examples": [{ "clip": "Walk.slclip" }, { "clip": "Run.slclip" }] }
        """;

    /// <summary>The walk, the run and a blend space between them by speed.</summary>
    private void WithLocomotion(RootMotionMode mode)
    {
        _builder.WithClip(Walk, Walking(mode)).WithClip(Run, Running(mode)).WithFile(Move, MoveSpace);
    }

    /// <summary>Forty walkers on the blend space at their own speeds, half measuring their motion: their events, skins and places over three frames.</summary>
    private static float[] PoseCrowd(int workers)
    {
        using AnimationManagerTestsBuilder builder = new AnimationManagerTestsBuilder();
        builder.WithWorkers(workers);
        builder.WithClip(Walk, Walking(RootMotionMode.Animation)).WithClip(Run, Running(RootMotionMode.Animation)).WithFile(Move, MoveSpace);
        AnimationManager animation = builder.Build();
        List<Entity> actors = new List<Entity>();
        for (int index = 0; index < 40; index++)
        {
            AnimatorDescription description = Plays(Body, Move);
            description.Speed = 0.5f + (index * 0.05f);
            description.MeasureMotion = index % 2 == 0;
            Entity actor = builder.Actor(description, AnimationManagerTestsBuilder.At(new Vector3(index, 0, 0), Quaternion.Identity));
            animation.Animators.SetParameter(actor, "Speed", 1 + (index % 7 * 0.5f));
            actors.Add(actor);
        }

        List<float> results = new List<float>();
        for (int frame = 0; frame < 3; frame++)
        {
            builder.Frame(0.1f);
            foreach (AnimationEvent passed in animation.Events)
            {
                results.Add(passed.Actor.Index);
                results.Add(passed.Delay);
            }
        }

        foreach (Entity actor in actors)
        {
            foreach (Vector4 joint in animation.Animators.GetPose(actor))
            {
                results.AddRange(new float[] { joint.X, joint.Y, joint.Z, joint.W });
            }

            Vector3 position = builder.Transforms.GetWorldPosition(actor);
            results.AddRange(new float[] { position.X, position.Z });
        }

        return results.ToArray();
    }

    /// <summary>Forty actors whose machines go from a wave to a walk to a run as their speeds pass, each clip first played on a frame of the crowd's: their skins.</summary>
    private static float[] StepCrowd(int workers)
    {
        const string machines = """
            , "parameters": { "Speed": { "default": 0 }, "Pace": { "default": 0, "binding": { "from": "Crowd.Pace" } } },
              "machines": { "Body": { "scope": "FullBody", "entry": "Idle",
                "states": { "Idle": { "plays": "Wave.slclip" }, "Walk": { "plays": "Walk.slclip" }, "Run": { "plays": "Run.slclip" } },
                "transitions": [
                  { "from": "Idle", "to": "Walk", "blend": 0.1, "conditions": [ { "type": "parameter", "parameter": "Speed", "compare": "greater", "value": 1 } ] },
                  { "from": "Walk", "to": "Run", "blend": 0.1, "conditions": [ { "type": "parameter", "parameter": "Pace", "compare": "greater", "value": 20 } ] } ] } }
            """;
        using AnimationManagerTestsBuilder builder = new AnimationManagerTestsBuilder();
        builder.WithWorkers(workers).WithFile("Crowd.slanim", AnimationManagerTestsBuilder.LayeredSetupJson(extra: machines));
        builder.WithClip(Wave, Waving).WithClip(Walk, Walking(RootMotionMode.Animation)).WithClip(Run, Running(RootMotionMode.Animation));
        AnimationManager animation = builder.Build();
        animation.Bindings.Add("Crowd.Pace", static entity => entity.Index);
        List<Entity> actors = new List<Entity>();
        for (int index = 0; index < 40; index++)
        {
            AnimatorDescription description = new AnimatorDescription();
            description.Model = Body;
            description.Setup = "Crowd.slanim";
            actors.Add(builder.Actor(description, AnimationManagerTestsBuilder.At(new Vector3(index, 0, 0), Quaternion.Identity)));
        }

        for (int frame = 0; frame < 6; frame++)
        {
            foreach (Entity actor in actors)
            {
                animation.Animators.SetParameter(actor, "Speed", frame * (actor.Index % 3));
            }

            builder.Frame(0.05f);
        }

        List<float> results = new List<float>();
        int running = 0;
        foreach (Entity actor in actors)
        {
            running += animation.Animators.GetState(actor, "Body") == "Run" ? 1 : 0;
            foreach (Vector4 joint in animation.Animators.GetPose(actor))
            {
                results.AddRange(new float[] { joint.X, joint.Y, joint.Z, joint.W });
            }
        }

        running.Should().BeInRange(5, 35, "some of the crowd ran and some did not");
        return results.ToArray();
    }

    [Fact]
    public void ASaveKeepsWhatTheGameChangedOfAnAnimator()
    {
        AnimationManager animation = _builder.Build();
        Entity hero = _builder.Actor(Plays(Slider, "Slider.glb#Slide"), null, 1);
        AnimatorDescription description = animation.Animators.GetDescription(hero);
        description.Plays[AnimatorDescription.FullBody] = "Slider.glb#Stand";
        description.Speed = 0.5f;
        description.Motions.Add("Motions/Drunk.slmotions");
        _builder.Frame(0.1f);
        byte[] save = _builder.Save();
        description.Plays[AnimatorDescription.FullBody] = "Slider.glb#Slide";
        description.Speed = 1;
        description.Motions.Clear();

        _builder.Load(save);

        description.Plays[AnimatorDescription.FullBody].Should().Be("Slider.glb#Stand", "the frame after the load would play the scene's again");
        description.Speed.Should().Be(0.5f);
        description.Motions.Should().Equal("Motions/Drunk.slmotions");
    }

    [Fact]
    public void AnAnimatorCarriesWhatHangsOnIt()
    {
        _builder.Build();
        Entity actor = _builder.Actor(Plays(Slider, "Slider.glb#Slide"));
        Entity before = _builder.Transforms.GetCarrier(actor);

        _builder.Animation.Animators.Remove(actor);

        before.Should().Be(actor);
        _builder.Transforms.GetCarrier(actor).Should().Be(Entity.None);
    }
}
