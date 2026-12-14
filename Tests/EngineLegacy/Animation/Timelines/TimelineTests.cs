using System.Numerics;

using Arch.Core;

using FlickerVoid.EngineLegacy.Animation.Animators;
using FlickerVoid.EngineLegacy.Animation.Frames;
using FlickerVoid.EngineLegacy.Animation.Graphs;
using FlickerVoid.EngineLegacy.Animation.Graphs.Nodes;
using FlickerVoid.EngineLegacy.Animation.Playables;
using FlickerVoid.EngineLegacy.Animation.Procedural;
using FlickerVoid.EngineLegacy.Animation.Skeletons;
using FlickerVoid.EngineLegacy.Animation.Tests.Frames;
using FlickerVoid.EngineLegacy.Animation.Timelines;
using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Interaction.Interactables;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Entities;

using static FlickerVoid.EngineLegacy.Animation.Tests.Timelines.TimelineTestsBuilder;

using CompiledTimeline = FlickerVoid.EngineLegacy.Animation.Timelines.Timeline;

namespace FlickerVoid.EngineLegacy.Animation.Tests.Timelines;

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

        string json = System.Text.Json.JsonSerializer.Serialize(setup, FlickerVoid.EngineLegacy.Animation.Serialization.AnimationJsonContext.Default.PoseGraphFile);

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
    public void ASetupFileReportsWhatItsTimelinesCantDo()
    {
        PoseGraphFile setup = AnimationSystemTestsBuilder.LayeredSetup();
        ReachClip reach = new() { Limb = "Arm.Left", Start = 0, Length = 1, Target = new TimelinePlace { Binding = "Door", Place = TimelinePlace.Reach } };
        setup.Timelines["Use.Door"] = Timeline(Lane("Actor", TimelineLaneKind.Reach, reach));
        setup.Timelines["Use.Bad"] = Timeline(EventLane("Door", new TimelineEvent { Name = CompiledTimeline.UseEvent }));
        List<string> problems = [];

        setup.Check(problems);

        problems.Should().HaveCount(2);
        problems.Should().Contain("Timeline Use.Door, lane 1, clip 1: The setup has no limbIk node for Arm.Left.");
        problems.Should().Contain(static problem => problem.Contains("Use.Bad") && problem.Contains("Use event"));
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
    public void ReachesForTheTargetsUsePointAtTheHeightTheStanceTouches()
    {
        _builder.WithReach().WithUsePoint(new UsePoint { Offset = new Vector3(0, 0.5f, 0), Face = Vector3.UnitZ, TwoSided = true, Span = 1 });
        Build(Reaching(Reach()));
        _builder.System.TryFindStance(_builder.Hero, Name, _builder.Door, Vector3.Zero, out Stance stance).Should().BeTrue();
        _builder.Start();

        _builder.Play(Frame, 3);

        _builder.HeroInstance.Inputs.TryGetTarget(Limb, out RigTarget target).Should().BeTrue();
        Vector3 reached = _builder.HeroInstance.Inputs.ToWorld(target.Position);
        reached.Should().BeApproximately(stance.Reach, 1e-4f);
        float lowest = (StanceSolver.ComfortHeight * 1.3f) - (StanceSolver.ComfortBand * LimbLength);
        reached.Y.Should().BeApproximately(lowest, 1e-3f, "it touches the leaf as low as its arm likes to, above the point");
    }

    [Fact]
    public void APawReachesItsPlaceOnAScaledCharacter()
    {
        _builder.WithScale(0.012f).WithReach().WithUsePoint(new UsePoint { Offset = new Vector3(0, 1, 0), Face = Vector3.UnitZ, TwoSided = true });
        Build(Reaching(Reach()));
        _builder.System.TryFindStance(_builder.Hero, Name, _builder.Door, new Vector3(1, 0, 3), out Stance stance).Should().BeTrue();
        _builder.Place(stance.Position, stance.Rotation);
        _builder.Start();

        _builder.Play(Frame, 5);

        _builder.System.TryFindPlace(_builder.Hero, "hand_l", out AnimationTarget hand).Should().BeTrue();
        Vector3.Distance(hand.Position, stance.Reach).Should().BeLessThan(0.02f);
        stance.Short.Should().Be(0);
    }

    [Fact]
    public void ReachesWithoutTurningTheLimbsEnd()
    {
        _builder.WithReach().WithUsePoint(new UsePoint { Offset = new Vector3(0, 1.2f, 0), Face = Vector3.UnitZ, TwoSided = true });
        Build(Reaching(Reach()));
        _builder.Start();

        _builder.Play(Frame, 3);

        _builder.HeroInstance.Inputs.TryGetTarget(Limb, out RigTarget target).Should().BeTrue();
        target.HasRotation.Should().BeFalse();
    }

    [Fact]
    public void TurnsTheLimbsEndWhenTheClipSaysSo()
    {
        _builder.WithReach().WithUsePoint(new UsePoint { Offset = new Vector3(0, 1.2f, 0), Face = Vector3.UnitZ, TwoSided = true });
        ReachClip reach = Reach();
        reach.Turn = true;
        Build(Reaching(reach));
        _builder.Place(new Vector3(1, 0, 1), Quaternion.Identity);
        _builder.Start();

        _builder.Play(Frame, 3);

        _builder.HeroInstance.Inputs.TryGetTarget(Limb, out RigTarget target).Should().BeTrue();
        target.HasRotation.Should().BeTrue();
        Vector3 into = Vector3.Transform(Vector3.UnitZ, target.Rotation);
        into.Should().BeApproximately(-Vector3.UnitZ, 1e-4f, "it turns into the face from the side it stands on");
    }

    [Fact]
    public void APlaceTheTargetHasNotIsItsUsePoint()
    {
        _builder.WithReach().WithUsePoint(new UsePoint { Offset = new Vector3(0, 1.2f, 0.2f) });
        ReachClip reach = Reach();
        reach.Target = new TimelinePlace { Binding = "Door", Place = "Knob" };
        Build(Timeline(Lane("Actor", TimelineLaneKind.Reach, reach)));
        _builder.Start();

        _builder.Play(Frame, 3);
        _builder.System.StopTimeline(_builder.Hero);
        _builder.Start();
        _builder.Play(Frame, 3);

        _builder.HeroInstance.Inputs.TryGetTarget(Limb, out RigTarget target).Should().BeTrue();
        _builder.HeroInstance.Inputs.ToWorld(target.Position).Should().BeApproximately(new Vector3(1, 1.2f, 0.2f), 1e-4f);
        _builder.Logger.ReceivedCalls().Count(static call => call.GetArguments().Any(static argument => argument?.ToString()?.Contains("Knob", StringComparison.Ordinal) == true)).Should().Be(1);
    }

    [Fact]
    public void FindsANestedPlaceOnceAndOnlyUnderItsOwnTarget()
    {
        WarpClip warp = new() { Start = 0, Length = 1, Target = new TimelinePlace { Binding = "Door", Place = "Handle" } };
        Build(Timeline(Lane("Actor", TimelineLaneKind.Warp, warp)));
        Entity other = _builder.World.Create(new Transform { Position = new Vector3(-1, 0, 0) }, new EntityName("Door"));
        Entity handle = _builder.World.Create(new EntityName("Handle"));
        TransformHierarchy.Attach(_builder.World, handle, other, new Transform { Position = new Vector3(0, 1, 0.5f) });
        _builder.System.PlayTimeline(_builder.Hero, Name, other);

        _builder.Play(Frame, 3);

        OpenWarp open = _builder.HeroInstance.Warps.Should().ContainSingle().Subject;
        _builder.HeroInstance.Inputs.TryGetTarget(open.Target, out RigTarget target).Should().BeTrue();
        target.Position.Should().BeApproximately(new Vector3(-1, 1, 0.5f), 1e-4f);
    }

    [Fact]
    public void TheStandPlaceIsTheStance()
    {
        _builder.WithReach().WithUsePoint(new UsePoint { Offset = new Vector3(0, 1.2f, 0), Face = Vector3.UnitZ, TwoSided = true });
        WarpClip warp = new() { Start = 0, Length = 1, Target = new TimelinePlace { Binding = "Door", Place = TimelinePlace.Stand } };
        Build(Reaching(Lane("Actor", TimelineLaneKind.Warp, warp)));
        _builder.Place(new Vector3(2, 0, 2), Quaternion.Identity);
        _builder.System.TryFindStance(_builder.Hero, Name, _builder.Door, new Vector3(2, 0, 2), out Stance stance).Should().BeTrue();
        _builder.Start();

        _builder.Play(Frame, 3);

        OpenWarp open = _builder.HeroInstance.Warps.Should().ContainSingle().Subject;
        _builder.HeroInstance.Inputs.TryGetTarget(open.Target, out RigTarget target).Should().BeTrue();
        _builder.HeroInstance.Inputs.ToWorld(target.Position).Should().BeApproximately(stance.Position, 1e-4f);
        stance.Position.Z.Should().BeGreaterThan(0.3f, "it stands on the side of the door it comes from");
    }

    [Fact]
    public void SendsUsedOnceAsTheUseEventPasses()
    {
        TimelineEvent use = new() { Name = CompiledTimeline.UseEvent, Time = 0.2f };
        Build(Timeline(EventLane("Actor", use), PlayLane("Actor", Plays("Open.fvclip", 0, 1))));
        _builder.Start();

        _builder.Play(Frame, 3);
        int early = _builder.Used.Count;
        _builder.Play(Frame, 20);

        early.Should().Be(0);
        _builder.Used.Should().ContainSingle().Which.Should().Be(new TimelineUsedEvent(_builder.Hero, _builder.Door, Name));
        _builder.System.FindTimeline(_builder.Hero)!.Used.Should().BeTrue();
    }

    [Fact]
    public void FindsTheUseTimelineThatAcceptsTheTargetsKindMostNarrowly()
    {
        _builder.WithTimeline("Use.Locked", Using("Interactable.Door.Locked"));
        _builder.WithTimeline("Use.Quiet", Timeline());
        _builder.WithTimeline("Use.Any.Door", Using("Interactable.Door"));
        _builder.WithTimeline("Use.Talk", Timeline(PlayLane("Actor", Plays("Open.fvclip", 0, 1))));
        Build(Using("Interactable.Pickup"));
        Entity cellar = _builder.World.Create(new Transform(), new UsePoint { Kind = new Tag("Interactable.Door.Locked.Cellar") });
        Entity door = _builder.World.Create(new Transform(), new UsePoint { Kind = new Tag("Interactable.Door") });
        Entity key = _builder.World.Create(new Transform(), new UsePoint { Kind = new Tag("Interactable.Pickup") });
        Entity button = _builder.World.Create(new Transform(), new UsePoint { Kind = new Tag("Interactable.Button") });

        _builder.System.FindUseTimeline(_builder.Hero, cellar).Should().Be("Use.Locked");
        _builder.System.FindUseTimeline(_builder.Hero, door).Should().Be("Use.Any.Door");
        _builder.System.FindUseTimeline(_builder.Hero, key).Should().Be(Name);
        _builder.System.FindUseTimeline(_builder.Hero, button).Should().BeEmpty("nothing accepts a button");
        _builder.System.FindUseTimeline(_builder.Hero, _builder.Innkeeper).Should().BeEmpty("the talk has no Use event");
    }

    [Fact]
    public void BindsANamedEntityWithoutBeingGivenIt()
    {
        Build(UseDoor());

        _builder.Start();
        _builder.Play(Frame);

        TimelinePlay play = _builder.System.FindTimeline(_builder.Hero)!;
        play.Entities.Should().Equal(_builder.Hero, _builder.Door, _builder.Innkeeper, _builder.Key);
    }

    [Fact]
    public void PlaysOnFromASaveWithItsTarget()
    {
        TimelineEvent use = new() { Name = CompiledTimeline.UseEvent, Time = 1.2f };
        Build(Timeline(EventLane("Actor", use), PlayLane("Actor", Plays("Reach.fvclip", 0, 0.5f), Plays("Open.fvclip", 0.5f, 1))));
        _builder.Start();
        _builder.Play(Frame, 22);
        SavedAnimation saved = _builder.ThroughSave(_builder.System.Save(_builder.Hero)!);
        _builder.System.StopTimeline(_builder.Hero);
        _builder.Play(Frame);

        _builder.System.Restore(_builder.Hero, saved);
        _builder.Play(Frame, 20);

        _builder.System.FindTimeline(_builder.Hero)?.Entities[1].Should().Be(_builder.Door);
        _builder.Used.Should().ContainSingle().Which.Target.Should().Be(_builder.Door);
    }

    [Fact]
    public void ACutEasesTheLookAndTheReachOut()
    {
        _builder.WithReach().WithUsePoint(new UsePoint { Offset = new Vector3(0, 1.2f, 0) });
        LookClip look = new() { Start = 0, Length = 1, Target = new TimelinePlace { Binding = "Door", Place = TimelinePlace.Reach } };
        Build(Timeline(Lane("Actor", TimelineLaneKind.Look, look), Lane("Actor", TimelineLaneKind.Reach, Reach())));
        _builder.Start();
        _builder.Play(Frame, 3);

        _builder.System.CutTimeline(_builder.Hero).Should().BeTrue();
        List<(float Look, float Reach)> weights = [];
        for (int frame = 0; frame < 8; frame++)
        {
            _builder.Play(Frame);
            weights.Add((Weight(AnimationTargets.Look), Weight(Limb)));
        }

        weights[0].Look.Should().BeApproximately(1 - (Frame / 0.2f), 1e-4f);
        weights[0].Reach.Should().BeApproximately(1 - (Frame / 0.2f), 1e-4f);
        weights.Select(static weight => weight.Reach).Should().BeInDescendingOrder();
        weights[4].Reach.Should().BeGreaterThan(0, "it eases out over 0.2 s");
        weights[^1].Reach.Should().Be(0);
        weights[^1].Look.Should().Be(0);
    }

    [Fact]
    public void ATargetDestroyedMidReachEasesTheReachOutFromWhereItWas()
    {
        _builder.WithReach().WithUsePoint(new UsePoint { Offset = new Vector3(0, 1.2f, 0) });
        Build(Timeline(Lane("Actor", TimelineLaneKind.Reach, Reach())));
        _builder.Start();
        _builder.Play(Frame, 3);
        _builder.HeroInstance.Inputs.TryGetTarget(Limb, out RigTarget reaching);

        _builder.World.Destroy(_builder.Door);
        _builder.Play(Frame);

        _builder.HeroInstance.Inputs.TryGetTarget(Limb, out RigTarget easing).Should().BeTrue();
        easing.Position.Should().BeApproximately(reaching.Position, 1e-4f);
        easing.Weight.Should().BeApproximately(1 - (Frame / 0.2f), 1e-4f);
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

    /// <summary>How much the Hero's procedural target of the name counts this frame, 0 for none.</summary>
    private float Weight(string target) => _builder.HeroInstance.Inputs.TryGetTarget(target, out RigTarget found) ? found.Weight : 0;

    /// <summary>The length of the Hero's left arm, from its spine to its hand, with a reach.</summary>
    private static float LimbLength => MathF.Sqrt(0.08f) + 0.5f;

    /// <summary>The Hero's left arm reaching for the Door's Reach for a second.</summary>
    private static ReachClip Reach() => new() { Limb = Limb, Start = 0, Length = 1, Target = new TimelinePlace { Binding = "Door", Place = TimelinePlace.Reach } };

    /// <summary>A timeline of the clips' lanes whose player stands before the Door's Reach with its left arm.</summary>
    private static TimelineFile Reaching(ReachClip reach) => Reaching(Lane("Actor", TimelineLaneKind.Reach, reach));

    private static TimelineFile Reaching(params TimelineLane[] lanes)
    {
        TimelineFile timeline = Timeline(lanes);
        timeline.Stance = new TimelineStance { At = new TimelinePlace { Binding = "Door", Place = TimelinePlace.Reach }, Limb = Limb };
        return timeline;
    }

    /// <summary>A timeline that uses its target, a kind of <paramref name="accepts"/>.</summary>
    private static TimelineFile Using(string accepts)
    {
        TimelineFile timeline = Timeline(EventLane("Actor", new TimelineEvent { Name = CompiledTimeline.UseEvent, Time = 0.2f }));
        timeline.Bindings[1].Accepts = new Tag(accepts);
        return timeline;
    }

    /// <summary>The hero reaches for half a second and opens for a second.</summary>
    private static TimelineFile UseDoor() => Timeline(PlayLane("Actor", Plays("Reach.fvclip", 0, 0.5f), Plays("Open.fvclip", 0.5f, 1)));

    private void Build(TimelineFile timeline) => _builder.WithTimeline(Name, timeline).Build();
}
