using System.Numerics;
using Straylight.Framework.Animation.Animators;
using Straylight.Framework.Animation.Graphs;
using Straylight.Framework.Animation.Graphs.Nodes;
using Straylight.Framework.Animation.Playables;
using Straylight.Framework.Animation.Procedural;
using Straylight.Framework.Animation.Tests.Frames;
using Straylight.Framework.Animation.Timelines;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using static Straylight.Framework.Animation.Tests.Timelines.TimelineTestsBuilder;
using CompiledTimeline = Straylight.Framework.Animation.Timelines.Timeline;

namespace Straylight.Framework.Animation.Tests.Timelines;

public sealed class TimelineTests : IDisposable
{
    private const float Frame = 1 / 30f;

    private static readonly string[] FullBody = new string[] { "FullBody" };

    private static readonly GraphNode[] NoNodes = Array.Empty<GraphNode>();

    private readonly TimelineTestsBuilder _builder = new TimelineTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void PlaysItsLanesClipsIntoTheScopeInTurn()
    {
        Build(UseDoor());
        _builder.Start();

        _builder.Play(Frame);
        bool reaching = _builder.IsPlaying(_builder.Hero, "Reach.slclip");
        _builder.Play(Frame, 15);

        reaching.Should().BeTrue();
        _builder.IsPlaying(_builder.Hero, "Open.slclip").Should().BeTrue();
    }

    [Fact]
    public void GivesTheScopeBackToTheAnimatorAtItsEnd()
    {
        Build(UseDoor());
        _builder.Start();

        _builder.Play(Frame, 50);

        _builder.IsPlaying(_builder.Hero, "Idle.slclip").Should().BeTrue();
        _builder.Timelines.Find(_builder.Hero).Should().BeNull();
        TimelineEndedEvent ended = _builder.Ended.Should().ContainSingle().Subject;
        ended.Player.Should().Be(_builder.Hero);
        ended.Timeline.Should().Be(Name);
        ended.Cut.Should().BeFalse();
        _builder.Timelines.GetStatus(_builder.Hero, Name).Should().Be(TimelineStatusType.Ended);
    }

    [Fact]
    public void TakesTheScopeFromTheMachineWhichRunsOnAndPlaysItsStateAgainAtTheEnd()
    {
        _builder.WithMachine();
        Build(UseDoor());
        _builder.Start();

        _builder.Play(Frame, 3);
        bool reaching = _builder.IsPlaying(_builder.Hero, "Reach.slclip");
        string state = _builder.Find(_builder.Hero).Logic!.GetState("Locomotion");
        _builder.Play(Frame, 50);

        reaching.Should().BeTrue();
        state.Should().Be("Idle");
        _builder.IsPlaying(_builder.Hero, "Idle.slclip").Should().BeTrue();
    }

    [Fact]
    public void HoldsItsLastPoseUntilItIsStopped()
    {
        Build(TimelineOf("", "\"atEnd\": \"hold\"", UseDoorLane()));
        _builder.Start();

        _builder.Play(Frame, 60);
        bool holding = _builder.Timelines.Find(_builder.Hero)!.IsHolding;
        bool opening = _builder.IsPlaying(_builder.Hero, "Open.slclip");
        _builder.Timelines.Stop(_builder.Hero);
        _builder.Play(Frame);

        holding.Should().BeTrue();
        opening.Should().BeTrue();
        _builder.IsPlaying(_builder.Hero, "Idle.slclip").Should().BeTrue();
        _builder.Ended.Should().ContainSingle().Which.Cut.Should().BeTrue();
        _builder.Timelines.GetStatus(_builder.Hero, Name).Should().Be(TimelineStatusType.Cut);
    }

    [Fact]
    public void AllocatesNothingInTheFramesItPlaysAfterItsFirst()
    {
        Build(UseDoor());
        _builder.Start();
        _builder.Run(Frame, 50);

        // On a busy machine .NET's own count jumps by up to 8 KB now and then, even across a step that only reads the clock; what the
        // timeline itself makes, every play makes, so the least of a few plays is measured.
        long least = long.MaxValue;
        for (int play = 0; play < 4; play++)
        {
            _builder.Start();
            _builder.Run(Frame);
            long before = GC.GetAllocatedBytesForCurrentThread();
            _builder.Run(Frame, 40);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            least = Math.Min(least, allocated);
            _builder.Run(Frame, 9);
        }

        least.Should().Be(0);
    }

    [Fact]
    public void StartsAgainOnTheSameActorAllocatingOnlyItsPlay()
    {
        Build(UseDoor());
        _builder.Start();
        _builder.Run(Frame, 50);
        _builder.Start();
        _builder.Run(Frame, 50);

        long allocated = Allocations.Least(() =>
        {
            _builder.Start();
            _builder.Run(Frame, 50);
        });

        allocated.Should().BeLessThan(200);
    }

    [Fact]
    public void TellsWhileItWaitsForItsFrameAndPlays()
    {
        Build(UseDoor());

        _builder.Start();
        TimelineStatusType waiting = _builder.Timelines.GetStatus(_builder.Hero, Name);
        _builder.Play(Frame);

        waiting.Should().Be(TimelineStatusType.Waiting);
        _builder.Timelines.GetStatus(_builder.Hero, Name).Should().Be(TimelineStatusType.Playing);
        _builder.Timelines.GetStatus(_builder.Hero, "Use.Lever").Should().Be(TimelineStatusType.None);
    }

    [Fact]
    public void RefusesATimelineTheSetupHasNot()
    {
        Build(UseDoor());

        _builder.Start("Use.Lever");
        _builder.Play(Frame);

        _builder.Timelines.GetStatus(_builder.Hero, "Use.Lever").Should().Be(TimelineStatusType.Refused);
        _builder.Timelines.Find(_builder.Hero).Should().BeNull();
    }

    [Fact]
    public void PlaysSeveralActorsInStep()
    {
        Build(Timeline(PlayLane("Actor", Plays("Open.slclip", 0, 1)), PlayLane("Innkeeper", Plays("Swing.slclip", 0, 1))));
        _builder.Start();

        _builder.Play(Frame, 10);

        _builder.IsPlaying(_builder.Innkeeper, "Swing.slclip").Should().BeTrue();
        float hero = _builder.HeroInstance.GetPlayState("FullBody").Time;
        float innkeeper = _builder.InnkeeperInstance.GetPlayState("FullBody").Time;
        innkeeper.Should().Be(hero);
        hero.Should().BeGreaterThan(0.2f);
    }

    [Fact]
    public void SendsItsEventsOnTheLanesEntityOnce()
    {
        Build(Timeline(EventLane("Door", Event("Door.Opened", 0.5f)), PlayLane("Actor", Plays("Open.slclip", 0, 1))));
        _builder.Start();

        _builder.Play(Frame, 40);

        AnimationEvent opened = _builder.Events.Where(passed => passed.Name == "Door.Opened").Should().ContainSingle().Subject;
        opened.Actor.Should().Be(_builder.Door);
        opened.Clip.Should().Be(Name);
    }

    [Fact]
    public void AppliesItsEventsEffectsForThePlayerOnTheLanesEntity()
    {
        string pushed = Event("Interact.Use", 0.3f, """{ "type": "addFact", "fact": "Door.Pushed" }""");
        Build(Timeline(EventLane("Door", pushed), PlayLane("Actor", Plays("Open.slclip", 0, 1))));
        _builder.Start();

        _builder.Play(Frame, 40);

        Tag fact = _builder.Manager.Tags.Get("Door.Pushed");
        _builder.Manager.Facts.GetInt(fact).Should().Be(1);
    }

    [Fact]
    public void CanBeCutUntilItsEventPasses()
    {
        Build(TimelineOf("", "\"cutUntil\": \"Interact.Use\"", UseDoorLane(), EventLane("Actor", Event("Interact.Use", 0.6f))));
        _builder.Start();
        _builder.Play(Frame, 6);

        bool early = _builder.Timelines.Cut(_builder.Hero);
        _builder.Play(Frame);
        bool idle = _builder.IsPlaying(_builder.Hero, "Idle.slclip");
        _builder.Start();
        _builder.Play(Frame, 25);
        bool late = _builder.Timelines.Cut(_builder.Hero);

        early.Should().BeTrue();
        idle.Should().BeTrue();
        late.Should().BeFalse();
        _builder.Timelines.Find(_builder.Hero).Should().NotBeNull();
    }

    [Fact]
    public void CannotBeCutWhenItSaysSoButCanBeStopped()
    {
        Build(TimelineOf("", "\"canBeCut\": false", UseDoorLane()));
        _builder.Start();
        _builder.Play(Frame, 3);

        bool cut = _builder.Timelines.Cut(_builder.Hero);
        _builder.Timelines.Stop(_builder.Hero);
        _builder.Play(Frame);

        cut.Should().BeFalse();
        _builder.Timelines.Find(_builder.Hero).Should().BeNull();
        _builder.IsPlaying(_builder.Hero, "Idle.slclip").Should().BeTrue();
    }

    [Fact]
    public void OpensAWarpWindowOnANamedPlaceOfTheTarget()
    {
        string warp = Clip("warp", 0, 1, "\"target\": " + Place("Door", "Handle"));
        Build(Timeline(Lane("Actor", "warp", warp)));
        _builder.Start();

        _builder.Play(Frame, 3);

        OpenWarp open = _builder.HeroInstance.Warps.Should().ContainSingle().Subject;
        open.Joint.Should().BeEmpty();
        open.Remaining.Should().BeApproximately(0.9f, 1e-3f);
        _builder.HeroInstance.Inputs.TryGetTarget(open.Target, out RigTarget target).Should().BeTrue();
        target.Position.Should().BeApproximately(new Vector3(1, 1, 0.5f), 1e-4f);
    }

    [Fact]
    public void LooksAtAJointOfAnotherActorAsMuchAsItHasBlendedIn()
    {
        string look = Clip("look", 0, 1, "\"blendIn\": 0.2, \"curve\": \"linear\", \"target\": " + Place("Innkeeper", "spine"));
        Build(Timeline(Lane("Actor", "look", look)));
        _builder.Start();

        _builder.Play(0.05f, 2);

        _builder.HeroInstance.Inputs.TryGetTarget(AnimationTargets.Look, out RigTarget target).Should().BeTrue();
        target.Weight.Should().BeApproximately(0.5f, 1e-4f);
        target.Position.Should().BeApproximately(new Vector3(0, 1.3f, 2), 1e-4f);
    }

    [Fact]
    public void HoldsItsMotionTagOnThePlayerWhileItPlays()
    {
        Build(TimelineOf("", "\"motion\": \"Use.Door\"", UseDoorLane()));
        Tag motion = _builder.Manager.Tags.Get("Use.Door");
        _builder.Start();

        _builder.Play(Frame, 3);
        bool held = _builder.HeroInstance.HasTag(motion);
        _builder.Play(Frame, 50);

        held.Should().BeTrue();
        _builder.HeroInstance.HasTag(motion).Should().BeFalse();
    }

    [Fact]
    public void HangsAnItemOnAJointWhileTheClipLastsAndLeavesItThere()
    {
        string attach = Clip("attach", 0, 0.5f, "\"item\": \"Key\", \"socket\": \"hand_l\"");
        Build(Timeline(Lane("Actor", "attach", attach), PlayLane("Actor", Plays("Open.slclip", 0, 1))));
        _builder.Start();

        _builder.Play(Frame, 3);
        Vector3 held = _builder.Manager.Transforms.GetWorldPosition(_builder.Key);
        _builder.Animation.Animators.TryGetJoint(_builder.Hero, "hand_l", out Vector3 hand, out _).Should().BeTrue();
        _builder.Play(Frame, 20);
        Vector3 left = _builder.Manager.Transforms.GetWorldPosition(_builder.Key);
        _builder.Play(Frame, 5);

        held.Should().BeApproximately(hand, 1e-4f);
        _builder.Manager.Transforms.GetWorldPosition(_builder.Key).Should().Be(left);
    }

    [Fact]
    public void PlaysItsSoundsOnTheLanesEntityOnce()
    {
        string creak = Clip("sound", 0.2f, 0.1f, "\"sound\": \"Sounds/Creak.slsound\"");
        Build(Timeline(Lane("Door", "sound", creak)));
        _builder.Start();

        _builder.Play(Frame, 20);

        AnimationSound sound = _builder.Sounds.Should().ContainSingle().Subject;
        sound.Entity.Should().Be(_builder.Door);
        sound.Sound.Should().Be("Sounds/Creak.slsound");
    }

    [Fact]
    public void PlaysOnFromASaveWhereItLeftOff()
    {
        Build(UseDoor());
        _builder.Start();
        _builder.Play(Frame, 22);
        SavedTimeline timeline = _builder.Timelines.Save(_builder.Hero)!;
        SavedAnimation animation = _builder.Animation.Animators.Save(_builder.Hero)!;
        byte[] save = _builder.Manager.Save();
        _builder.Timelines.Stop(_builder.Hero);
        _builder.Play(Frame);

        _builder.Manager.Load(save);
        _builder.Play(Frame);

        timeline.Timeline.Should().Be(Name);
        TimelinePlay play = _builder.Timelines.Find(_builder.Hero)!;
        play.Time.Should().BeApproximately(timeline.Time + Frame, 1e-4f);
        _builder.IsPlaying(_builder.Hero, "Open.slclip").Should().BeTrue();
        float time = _builder.HeroInstance.GetPlayState("FullBody").Time;
        time.Should().BeApproximately(animation.Scopes["FullBody"].Time + Frame, 1e-4f);
    }

    [Fact]
    public void PlaysATimelineItsCallerCompiledOnTheEntitiesGivenAndSkipsAnEmptyRole()
    {
        _builder.Build();
        CompiledTimeline timeline = CompileGiven("", PlayLane("Lead", Plays("Open.slclip", 0, 1)), PlayLane("Other", Plays("Swing.slclip", 0, 1)), PlayLane("Third", Plays("Swing.slclip", 0, 1)));
        Dictionary<string, Entity> given = new Dictionary<string, Entity> { ["Other"] = _builder.Innkeeper };
        _builder.Timelines.Play(_builder.Hero, timeline, Entity.None, given, 0);

        _builder.Play(Frame, 3);

        _builder.IsPlaying(_builder.Hero, "Open.slclip").Should().BeTrue();
        _builder.IsPlaying(_builder.Innkeeper, "Swing.slclip").Should().BeTrue();
        _builder.Timelines.Save(_builder.Hero).Should().BeNull("its caller keeps it");
        _builder.Play(Frame, 40);
        _builder.Ended.Should().ContainSingle().Which.Timeline.Should().Be("Act");
    }

    [Fact]
    public void PlaysAGivenTimelineFromATime()
    {
        _builder.Build();
        CompiledTimeline timeline = CompileGiven("", PlayLane("Lead", Plays("Open.slclip", 0, 1)), EventLane("Lead", Event("Early", 0.2f), Event("Late", 0.8f)));
        _builder.Timelines.Play(_builder.Hero, timeline, Entity.None, null, 0.5f);

        _builder.Play(Frame, 20);

        _builder.Events.Should().ContainSingle().Which.Name.Should().Be("Late");
    }

    [Fact]
    public void ALoopStartsAgainInTheFrameItEndsAndKeepsItsScopes()
    {
        _builder.Build();
        CompiledTimeline timeline = CompileGiven("\"atEnd\": \"loop\"", PlayLane("Lead", Plays("Open.slclip", 0, 1)), EventLane("Lead", Event("Round", 0)));
        _builder.Timelines.Play(_builder.Hero, timeline, Entity.None, null, 0);

        for (int frame = 0; frame < 75; frame++)
        {
            _builder.Play(Frame);
            _builder.IsPlaying(_builder.Hero, "Open.slclip").Should().BeTrue();
        }

        _builder.Events.Count(passed => passed.Name == "Round").Should().Be(3);
        _builder.Timelines.Find(_builder.Hero)!.Time.Should().BeApproximately(0.5f, 0.01f);
        _builder.Ended.Should().BeEmpty();
    }

    [Fact]
    public void ALoopGoesRoundAllocatingNothing()
    {
        _builder.Build();
        CompiledTimeline timeline = CompileGiven("\"atEnd\": \"loop\"", PlayLane("Lead", Plays("Open.slclip", 0, 1, 0.1f)));
        _builder.Timelines.Play(_builder.Hero, timeline, Entity.None, null, 0);
        _builder.Run(Frame, 100);

        long least = long.MaxValue;
        for (int round = 0; round < 4; round++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            _builder.Run(Frame, 35);
            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        least.Should().Be(0);
    }

    [Theory]
    [InlineData("hold")]
    [InlineData("loop")]
    public void AReachThatLastsToTheEndStaysOnWhileTheTimelineHoldsOrGoesRound(string atEnd)
    {
        _builder.WithReach();
        _builder.Build();
        CompiledTimeline timeline = CompileGiven("\"atEnd\": \"" + atEnd + "\"", Lane("Lead", "reach", Clip("reach", 0, 1, "\"limb\": \"Arm.Left\", \"blendIn\": 0, \"target\": " + Place("Other", "head"))));
        _builder.Timelines.Play(_builder.Hero, timeline, Entity.None, new Dictionary<string, Entity> { ["Other"] = _builder.Innkeeper }, 0);

        for (int frame = 0; frame < 70; frame++)
        {
            _builder.Play(Frame);
            _builder.Find(_builder.Hero).Cue.Targets[TimelineTestsBuilder.Limb].Weight.Should().Be(1);
        }
    }

    [Fact]
    public void AReachThatLastsAWholeLoopBlendsInOnceAndNotEachTimeItComesRound()
    {
        _builder.WithReach();
        _builder.Build();
        CompiledTimeline timeline = CompileGiven("\"atEnd\": \"loop\"", Lane("Lead", "reach", Clip("reach", 0, 1, "\"limb\": \"Arm.Left\", \"blendIn\": 0.5, \"target\": " + Place("Other", "head"))));
        _builder.Timelines.Play(_builder.Hero, timeline, Entity.None, new Dictionary<string, Entity> { ["Other"] = _builder.Innkeeper }, 0);

        _builder.Play(Frame, 5);
        float early = _builder.Find(_builder.Hero).Cue.Targets[TimelineTestsBuilder.Limb].Weight;
        _builder.Play(Frame, 20);

        early.Should().BeLessThan(1);
        for (int frame = 0; frame < 40; frame++)
        {
            _builder.Play(Frame);
            _builder.Find(_builder.Hero).Cue.Targets[TimelineTestsBuilder.Limb].Weight.Should().Be(1);
        }
    }

    [Fact]
    public void AnActorLetGoGetsItsScopesBackWhileTheOthersPlayOn()
    {
        _builder.Build();
        CompiledTimeline timeline = CompileGiven("\"atEnd\": \"hold\"", PlayLane("Lead", Plays("Open.slclip", 0, 1)), PlayLane("Other", Plays("Swing.slclip", 0, 1)));
        _builder.Timelines.Play(_builder.Hero, timeline, Entity.None, new Dictionary<string, Entity> { ["Other"] = _builder.Innkeeper }, 0);
        _builder.Play(Frame, 10);
        float before = _builder.HeroInstance.GetPlayState("FullBody").Time;

        bool let = _builder.Timelines.Unbind(_builder.Hero, "Other", 0.1f);
        _builder.Play(Frame);

        let.Should().BeTrue();
        _builder.IsPlaying(_builder.Innkeeper, "Idle.slclip").Should().BeTrue();
        _builder.HeroInstance.GetPlayState("FullBody").Time.Should().BeApproximately(before + Frame, 1e-4f);
        _builder.Timelines.Unbind(_builder.Hero, "Other", 0.1f).Should().BeFalse();
        _builder.Timelines.Unbind(_builder.Hero, "Lead", 0.1f).Should().BeFalse("the player is who plays it");
    }

    [Fact]
    public void RefusesATimelineWithoutAPlayer()
    {
        TimelineFile timeline = ReadTimeline("""{ "bindings": [ { "name": "Door", "source": "target" } ] }""");

        Action compile = () => CompiledTimeline.Compile("Bad", timeline, FullBody, NoNodes);

        compile.Should().Throw<InvalidDataException>().WithMessage("*no player binding*");
    }

    [Fact]
    public void RefusesALaneBoundToANameItHasNot()
    {
        TimelineFile timeline = ReadTimeline(Timeline(PlayLane("Chair", Plays("Open.slclip", 0, 1))));

        Action compile = () => CompiledTimeline.Compile("Bad", timeline, FullBody, NoNodes);

        compile.Should().Throw<InvalidDataException>().WithMessage("*Chair*");
    }

    [Fact]
    public void RefusesAPlayersScopeTheSetupHasNot()
    {
        string lane = "{ \"binding\": \"Actor\", \"kind\": \"play\", \"scope\": \"Face\", \"clips\": [ " + Plays("Open.slclip", 0, 1) + " ] }";
        TimelineFile timeline = ReadTimeline(Timeline(lane));

        Action compile = () => CompiledTimeline.Compile("Bad", timeline, FullBody, NoNodes);

        compile.Should().Throw<InvalidDataException>().WithMessage("*Face*");
    }

    [Fact]
    public void RefusesAUseEventOffThePlayersLanes()
    {
        TimelineFile timeline = ReadTimeline(Timeline(EventLane("Door", Event(CompiledTimeline.UseEvent, 0.2f))));

        Action compile = () => CompiledTimeline.Compile("Bad", timeline, FullBody, NoNodes);

        compile.Should().Throw<InvalidDataException>().WithMessage("*Use*Door*");
    }

    [Fact]
    public void RefusesTwoUseEvents()
    {
        string first = EventLane("Actor", Event(CompiledTimeline.UseEvent, 0.2f));
        string second = EventLane("Actor", Event(CompiledTimeline.UseEvent, 0.4f));
        TimelineFile timeline = ReadTimeline(Timeline(first, second));

        Action compile = () => CompiledTimeline.Compile("Bad", timeline, FullBody, NoNodes);

        compile.Should().Throw<InvalidDataException>().WithMessage("*two Use events*");
    }

    [Fact]
    public void RefusesTwoTargetBindings()
    {
        TimelineFile twoTargets = ReadTimeline("""
            { "bindings": [ { "name": "Actor", "source": "player" }, { "name": "Door", "source": "target" }, { "name": "Lever", "source": "target" } ] }
            """);

        Action targets = () => CompiledTimeline.Compile("Bad", twoTargets, FullBody, NoNodes);

        targets.Should().Throw<InvalidDataException>().WithMessage("*two target bindings*");
    }

    [Fact]
    public void SaysAReachNamesNoLimb()
    {
        string reach = Clip("reach", 0, 1, "\"target\": " + Place("Door", TimelinePlace.Reach));
        TimelineFile timeline = ReadTimeline(Timeline(Lane("Actor", "reach", reach)));

        CompiledTimeline compiled = CompiledTimeline.Compile("Use", timeline, FullBody, NoNodes);

        TimelineProblem problem = compiled.Problems.Should().ContainSingle().Subject;
        problem.Text.Should().Contain("names no limb");
        problem.Lane.Should().Be(0);
        problem.Clip.Should().Be(0);
    }

    [Fact]
    public void SaysAReachHasNoIkNode()
    {
        TimelineFile timeline = ReadTimeline(Timeline(Lane("Actor", "reach", Reach())));
        LimbIkNode other = new LimbIkNode();
        other.Id = "Other";
        other.Limb = "Arm.Right";
        LimbIkNode left = new LimbIkNode();
        left.Id = "Left";
        left.Limb = Limb;

        CompiledTimeline without = CompiledTimeline.Compile("Use", timeline, FullBody, new GraphNode[] { other });
        CompiledTimeline with = CompiledTimeline.Compile("Use", timeline, FullBody, new GraphNode[] { other, left });

        without.Problems.Should().ContainSingle().Which.Text.Should().Contain("limbIk").And.Contain(Limb);
        with.Problems.Should().BeEmpty();
    }

    [Fact]
    public void SaysALookHasNoLookNode()
    {
        string look = Clip("look", 0, 1, "\"target\": " + Place("Door", TimelinePlace.Reach));
        TimelineFile timeline = ReadTimeline(Timeline(Lane("Actor", "look", look)));
        LookNode node = new LookNode();
        node.Id = "Look";

        CompiledTimeline without = CompiledTimeline.Compile("Use", timeline, FullBody, NoNodes);
        CompiledTimeline with = CompiledTimeline.Compile("Use", timeline, FullBody, new GraphNode[] { node });

        without.Problems.Should().ContainSingle().Which.Text.Should().Contain("look node");
        with.Problems.Should().BeEmpty();
    }

    [Fact]
    public void ASetupFileReportsWhatItsTimelinesCantDo()
    {
        string timelines = ",\n  \"timelines\": { \"Use.Door\": " + Timeline(Lane("Actor", "reach", Reach()))
            + ", \"Use.Bad\": " + Timeline(EventLane("Door", Event(CompiledTimeline.UseEvent, 0))) + " }";
        PoseGraphFile setup = AnimationTestFiles.ReadGraph(AnimationManagerTestsBuilder.LayeredSetupJson(AnimationManagerTestsBuilder.BodySkeleton, timelines));
        List<string> problems = new List<string>();

        setup.Check(problems);

        problems.Should().HaveCount(2);
        problems.Should().Contain("Timeline Use.Door, lane 1, clip 1: The setup has no limbIk node for Arm.Left.");
        problems.Should().Contain(problem => problem.Contains("Use.Bad") && problem.Contains("Use event"));
    }

    [Fact]
    public void KnowsItsTargetWhatItAcceptsAndWhetherItUses()
    {
        TagRegistry tags = new TagRegistry();
        Tag door = tags.Declare("Interactable.Door");
        TimelineFile file = ReadTimeline(TimelineOf("Interactable.Door", "", EventLane("Actor", Event(CompiledTimeline.UseEvent, 0.2f))), tags);

        CompiledTimeline compiled = CompiledTimeline.Compile("Use", file, FullBody, NoNodes);
        CompiledTimeline plain = CompiledTimeline.Compile("Use", ReadTimeline(Timeline()), FullBody, NoNodes);

        compiled.Target.Should().Be(1);
        compiled.Accepts.Should().Be(door);
        compiled.HasUse.Should().BeTrue();
        plain.HasUse.Should().BeFalse();
        new TimelineBinding().Source.Should().Be(TimelineBindingSource.Named);
    }

    [Fact]
    public void ReachesWithoutTurningTheLimbsEnd()
    {
        _builder.WithReach().WithReachPoint(Point(new Vector3(0, 1.2f, 0), Vector3.UnitZ, twoSided: true));
        Build(Timeline(Lane("Actor", "reach", Reach())));
        _builder.Start();

        _builder.Play(Frame, 3);

        _builder.HeroInstance.Inputs.TryGetTarget(Limb, out RigTarget target).Should().BeTrue();
        target.HasRotation.Should().BeFalse();
    }

    [Fact]
    public void TurnsTheLimbsEndWhenTheClipSaysSo()
    {
        _builder.WithReach().WithReachPoint(Point(new Vector3(0, 1.2f, 0), Vector3.UnitZ, twoSided: true));
        Build(Timeline(Lane("Actor", "reach", Reach(", \"turn\": true"))));
        _builder.Place(new Vector3(1, 0, 1), Quaternion.Identity);
        _builder.Start();

        _builder.Play(Frame, 3);

        _builder.HeroInstance.Inputs.TryGetTarget(Limb, out RigTarget target).Should().BeTrue();
        target.HasRotation.Should().BeTrue();
        Vector3 into = Vector3.Transform(Vector3.UnitZ, target.Rotation);
        into.Should().BeApproximately(-Vector3.UnitZ, 1e-4f, "it turns into the face from the side it stands on");
    }

    [Fact]
    public void APlaceTheTargetHasNotIsItsReachPointAndIsToldOnce()
    {
        ReachPoint point = new ReachPoint();
        point.Point = new Vector3(0, 1.2f, 0.2f);
        _builder.WithReach().WithReachPoint(point);
        string reach = Clip("reach", 0, 1, "\"limb\": \"Arm.Left\", \"target\": " + Place("Door", "Knob"));
        Build(Timeline(Lane("Actor", "reach", reach)));
        _builder.Start();

        _builder.Play(Frame, 3);
        _builder.Timelines.Stop(_builder.Hero);
        _builder.Start();
        _builder.Play(Frame, 3);

        _builder.HeroInstance.Inputs.TryGetTarget(Limb, out RigTarget target).Should().BeTrue();
        _builder.HeroInstance.Inputs.ToWorld(target.Position).Should().BeApproximately(new Vector3(1, 1.2f, 0.2f), 1e-4f);
        string told = _builder.Manager.Told();
        told.IndexOf("Knob", StringComparison.Ordinal).Should().BeGreaterThanOrEqualTo(0);
        told.IndexOf("Knob", StringComparison.Ordinal).Should().Be(told.LastIndexOf("Knob", StringComparison.Ordinal));
    }

    [Fact]
    public void FindsANamedPlaceOnlyInItsOwnTargetsReachRow()
    {
        string warp = Clip("warp", 0, 1, "\"target\": " + Place("Door", "Handle"));
        Build(Timeline(Lane("Actor", "warp", warp)));
        Entity other = _builder.Manager.Place(new Vector3(-1, 0, 0));
        ReachPlace handle = new ReachPlace();
        handle.Name = "Handle";
        handle.Position = new Vector3(0, 1, 0.5f);
        handle.Rotation = Quaternion.Identity;
        ReachPoint point = new ReachPoint();
        _builder.Animation.Reaches.Add(other, in point, new ReachPlace[] { handle });
        _builder.Timelines.Play(_builder.Hero, Name, other);

        _builder.Play(Frame, 3);

        OpenWarp open = _builder.HeroInstance.Warps.Should().ContainSingle().Subject;
        _builder.HeroInstance.Inputs.TryGetTarget(open.Target, out RigTarget target).Should().BeTrue();
        target.Position.Should().BeApproximately(new Vector3(-1, 1, 0.5f), 1e-4f);
    }

    [Fact]
    public void TellsOfTheUseOnceAsTheUseEventPasses()
    {
        Build(Timeline(EventLane("Actor", Event(CompiledTimeline.UseEvent, 0.2f)), PlayLane("Actor", Plays("Open.slclip", 0, 1))));
        _builder.Start();

        _builder.Play(Frame, 3);
        int early = _builder.Used.Count;
        _builder.Play(Frame, 20);

        early.Should().Be(0);
        TimelineUsedEvent used = _builder.Used.Should().ContainSingle().Subject;
        used.Player.Should().Be(_builder.Hero);
        used.Target.Should().Be(_builder.Door);
        used.Timeline.Should().Be(Name);
        _builder.Timelines.Find(_builder.Hero)!.Used.Should().BeTrue();
    }

    [Fact]
    public void FindsTheUseTimelineThatAcceptsTheTargetsKindMostNarrowly()
    {
        _builder.WithTimeline("Use.Locked", Using("Interactable.Door.Locked"));
        _builder.WithTimeline("Use.Quiet", Timeline());
        _builder.WithTimeline("Use.Any.Door", Using("Interactable.Door"));
        _builder.WithTimeline("Use.Talk", Timeline(PlayLane("Actor", Plays("Open.slclip", 0, 1))));
        Build(Using("Interactable.Pickup"));
        Entity cellar = Carrying("Interactable.Door.Locked.Cellar");
        Entity door = Carrying("Interactable.Door");
        Entity key = Carrying("Interactable.Pickup");
        Entity button = Carrying("Interactable.Button");
        TagTable tags = _builder.Manager.EntityTags;

        _builder.Timelines.FindUse(_builder.Hero, cellar, tags).Should().Be("Use.Locked");
        _builder.Timelines.FindUse(_builder.Hero, door, tags).Should().Be("Use.Any.Door");
        _builder.Timelines.FindUse(_builder.Hero, key, tags).Should().Be(Name);
        _builder.Timelines.FindUse(_builder.Hero, button, tags).Should().BeEmpty("nothing accepts a button");
        _builder.Timelines.FindUse(_builder.Hero, _builder.Innkeeper, tags).Should().BeEmpty("the talk has no Use event");
    }

    [Fact]
    public void BindsANamedEntityWithoutBeingGivenIt()
    {
        Build(UseDoor());

        _builder.Start();
        _builder.Play(Frame);

        TimelinePlay play = _builder.Timelines.Find(_builder.Hero)!;
        play.Entities.Should().Equal(_builder.Hero, _builder.Door, _builder.Innkeeper, _builder.Key);
    }

    [Fact]
    public void PlaysOnFromASaveWithItsTarget()
    {
        string lanes = PlayLane("Actor", Plays("Reach.slclip", 0, 0.5f), Plays("Open.slclip", 0.5f, 1));
        Build(Timeline(EventLane("Actor", Event(CompiledTimeline.UseEvent, 1.2f)), lanes));
        _builder.Start();
        _builder.Play(Frame, 22);
        byte[] save = _builder.Manager.Save();
        _builder.Timelines.Stop(_builder.Hero);
        _builder.Play(Frame);

        _builder.Manager.Load(save);
        _builder.Play(Frame, 20);

        _builder.Used.Should().ContainSingle().Which.Target.Should().Be(_builder.Door);
    }

    [Fact]
    public void ACutEasesTheLookAndTheReachOut()
    {
        ReachPoint point = new ReachPoint();
        point.Point = new Vector3(0, 1.2f, 0);
        _builder.WithReach().WithReachPoint(point);
        string look = Clip("look", 0, 1, "\"target\": " + Place("Door", TimelinePlace.Reach));
        Build(Timeline(Lane("Actor", "look", look), Lane("Actor", "reach", Reach())));
        _builder.Start();
        _builder.Play(Frame, 3);

        _builder.Timelines.Cut(_builder.Hero).Should().BeTrue();
        List<float> looks = new List<float>();
        List<float> reaches = new List<float>();
        for (int frame = 0; frame < 8; frame++)
        {
            _builder.Play(Frame);
            looks.Add(Weight(AnimationTargets.Look));
            reaches.Add(Weight(Limb));
        }

        looks[0].Should().BeApproximately(1 - (Frame / 0.2f), 1e-4f);
        reaches[0].Should().BeApproximately(1 - (Frame / 0.2f), 1e-4f);
        reaches.Should().BeInDescendingOrder();
        reaches[4].Should().BeGreaterThan(0, "it eases out over 0.2 s");
        reaches[reaches.Count - 1].Should().Be(0);
        looks[looks.Count - 1].Should().Be(0);
    }

    [Fact]
    public void ATargetDestroyedMidReachEasesTheReachOutFromWhereItWas()
    {
        ReachPoint point = new ReachPoint();
        point.Point = new Vector3(0, 1.2f, 0);
        _builder.WithReach().WithReachPoint(point);
        Build(Timeline(Lane("Actor", "reach", Reach())));
        _builder.Start();
        _builder.Play(Frame, 3);
        _builder.HeroInstance.Inputs.TryGetTarget(Limb, out RigTarget reaching);

        _builder.Destroy(_builder.Door);
        _builder.Play(Frame);

        _builder.HeroInstance.Inputs.TryGetTarget(Limb, out RigTarget easing).Should().BeTrue();
        easing.Position.Should().BeApproximately(reaching.Position, 1e-4f);
        easing.Weight.Should().BeApproximately(1 - (Frame / 0.2f), 1e-4f);
    }

    [Fact]
    public void FindsThePlacesItsClipsNameOnAnEntity()
    {
        Build(UseDoor());

        _builder.Timelines.TryPlace(_builder.Door, "", out AnimationTarget door).Should().BeTrue();
        _builder.Timelines.TryPlace(_builder.Door, "Handle", out AnimationTarget handle).Should().BeTrue();
        _builder.Timelines.TryPlace(_builder.Hero, "arm_l", out AnimationTarget arm).Should().BeTrue();

        door.Position.Should().Be(new Vector3(1, 0, 0));
        handle.Position.Should().BeApproximately(new Vector3(1, 1, 0.5f), 1e-6f);
        arm.HasRotation.Should().BeTrue();
        _builder.Timelines.TryPlace(_builder.Door, "Nowhere", out _).Should().BeFalse();
    }

    [Fact]
    public void PlaysATimelineAChangedSetupAddsOnceItsActorsAreMadeAgain()
    {
        Build(UseDoor());

        _builder.WithTimeline("Use.Lever", Timeline(PlayLane("Actor", Plays("Swing.slclip", 0, 1))));
        _builder.ChangeSetup();
        _builder.Play(Frame);
        _builder.Start("Use.Lever");
        _builder.Play(Frame, 2);

        _builder.Timelines.Find(_builder.Hero)!.Timeline.Name.Should().Be("Use.Lever");
        _builder.IsPlaying(_builder.Hero, "Swing.slclip").Should().BeTrue();
    }

    /// <summary>How much the Hero's procedural target of the name counts this frame, 0 for none.</summary>
    private float Weight(string target)
    {
        RigTarget found;
        if (!_builder.HeroInstance.Inputs.TryGetTarget(target, out found))
        {
            return 0;
        }

        return found.Weight;
    }

    /// <summary>An entity carrying the tag in the game's tag table, as an interactable carries its kind.</summary>
    private Entity Carrying(string kind)
    {
        Entity entity = _builder.Manager.Place(Vector3.Zero);
        Tag tag = _builder.Manager.Tags.Get(kind);
        _builder.Manager.EntityTags.Grant(entity, tag);
        return entity;
    }

    /// <summary>The length of the Hero's left arm, from its spine to its hand, with a reach.</summary>
    private static float LimbLength
    {
        get
        {
            return MathF.Sqrt(0.08f) + 0.5f;
        }
    }

    private static ReachPoint Point(Vector3 point, Vector3 face, bool twoSided, float span = 0)
    {
        ReachPoint reach = new ReachPoint();
        reach.Point = point;
        reach.Face = face;
        reach.TwoSided = twoSided;
        reach.Span = span;
        return reach;
    }

    [Fact]
    public void ATimelineFileGivesARegisteredBlockItsData()
    {
        TimelineFile file = ReadWithSeat(TimelineOf("", "\"seat\": { \"binding\": \"Door\", \"height\": 0.45 }", UseDoorLane()));
        TimelineFile plain = ReadWithSeat(UseDoor());

        SeatBlock seat = file.FindBlock(SeatBlock.Name).Should().BeOfType<SeatBlock>().Subject;
        seat.Binding.Should().Be("Door");
        seat.Height.Should().Be(0.45f);
        plain.FindBlock(SeatBlock.Name).Should().BeNull();
        CompiledTimeline.Compile("Use", file, FullBody, NoNodes).FindBlock(SeatBlock.Name).Should().BeSameAs(seat);
    }

    [Fact]
    public void ABlockTellsWhatIsWrongWithItInItsTimeline()
    {
        TimelineFile file = ReadWithSeat(TimelineOf("", "\"seat\": { \"binding\": \"Actor\" }", UseDoorLane()));

        CompiledTimeline compiled = CompiledTimeline.Compile("Use", file, FullBody, NoNodes);

        compiled.Problems.Should().ContainSingle().Which.Text.Should().Be("Its seat is its player.");
    }

    [Fact]
    public void RegisteringABlockUnderANameTheTimelineReadsItselfIsRefused()
    {
        AnimationTypes types = new();
        types.RegisterTimelineBlock(SeatBlock.Name, SeatBlock.Create);

        Action lanes = () => types.RegisterTimelineBlock("lanes", SeatBlock.Create);
        Action twice = () => types.RegisterTimelineBlock(SeatBlock.Name, SeatBlock.Create);

        lanes.Should().Throw<InvalidOperationException>().WithMessage("*lanes*");
        twice.Should().Throw<InvalidOperationException>().WithMessage("*seat*twice*");
    }

    [Fact]
    public void AClipFindsAPlaceAFinderKnowsWithoutFallingBack()
    {
        _builder.WithReach().WithExtension(static animation => animation.Types.RegisterTimelineBlock(SeatBlock.Name, SeatBlock.Create));
        string reach = Clip("reach", 0, 1, "\"limb\": \"Arm.Left\", \"target\": " + Place("Door", SeatFinder.Seat));
        Build(TimelineOf("", "\"seat\": { \"height\": 0.45 }", Lane("Actor", "reach", reach)));
        _builder.Timelines.AddFinder(new SeatFinder(_builder.Manager.Transforms));
        _builder.Start();

        _builder.Play(Frame, 3);

        _builder.HeroInstance.Inputs.TryGetTarget(Limb, out RigTarget target).Should().BeTrue();
        _builder.HeroInstance.Inputs.ToWorld(target.Position).Should().BeApproximately(new Vector3(1, 0.45f, 0), 1e-4f, "the seat over the door's origin, as high as its timeline says");
        _builder.Manager.Told().Should().NotContain(SeatFinder.Seat, "a place a finder knows is no place to fall back from");
    }

    [Fact]
    public void AFinderIsToldWhatIsAskedForByWhomAndForWhichTimeline()
    {
        _builder.WithReach();
        Build(Timeline(Lane("Actor", "reach", Reach())));
        SeatFinder finder = new(_builder.Manager.Transforms);
        _builder.Timelines.AddFinder(finder);
        _builder.Start();

        _builder.Play(Frame, 2);
        _builder.Timelines.TryPlace(_builder.Door, "Handle", out _).Should().BeTrue();

        finder.Asked.Should().Contain(ask => ask.Name == TimelinePlace.Reach, "the reach is asked for each frame it plays");
        PlaceAsk asked = finder.Asked.Find(ask => ask.Name == TimelinePlace.Reach);
        asked.Entity.Should().Be(_builder.Door);
        asked.User.Should().Be(_builder.Hero);
        asked.Timeline!.Name.Should().Be(Name);
        PlaceAsk plain = finder.Asked[^1];
        plain.Name.Should().Be("Handle");
        plain.User.Should().Be(Entity.None);
        plain.Timeline.Should().BeNull();
    }

    [Fact]
    public void AFinderAskedFirstCanFindABetterPlaceForANameTheAnimationKnows()
    {
        _builder.WithReach();
        Build(Timeline(Lane("Actor", "reach", Reach())));
        _builder.Timelines.AddFinder(new SeatFinder(_builder.Manager.Transforms, reachHeight: 1.2f));
        _builder.Start();

        _builder.Play(Frame, 3);

        _builder.HeroInstance.Inputs.TryGetTarget(Limb, out RigTarget target).Should().BeTrue();
        _builder.HeroInstance.Inputs.ToWorld(target.Position).Should().BeApproximately(new Vector3(1, 1.2f, 0), 1e-4f);
    }

    [Fact]
    public void AFinderThatFindsNothingLeavesThePlaceToTheAnimation()
    {
        _builder.WithReach();
        Build(Timeline(Lane("Actor", "reach", Reach())));
        _builder.Timelines.AddFinder(new SeatFinder(_builder.Manager.Transforms));
        _builder.Start();

        _builder.Play(Frame, 3);

        _builder.HeroInstance.Inputs.TryGetTarget(Limb, out RigTarget target).Should().BeTrue();
        _builder.HeroInstance.Inputs.ToWorld(target.Position).Should().BeApproximately(new Vector3(1, 0, 0), 1e-4f, "the door's origin, as it has no reach point");
    }

    [Fact]
    public void TheNewestFinderIsAskedFirstAndOneTakenAwayIsAskedNoMore()
    {
        _builder.WithReach();
        Build(Timeline(Lane("Actor", "reach", Reach())));
        SeatFinder newest = new(_builder.Manager.Transforms, reachHeight: 1.5f);
        _builder.Timelines.AddFinder(new SeatFinder(_builder.Manager.Transforms, reachHeight: 1.2f));
        _builder.Timelines.AddFinder(newest);

        _builder.Timelines.TryPlace(_builder.Door, TimelinePlace.Reach, out AnimationTarget first).Should().BeTrue();
        _builder.Timelines.RemoveFinder(newest).Should().BeTrue();
        _builder.Timelines.TryPlace(_builder.Door, TimelinePlace.Reach, out AnimationTarget then).Should().BeTrue();

        first.Position.Y.Should().BeApproximately(1.5f, 1e-5f);
        then.Position.Y.Should().BeApproximately(1.2f, 1e-5f);
        _builder.Timelines.RemoveFinder(newest).Should().BeFalse();
    }

    /// <summary>The timeline's JSON read with the seat block registered, which must read without problems.</summary>
    private static TimelineFile ReadWithSeat(string json)
    {
        TagRegistry tags = new();
        AnimationTypes types = new();
        types.RegisterTimelineBlock(SeatBlock.Name, SeatBlock.Create);
        AnimationReader reader = new("Test", tags, new RuleTypes(tags), types);
        using System.Text.Json.JsonDocument document = System.Text.Json.JsonDocument.Parse(json);
        TimelineFile file = new();
        file.Read(document.RootElement, reader);
        reader.Problems.Should().BeEmpty();
        return file;
    }

    /// <summary>The Hero's left arm reaching for the Door's Reach for a second, with the fields added.</summary>
    private static string Reach(string fields = "")
    {
        return Clip("reach", 0, 1, "\"limb\": \"Arm.Left\", \"target\": " + Place("Door", TimelinePlace.Reach) + fields);
    }

    /// <summary>A timeline that uses its target, a kind of <paramref name="accepts"/>.</summary>
    private static string Using(string accepts)
    {
        return TimelineOf(accepts, "", EventLane("Actor", Event(CompiledTimeline.UseEvent, 0.2f)));
    }

    /// <summary>The hero reaches for half a second and opens for a second.</summary>
    private static string UseDoorLane()
    {
        return PlayLane("Actor", Plays("Reach.slclip", 0, 0.5f), Plays("Open.slclip", 0.5f, 1));
    }

    private static string UseDoor()
    {
        return Timeline(UseDoorLane());
    }

    private void Build(string timeline)
    {
        _builder.WithTimeline(Name, timeline).Build();
    }

    [Fact]
    public void RefusesATimelineForWhatHasNoAnimator()
    {
        Build(UseDoor());

        _builder.Timelines.Play(_builder.Door, Name, _builder.Key);
        _builder.Play(Frame);

        _builder.Timelines.GetStatus(_builder.Door, Name).Should().Be(TimelineStatusType.Refused, "it would wait for ever");
    }

    [Fact]
    public void RefusesATimelineForAnActorWhoseFilesCannotBeRead()
    {
        Build(UseDoor());
        Entity ghost = _builder.Manager.Actor(AnimationManagerTestsBuilder.Plays("Missing.glb", "Missing.glb"), null, 9);

        _builder.Timelines.Play(ghost, Name, _builder.Door);
        _builder.Play(Frame);

        _builder.Timelines.GetStatus(ghost, Name).Should().Be(TimelineStatusType.Refused);
    }

    [Fact]
    public void LooksAtAJointOfAnActorWhereItsParentsScalePutsIt()
    {
        string look = Clip("look", 0, 1, "\"target\": " + Place("Innkeeper", "spine"));
        Build(Timeline(Lane("Actor", "look", look)));
        Entity stage = _builder.Manager.Place(AnimationManagerTestsBuilder.At(Vector3.Zero, Quaternion.Identity, 2), 9);
        _builder.Manager.Transforms.SetParent(_builder.Innkeeper, stage);
        _builder.Manager.Transforms.UpdateWorld();
        _builder.Start();

        _builder.Play(0.05f, 2);

        Vector3 seen;
        Quaternion turned;
        _builder.Animation.Animators.TryGetJoint(_builder.Innkeeper, "spine", out seen, out turned).Should().BeTrue();
        _builder.HeroInstance.Inputs.TryGetTarget(AnimationTargets.Look, out RigTarget target).Should().BeTrue();
        target.Position.Should().BeApproximately(seen, 1e-3f);
    }

    /// <summary>A timeline compiled for no setup, its Lead the player, its Other and Third given by name.</summary>
    private static CompiledTimeline CompileGiven(string fields, params string[] lanes)
    {
        string json = "{ \"bindings\": [ { \"name\": \"Lead\", \"source\": \"player\" }, { \"name\": \"Other\" }, { \"name\": \"Third\" } ], \"lanes\": [ " + string.Join(", ", lanes) + " ]";
        if (fields.Length > 0)
        {
            json += ", " + fields;
        }

        TimelineFile file = ReadTimeline(json + " }");
        return CompiledTimeline.Compile("Act", file, null, null);
    }
}
