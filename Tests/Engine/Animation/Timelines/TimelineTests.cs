using System.Numerics;

using FlickerVoid.Engine.Animation.Animators;
using FlickerVoid.Engine.Animation.Frames;
using FlickerVoid.Engine.Animation.Graphs;
using FlickerVoid.Engine.Animation.Graphs.Nodes;
using FlickerVoid.Engine.Animation.Playables;
using FlickerVoid.Engine.Animation.Procedural;
using FlickerVoid.Engine.Animation.Skeletons;
using FlickerVoid.Engine.Animation.Tests.Frames;
using FlickerVoid.Engine.Animation.Timelines;
using FlickerVoid.Engine.Gameplay.Tags;
using FlickerVoid.Engine.Runtime.Components;

using static FlickerVoid.Engine.Animation.Tests.Timelines.TimelineTestsBuilder;

using CompiledTimeline = FlickerVoid.Engine.Animation.Timelines.Timeline;

namespace FlickerVoid.Engine.Animation.Tests.Timelines;

public sealed class TimelineTests : IDisposable
{
    private const float Frame = 1 / 30f;

    private readonly TimelineTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void WritesAClipsStartAndLengthButNotItsEnd()
    {
        PoseGraphFile setup = new();
        TimelineFile timeline = new();
        TimelineLane lane = new() { Kind = TimelineLaneKind.Warp, Binding = "Actor" };
        lane.Clips.Add(new WarpClip { Start = 0.7f, Length = 0.6f });
        timeline.Lanes.Add(lane);
        setup.Timelines["Use.Door"] = timeline;

        string json = System.Text.Json.JsonSerializer.Serialize(setup, FlickerVoid.Engine.Animation.Serialization.AnimationJsonContext.Default.PoseGraphFile);

        json.Should().Contain("\"start\":0.7").And.Contain("\"length\":0.6").And.NotContain("\"end\"");
    }

    [Fact]
    public void PlaysItsLanesClipsIntoTheScopeInTurn()
    {
        Build(UseDoor());
        _builder.Start();

        _builder.Play(Frame);
        bool reaching = _builder.IsPlaying(_builder.Hero, "Reach.fvclip");
        _builder.Play(Frame, 15);

        reaching.Should().BeTrue();
        _builder.IsPlaying(_builder.Hero, "Open.fvclip").Should().BeTrue();
    }

    [Fact]
    public void GivesTheScopeBackToTheAnimatorAtItsEnd()
    {
        Build(UseDoor());
        _builder.Start();

        _builder.Play(Frame, 50);

        _builder.IsPlaying(_builder.Hero, "Idle.fvclip").Should().BeTrue();
        _builder.System.FindTimeline(_builder.Hero).Should().BeNull();
        _builder.Ended.Should().ContainSingle().Which.Should().Be(new TimelineEndedEvent(_builder.Hero, Name, false));
    }

    [Fact]
    public void TakesTheScopeFromTheMachineWhichRunsOnAndPlaysItsStateAgainAtTheEnd()
    {
        _builder.WithMachine();
        Build(UseDoor());
        _builder.Start();

        _builder.Play(Frame, 3);
        bool reaching = _builder.IsPlaying(_builder.Hero, "Reach.fvclip");
        string state = _builder.System.FindLogic(_builder.Hero)!.GetState("Locomotion");
        _builder.Play(Frame, 50);

        reaching.Should().BeTrue();
        state.Should().Be("Idle");
        _builder.IsPlaying(_builder.Hero, "Idle.fvclip").Should().BeTrue();
    }

    [Fact]
    public void HoldsItsLastPoseUntilItIsStopped()
    {
        TimelineFile timeline = UseDoor();
        timeline.AtEnd = TimelineEnd.Hold;
        Build(timeline);
        _builder.Start();

        _builder.Play(Frame, 60);
        bool holding = _builder.System.FindTimeline(_builder.Hero)!.IsHolding;
        bool opening = _builder.IsPlaying(_builder.Hero, "Open.fvclip");
        _builder.System.StopTimeline(_builder.Hero);
        _builder.Play(Frame);

        holding.Should().BeTrue();
        opening.Should().BeTrue();
        _builder.IsPlaying(_builder.Hero, "Idle.fvclip").Should().BeTrue();
        _builder.Ended.Should().ContainSingle().Which.Cut.Should().BeTrue();
    }

    [Fact]
    public void PlaysSeveralCharactersInStep()
    {
        Build(Timeline(PlayLane("Actor", Plays("Open.fvclip", 0, 1)), PlayLane("Innkeeper", Plays("Swing.fvclip", 0, 1))));
        _builder.Start();

        _builder.Play(Frame, 10);

        _builder.IsPlaying(_builder.Innkeeper, "Swing.fvclip").Should().BeTrue();
        float hero = _builder.HeroInstance.GetPlayState("FullBody").Time;
        float innkeeper = _builder.InnkeeperInstance.GetPlayState("FullBody").Time;
        innkeeper.Should().Be(hero);
        hero.Should().BeGreaterThan(0.2f);
    }

    [Fact]
    public void SendsItsEventsOnTheLanesEntityOnce()
    {
        Build(Timeline(EventLane("Door", new TimelineEvent { Name = "Door.Opened", Time = 0.5f }), PlayLane("Actor", Plays("Open.fvclip", 0, 1))));
        _builder.Start();

        _builder.Play(Frame, 40);

        _builder.Events.Where(static passed => passed.Name == "Door.Opened").Should().ContainSingle()
            .Which.Should().Match<AnimationEvent>(passed => passed.Character == _builder.Door && passed.Clip == Name);
    }

    [Fact]
    public void AppliesItsEventsEffectsForThePlayerOnTheLanesEntity()
    {
        TimelineEvent pushed = new() { Name = "Interact.Use", Time = 0.3f };
        pushed.Effects.Add(new CountEffect { Fact = new Tag("Door.Pushed") });
        Build(Timeline(EventLane("Door", pushed), PlayLane("Actor", Plays("Open.fvclip", 0, 1))));
        _builder.Start();

        _builder.Play(Frame, 40);

        _builder.Facts.GetFact(new Tag("Door.Pushed")).Should().Be(1);
    }

    [Fact]
    public void CanBeCutUntilItsEventPasses()
    {
        TimelineFile timeline = UseDoor();
        timeline.CutUntil = "Interact.Use";
        timeline.Lanes.Add(EventLane("Actor", new TimelineEvent { Name = "Interact.Use", Time = 0.6f }));
        Build(timeline);
        _builder.Start();
        _builder.Play(Frame, 6);

        bool early = _builder.System.CutTimeline(_builder.Hero);
        _builder.Play(Frame);
        bool idle = _builder.IsPlaying(_builder.Hero, "Idle.fvclip");
        _builder.Start();
        _builder.Play(Frame, 25);
        bool late = _builder.System.CutTimeline(_builder.Hero);

        early.Should().BeTrue();
        idle.Should().BeTrue();
        late.Should().BeFalse();
        _builder.System.FindTimeline(_builder.Hero).Should().NotBeNull();
    }

    [Fact]
    public void CannotBeCutWhenItSaysSoButCanBeStopped()
    {
        TimelineFile timeline = UseDoor();
        timeline.CanBeCut = false;
        Build(timeline);
        _builder.Start();
        _builder.Play(Frame, 3);

        bool cut = _builder.System.CutTimeline(_builder.Hero);
        _builder.System.StopTimeline(_builder.Hero);
        _builder.Play(Frame);

        cut.Should().BeFalse();
        _builder.System.FindTimeline(_builder.Hero).Should().BeNull();
        _builder.IsPlaying(_builder.Hero, "Idle.fvclip").Should().BeTrue();
    }

    [Fact]
    public void OpensAWarpWindowOnThePlaceOfAnEntityNestedUnderABinding()
    {
        WarpClip warp = new() { Start = 0, Length = 1, Target = new TimelinePlace { Binding = "Door", Place = "Handle" } };
        Build(Timeline(Lane("Actor", TimelineLaneKind.Warp, warp)));
        _builder.Start();

        _builder.Play(Frame, 3);

        OpenWarp open = _builder.HeroInstance.Warps.Should().ContainSingle().Subject;
        open.Joint.Should().BeEmpty();
        open.Remaining.Should().BeApproximately(0.9f, 1e-3f);
        _builder.HeroInstance.Inputs.TryGetTarget(open.Target, out RigTarget target).Should().BeTrue();
        target.Position.Should().BeApproximately(new Vector3(1, 1, 0.5f), 1e-4f);
    }

    [Fact]
    public void LooksAtAJointOfAnotherCharacterAsMuchAsItHasBlendedIn()
    {
        LookClip look = new() { Start = 0, Length = 1, BlendIn = 0.2f, Curve = FadeCurve.Linear, Target = new TimelinePlace { Binding = "Innkeeper", Place = "spine" } };
        Build(Timeline(Lane("Actor", TimelineLaneKind.Look, look)));
        _builder.Start();

        _builder.Play(0.05f, 2);

        _builder.HeroInstance.Inputs.TryGetTarget(AnimationTargets.Look, out RigTarget target).Should().BeTrue();
        target.Weight.Should().BeApproximately(0.5f, 1e-4f);
        target.Position.Should().BeApproximately(new Vector3(0, 1.3f, 2), 1e-4f);
    }

    [Fact]
    public void HoldsItsMotionTagOnThePlayerWhileItPlays()
    {
        TimelineFile timeline = UseDoor();
        timeline.Motion = new Tag("Use.Door");
        Build(timeline);
        _builder.Start();

        _builder.Play(Frame, 3);
        bool held = _builder.HeroInstance.HasTag(new Tag("Use.Door"));
        _builder.Play(Frame, 50);

        held.Should().BeTrue();
        _builder.HeroInstance.HasTag(new Tag("Use.Door")).Should().BeFalse();
    }

    [Fact]
    public void HangsAnItemOnAJointWhileTheClipLastsAndLeavesItThere()
    {
        AttachClip attach = new() { Start = 0, Length = 0.5f, Item = "Key", Socket = "hand_l" };
        Build(Timeline(Lane("Actor", TimelineLaneKind.Attach, attach), PlayLane("Actor", Plays("Open.fvclip", 0, 1))));
        _builder.Start();

        _builder.Play(Frame, 3);
        Vector3 held = _builder.World.Get<Transform>(_builder.Key).Position;
        _builder.System.TryGetPose(_builder.Hero, out Skeleton? skeleton, out ReadOnlySpan<JointTransform> pose);
        Vector3 hand = pose[skeleton!.Find("hand_l")].Translation;
        _builder.Play(Frame, 20);
        Vector3 left = _builder.World.Get<Transform>(_builder.Key).Position;
        _builder.Play(Frame, 5);

        held.Should().BeApproximately(hand, 1e-4f);
        _builder.World.Get<Transform>(_builder.Key).Position.Should().Be(left);
    }

    [Fact]
    public void PlaysItsSoundsOnTheLanesEntityOnce()
    {
        SoundClip creak = new() { Start = 0.2f, Length = 0.1f, Sound = "Sounds/Creak.fvsound" };
        Build(Timeline(Lane("Door", TimelineLaneKind.Sound, creak)));
        _builder.Start();

        _builder.Play(Frame, 20);

        _builder.Sounds.Should().ContainSingle().Which.Should().Match<AnimationSound>(sound => sound.Entity == _builder.Door && sound.Sound == "Sounds/Creak.fvsound");
    }

    [Fact]
    public void PlaysOnFromASaveWhereItLeftOff()
    {
        Build(UseDoor());
        _builder.Start();
        _builder.Play(Frame, 22);
        SavedAnimation saved = _builder.ThroughSave(_builder.System.Save(_builder.Hero)!);
        _builder.System.StopTimeline(_builder.Hero);
        _builder.Play(Frame);

        _builder.System.Restore(_builder.Hero, saved);
        _builder.Play(Frame);

        saved.Timeline!.Timeline.Should().Be(Name);
        TimelinePlay play = _builder.System.FindTimeline(_builder.Hero)!;
        play.Time.Should().BeApproximately(saved.Timeline.Time + Frame, 1e-4f);
        _builder.IsPlaying(_builder.Hero, "Open.fvclip").Should().BeTrue();
        float time = _builder.HeroInstance.GetPlayState("FullBody").Time;
        time.Should().BeApproximately(saved.Scopes["FullBody"].Time + Frame, 1e-4f);
    }

    [Fact]
    public void RefusesATimelineWithoutAPlayer()
    {
        TimelineFile timeline = new() { Bindings = { new TimelineBinding { Name = "Door", Source = TimelineBindingSource.Target } } };

        Action compile = () => CompiledTimeline.Compile("Bad", timeline, ["FullBody"], []);

        compile.Should().Throw<InvalidDataException>().WithMessage("*no player binding*");
    }

    [Fact]
    public void RefusesALaneBoundToANameItHasNot()
    {
        TimelineFile timeline = TimelineTestsBuilder.Timeline(PlayLane("Chair", Plays("Open.fvclip", 0, 1)));

        Action compile = () => CompiledTimeline.Compile("Bad", timeline, ["FullBody"], []);

        compile.Should().Throw<InvalidDataException>().WithMessage("*Chair*");
    }

    [Fact]
    public void RefusesAPlayersScopeTheSetupHasNot()
    {
        TimelineLane lane = PlayLane("Actor", Plays("Open.fvclip", 0, 1));
        lane.Scope = "Face";
        TimelineFile timeline = TimelineTestsBuilder.Timeline(lane);

        Action compile = () => CompiledTimeline.Compile("Bad", timeline, ["FullBody"], []);

        compile.Should().Throw<InvalidDataException>().WithMessage("*Face*");
    }

    [Fact]
    public void RefusesAUseEventOffThePlayersLanes()
    {
        TimelineFile timeline = Timeline(EventLane("Door", new TimelineEvent { Name = CompiledTimeline.UseEvent, Time = 0.2f }));

        Action compile = () => CompiledTimeline.Compile("Bad", timeline, ["FullBody"], []);

        compile.Should().Throw<InvalidDataException>().WithMessage("*Use*Door*");
    }

    [Fact]
    public void RefusesTwoUseEvents()
    {
        TimelineEvent first = new() { Name = CompiledTimeline.UseEvent, Time = 0.2f };
        TimelineEvent second = new() { Name = CompiledTimeline.UseEvent, Time = 0.4f };
        TimelineFile timeline = Timeline(EventLane("Actor", first), EventLane("Actor", second));

        Action compile = () => CompiledTimeline.Compile("Bad", timeline, ["FullBody"], []);

        compile.Should().Throw<InvalidDataException>().WithMessage("*two Use events*");
    }

    [Fact]
    public void RefusesTwoTargetBindingsAndAStanceAtABindingItHasNot()
    {
        TimelineFile twoTargets = Timeline();
        twoTargets.Bindings.Add(new TimelineBinding { Name = "Lever", Source = TimelineBindingSource.Target });
        TimelineFile nowhere = Timeline();
        nowhere.Stance = new TimelineStance { At = new TimelinePlace { Binding = "Chair", Place = TimelinePlace.Reach } };

        Action targets = () => CompiledTimeline.Compile("Bad", twoTargets, ["FullBody"], []);
        Action stance = () => CompiledTimeline.Compile("Bad", nowhere, ["FullBody"], []);

        targets.Should().Throw<InvalidDataException>().WithMessage("*two target bindings*");
        stance.Should().Throw<InvalidDataException>().WithMessage("*Chair*");
    }

    [Fact]
    public void SaysAReachNamesNoLimb()
    {
        ReachClip reach = new() { Start = 0, Length = 1, Target = new TimelinePlace { Binding = "Door", Place = TimelinePlace.Reach } };
        TimelineFile timeline = Timeline(Lane("Actor", TimelineLaneKind.Reach, reach));

        CompiledTimeline compiled = CompiledTimeline.Compile("Use", timeline, ["FullBody"], []);

        TimelineProblem problem = compiled.Problems.Should().ContainSingle().Subject;
        problem.Text.Should().Contain("names no limb");
        problem.Lane.Should().Be(0);
        problem.Clip.Should().Be(0);
    }

    [Fact]
    public void SaysAReachHasNoIkNode()
    {
        ReachClip reach = new() { Limb = "Arm.Left", Start = 0, Length = 1, Target = new TimelinePlace { Binding = "Door", Place = TimelinePlace.Reach } };
        TimelineFile timeline = Timeline(Lane("Actor", TimelineLaneKind.Reach, reach));
        LimbIkNode other = new() { Id = "Other", Limb = "Arm.Right" };
        LimbIkNode left = new() { Id = "Left", Limb = "Arm.Left" };

        CompiledTimeline without = CompiledTimeline.Compile("Use", timeline, ["FullBody"], [other]);
        CompiledTimeline with = CompiledTimeline.Compile("Use", timeline, ["FullBody"], [other, left]);

        without.Problems.Should().ContainSingle().Which.Text.Should().Contain("limbIk").And.Contain("Arm.Left");
        with.Problems.Should().BeEmpty();
    }

    [Fact]
    public void SaysALookHasNoLookNode()
    {
        LookClip look = new() { Start = 0, Length = 1, Target = new TimelinePlace { Binding = "Door", Place = TimelinePlace.Reach } };
        TimelineFile timeline = Timeline(Lane("Actor", TimelineLaneKind.Look, look));

        CompiledTimeline without = CompiledTimeline.Compile("Use", timeline, ["FullBody"], []);
        CompiledTimeline with = CompiledTimeline.Compile("Use", timeline, ["FullBody"], [new LookNode { Id = "Look" }]);

        without.Problems.Should().ContainSingle().Which.Text.Should().Contain("look node");
        with.Problems.Should().BeEmpty();
    }

    [Fact]
    public void SaysAStanceIsAtItsOwnPlayer()
    {
        TimelineFile timeline = Timeline();
        timeline.Stance = new TimelineStance { At = new TimelinePlace { Binding = "Actor" } };

        CompiledTimeline compiled = CompiledTimeline.Compile("Use", timeline, ["FullBody"], []);

        compiled.Problems.Should().ContainSingle().Which.Lane.Should().Be(-1);
    }

    [Fact]
    public void KnowsItsTargetWhatItAcceptsAndWhetherItUses()
    {
        TimelineFile timeline = Timeline(EventLane("Actor", new TimelineEvent { Name = CompiledTimeline.UseEvent, Time = 0.2f }));
        timeline.Bindings[1].Accepts = new Tag("Interactable.Door");

        CompiledTimeline compiled = CompiledTimeline.Compile("Use", timeline, ["FullBody"], []);
        CompiledTimeline plain = CompiledTimeline.Compile("Use", Timeline(), ["FullBody"], []);

        compiled.Target.Should().Be(1);
        compiled.Accepts.Should().Be(new Tag("Interactable.Door"));
        compiled.HasUse.Should().BeTrue();
        plain.HasUse.Should().BeFalse();
        new TimelineBinding().Source.Should().Be(TimelineBindingSource.Named);
    }

    [Fact]
    public void FindsThePlacesItsClipsNameOnAnEntity()
    {
        Build(UseDoor());

        _builder.System.TryFindPlace(_builder.Door, "", out AnimationTarget door).Should().BeTrue();
        _builder.System.TryFindPlace(_builder.Door, "Handle", out AnimationTarget handle).Should().BeTrue();
        _builder.System.TryFindPlace(_builder.Hero, "arm_l", out AnimationTarget arm).Should().BeTrue();

        door.Position.Should().Be(new Vector3(1, 0, 0));
        handle.Position.Should().Be(new Vector3(1, 1, 0.5f));
        arm.HasRotation.Should().BeTrue();
        _builder.System.TryFindPlace(_builder.Door, "Nowhere", out _).Should().BeFalse();
    }

    [Fact]
    public void PlaysASetupGivenInPlaceOfTheContentsOnceItsCharactersAreMadeAgain()
    {
        Build(UseDoor());
        PoseGraphFile edited = AnimationSystemTestsBuilder.LayeredSetup();
        edited.Timelines["Use.Lever"] = Timeline(PlayLane("Actor", Plays("Swing.fvclip", 0, 1)));

        _builder.System.Library!.UseSetup(Setup, edited);
        _builder.Play(Frame);
        _builder.Start("Use.Lever");
        _builder.Play(Frame, 2);

        _builder.System.FindTimeline(_builder.Hero)!.Timeline.Name.Should().Be("Use.Lever");
        _builder.IsPlaying(_builder.Hero, "Swing.fvclip").Should().BeTrue();
    }

    /// <summary>The hero reaches for half a second and opens for a second.</summary>
    private static TimelineFile UseDoor() => Timeline(PlayLane("Actor", Plays("Reach.fvclip", 0, 0.5f), Plays("Open.fvclip", 0.5f, 1)));

    private void Build(TimelineFile timeline) => _builder.WithTimeline(Name, timeline).Build();
}
