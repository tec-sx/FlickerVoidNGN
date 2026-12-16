using System;
using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation.Animators;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Logic;
using Straylight.Framework.Gameplay.Animation.Tests.Frames;

namespace Straylight.Framework.Gameplay.Animation.Tests.Logic;

public sealed class ActorLogicTests : IDisposable
{
    private const string Machine = ActorLogicTestsBuilder.Machine;
    private const string Drunk = "Status.Drunk";

    private readonly ActorLogicTestsBuilder _builder = new ActorLogicTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void EntersTheFirstStateOnTheFirstFramePlayingItsMotionsEntry()
    {
        _builder.WithState("Idle").WithState("Walk").WithMotion("Idle", "Idle", "Idle.slclip").Build();

        _builder.Play(0.1f);

        _builder.Logic.GetState(Machine).Should().Be("Idle");
        _builder.Logic.GetPlaying(Machine).Should().Be("Idle");
        _builder.IsPlaying("FullBody", "Idle.slclip").Should().BeTrue();
    }

    [Fact]
    public void EntersTheStateTheMachineNamesAsItsEntry()
    {
        _builder.WithState("Idle").WithState("Walk").WithEntryState("Walk").WithMotion("Walk", "Walk", "Walk.slclip").Build();

        _builder.Play(0.1f);

        _builder.Logic.GetState(Machine).Should().Be("Walk");
    }

    [Fact]
    public void PlaysTheFileAStateNamesStraight()
    {
        _builder.WithState("Wave", """{ "plays": "Wave.slclip" }""").Build();

        _builder.Play(0.1f);

        _builder.Logic.GetPlaying(Machine).Should().Be("Wave.slclip");
        _builder.IsPlaying("FullBody", "Wave.slclip").Should().BeTrue();
    }

    [Fact]
    public void TakesATransitionOnceItsConditionsHold()
    {
        _builder.WithState("Idle").WithState("Walk").WithTransition("Idle", "Walk", ActorLogicTestsBuilder.Faster(0.5f));
        _builder.WithMotion("Idle", "Idle", "Idle.slclip").WithMotion("Walk", "Walk", "Walk.slclip").Build();
        _builder.Play(0.1f);

        _builder.Play(0.1f);
        _builder.Logic.GetState(Machine).Should().Be("Idle", "the actor stands still");

        _builder.SetParameter("Speed", 1);
        _builder.Play(0.1f);
        _builder.Logic.GetState(Machine).Should().Be("Walk");
        _builder.IsPlaying("FullBody", "Walk.slclip").Should().BeTrue();
    }

    [Fact]
    public void TakesATransitionWhoseInvertedConditionDoesNotHold()
    {
        string slow = "{ \"type\": \"parameter\", \"parameter\": \"Speed\", \"compare\": \"greater\", \"value\": 0.5, \"invert\": true }";
        _builder.WithState("Walk").WithState("Idle").WithTransition("Walk", "Idle", slow);
        _builder.WithMotion("Idle", "Idle", "Idle.slclip").WithMotion("Walk", "Walk", "Walk.slclip").Build();
        _builder.SetParameter("Speed", 1);
        _builder.Play(0.1f);

        _builder.Play(0.1f);
        _builder.Logic.GetState(Machine).Should().Be("Walk", "the actor is not slow");

        _builder.SetParameter("Speed", 0);
        _builder.Play(0.1f);
        _builder.Logic.GetState(Machine).Should().Be("Idle");
    }

    [Fact]
    public void WaitsForTheConditionsToHoldForTheTransitionsHeldFor()
    {
        _builder.WithState("Idle").WithState("Walk");
        _builder.WithTransition("""{ "from": "Idle", "to": "Walk", "heldFor": 0.25, "conditions": [ """ + ActorLogicTestsBuilder.Faster(0.5f) + " ] }").Build();
        _builder.Play(0.1f);
        _builder.SetParameter("Speed", 1);

        _builder.Play(0.1f, frames: 2);
        _builder.Logic.GetState(Machine).Should().Be("Idle");

        _builder.Play(0.1f);
        _builder.Logic.GetState(Machine).Should().Be("Walk");
    }

    [Fact]
    public void CountsTheHeldTimeAgainWhenTheConditionsStopHolding()
    {
        _builder.WithState("Idle").WithState("Walk");
        _builder.WithTransition("""{ "from": "Idle", "to": "Walk", "heldFor": 0.25, "conditions": [ """ + ActorLogicTestsBuilder.Faster(0.5f) + " ] }").Build();
        _builder.Play(0.1f);
        _builder.SetParameter("Speed", 1);
        _builder.Play(0.1f, frames: 2);

        _builder.SetParameter("Speed", 0);
        _builder.Play(0.1f);
        _builder.SetParameter("Speed", 1);
        _builder.Play(0.1f, frames: 2);

        _builder.Logic.GetState(Machine).Should().Be("Idle");
    }

    [Fact]
    public void TakesTheHighestPriorityTransitionFirstThenTheFilesOrder()
    {
        _builder.WithState("Idle").WithState("Walk").WithState("Run").WithState("Jump");
        _builder.WithTransition("Idle", "Walk").WithTransition("Idle", "Run");
        _builder.WithTransition("""{ "from": "Idle", "to": "Jump", "priority": 1 }""").Build();

        _builder.Play(0.1f, frames: 2);

        _builder.Logic.GetState(Machine).Should().Be("Jump");
    }

    [Fact]
    public void LeavesEveryStateOfAGroupAndAnyStateForNoName()
    {
        _builder.WithState("Idle").WithState("Walk").WithState("Fall").WithState("Dead").WithGroup("Ground", "Idle", "Walk");
        _builder.WithTransition("Idle", "Walk", ActorLogicTestsBuilder.Faster(0.5f));
        _builder.WithTransition("Ground", "Fall", ActorLogicTestsBuilder.HasTag("Status.Falling"));
        _builder.WithTransition("", "Dead", """{ "type": "fact", "fact": "Hero.Dead" }""").Build();
        _builder.Play(0.1f);
        _builder.SetParameter("Speed", 1);
        _builder.Play(0.1f);

        _builder.GrantTags("Status.Falling");
        _builder.Play(0.1f);
        _builder.Logic.GetState(Machine).Should().Be("Fall", "Walk is on the ground");

        _builder.SetFact("Hero.Dead");
        _builder.Play(0.1f);
        _builder.Logic.GetState(Machine).Should().Be("Dead");
    }

    [Fact]
    public void PicksTheEntryForTheTagsTheGameGrantsTheActorAndPicksAgainWhenTheyChange()
    {
        _builder.WithState("Walk").WithMotion("Walk", "Walk", "Walk.slclip").WithMotion("Walk", "Drunk Walk", "Drunk Walk.slclip", Drunk).Build();
        _builder.Play(0.1f);
        _builder.Logic.GetPlaying(Machine).Should().Be("Walk");

        _builder.GrantTags(Drunk);
        _builder.Play(0.1f);
        _builder.Logic.GetPlaying(Machine).Should().Be("Drunk Walk", "a drunk modifier grants the tag");
        _builder.IsPlaying("FullBody", "Drunk Walk.slclip").Should().BeTrue();

        _builder.GrantTags();
        _builder.Play(0.1f);
        _builder.Logic.GetPlaying(Machine).Should().Be("Walk");
    }

    [Fact]
    public void PicksFromTheMapTheGamePushedOverTheActorsOwnBetweenEntriesOfAsManyTags()
    {
        _builder.WithState("Walk").WithMotion("Walk", "Walk", "Walk.slclip").WithMotion("Walk", "Drunk Walk", "Drunk Walk.slclip", Drunk);
        _builder.WithPushedMap("Sword.slmotions", "Walk", "Sword Walk", "Idle.slclip").Build();
        _builder.Play(0.1f);
        _builder.Logic.GetPlaying(Machine).Should().Be("Sword Walk");

        _builder.GrantTags(Drunk);
        _builder.Play(0.1f);
        _builder.Logic.GetPlaying(Machine).Should().Be("Drunk Walk", "it holds more tags");

        _builder.GrantTags();
        _builder.PopMaps();
        _builder.Play(0.1f);
        _builder.Logic.GetPlaying(Machine).Should().Be("Walk");
    }

    [Fact]
    public void PlaysTheTransitionBetweenMotionsFirstThenTheEntry()
    {
        _builder.WithState("Idle").WithState("Walk").WithTransition("Idle", "Walk", ActorLogicTestsBuilder.Faster(0.5f));
        _builder.WithMotion("Idle", "Idle", "Idle.slclip").WithMotion("Walk", "Walk", "Walk.slclip");
        _builder.WithMotionTransition("Idle", "Walk", "Start.slclip").Build();
        _builder.Play(0.1f);
        _builder.SetParameter("Speed", 1);

        _builder.Play(0.1f);
        _builder.Logic.GetPlaying(Machine).Should().Be("Start.slclip");
        _builder.IsPlaying("FullBody", "Start.slclip").Should().BeTrue();

        _builder.Play(0.1f, frames: 5);
        _builder.Logic.GetPlaying(Machine).Should().Be("Walk");
        _builder.IsPlaying("FullBody", "Walk.slclip").Should().BeTrue();
    }

    [Fact]
    public void QueuesTransitionsUntilAQueuingStatesPlayIsDone()
    {
        _builder.WithState("Wave", """{ "plays": "Wave.slclip", "whenBusy": "queue" }""").WithState("Idle");
        _builder.WithTransition("Wave", "Idle").Build();

        _builder.Play(0.1f, frames: 8);
        _builder.Logic.GetState(Machine).Should().Be("Wave");

        _builder.Play(0.1f, frames: 4);
        _builder.Logic.GetState(Machine).Should().Be("Idle");
    }

    [Fact]
    public void LeavesWhenItsPlayIsDoneOnTheDoneCondition()
    {
        _builder.WithState("Stop", """{ "plays": "Stop.slclip" }""").WithState("Idle");
        _builder.WithTransition("Stop", "Idle", ActorLogicTestsBuilder.Done()).Build();

        _builder.Play(0.1f, frames: 2);
        _builder.Logic.GetState(Machine).Should().Be("Stop");

        _builder.Play(0.1f, frames: 3);
        _builder.Logic.GetState(Machine).Should().Be("Idle");
    }

    [Fact]
    public void LeavesTheMachinesScopeToItAndPlaysWhatTheAnimatorAsksInTheOthers()
    {
        _builder.WithState("Idle").WithMotion("Idle", "Idle", "Idle.slclip");
        _builder.WithPlays("FullBody", "Walk.slclip").WithPlays("UpperBody", "Wave.slclip").Build();

        _builder.Play(0.1f, frames: 2);

        _builder.IsPlaying("FullBody", "Idle.slclip").Should().BeTrue();
        _builder.IsPlaying("UpperBody", "Wave.slclip").Should().BeTrue();
    }

    [Fact]
    public void RunsAMachineInEachOfItsScopes()
    {
        string gestures = """
            "states": { "Rest": {}, "Wave": { "plays": "Wave.slclip" } },
            "transitions": [ { "from": "Rest", "to": "Wave", "conditions": [ { "type": "animationTag", "tag": "Gesture.Wave" } ] } ]
            """;
        _builder.WithState("Idle").WithMotion("Idle", "Idle", "Idle.slclip").WithUpperMachine(gestures).Build();
        _builder.Play(0.1f);

        _builder.GrantTags("Gesture.Wave");
        _builder.Play(0.1f);

        _builder.Logic.GetState(ActorLogicTestsBuilder.Upper).Should().Be("Wave");
        _builder.IsPlaying("UpperBody", "Wave.slclip").Should().BeTrue();
        _builder.IsPlaying("FullBody", "Idle.slclip").Should().BeTrue();
    }

    [Fact]
    public void FillsABoundParameterRemappedThroughItsCurve()
    {
        string gaitParameter = """
            { "default": -1, "binding": { "from": "Mover.Gait", "remap": { "from": [0, 10], "to": [0, 1] }, "curve": [ [0, 0], [0.5, 2], [1, 3] ] } }
            """;
        _builder.WithState("Idle").WithParameter("Gait", gaitParameter).Build();
        float gait = 5;
        _builder.Animation.Bindings.Add("Mover.Gait", entity => gait);

        _builder.Play(0.1f);
        _builder.Instance.GetParameter("Gait").Should().BeApproximately(2, 1e-5f);

        gait = 20;
        _builder.Play(0.1f);
        _builder.Instance.GetParameter("Gait").Should().BeApproximately(3, 1e-5f, "the remap holds the source within its range");
    }

    [Fact]
    public void SmoothsABoundParameterTowardItsSource()
    {
        _builder.WithState("Idle").WithParameter("Gait", """{ "binding": { "from": "Mover.Gait", "smoothing": 0.1 } }""").Build();
        float gait = 0;
        _builder.Animation.Bindings.Add("Mover.Gait", entity => gait);
        _builder.Play(0.1f);

        gait = 1;
        _builder.Play(0.1f);

        float expected = 1 - MathF.Exp(-1);
        _builder.Instance.GetParameter("Gait").Should().BeApproximately(expected, 1e-4f);
    }

    [Fact]
    public void StartsAParameterAtItsDefaultAndBindsTheMeasuredMotion()
    {
        _builder.WithState("Idle");
        _builder.WithParameter("Mood", """{ "default": 0.5 }""");
        _builder.WithParameter("Pace", "{ \"binding\": { \"from\": \"" + AnimationBindings.MotionSpeed + "\" } }").Build();
        _builder.Play(0.1f);

        Transform moved = AnimationManagerTestsBuilder.At(new Vector3(0, 0, 1), Quaternion.Identity);
        _builder.Manager.Transforms.SetLocal(_builder.Hero, moved);
        _builder.Play(0.1f);

        _builder.Instance.GetParameter("Mood").Should().Be(0.5f);
        _builder.Instance.GetParameter("Pace").Should().BeApproximately(_builder.Instance.GetParameter(AnimatorDescription.SpeedParameter), 1e-5f);
        _builder.Instance.GetParameter("Pace").Should().BeGreaterThan(0);
    }

    [Fact]
    public void LetsTheValuesTheGameSetsWinOverBindings()
    {
        _builder.WithState("Idle").WithParameter("Gait", """{ "binding": { "from": "Mover.Gait" } }""").Build();
        _builder.Animation.Bindings.Add("Mover.Gait", entity => 1);
        _builder.SetParameter("Gait", 4);

        _builder.Play(0.1f);

        _builder.Instance.GetParameter("Gait").Should().Be(4);
    }

    [Fact]
    public void GivesABoundParameterBackToItsBindingOnceTheGameClearsIt()
    {
        _builder.WithState("Idle").WithParameter("Gait", """{ "binding": { "from": "Mover.Gait" } }""").Build();
        _builder.Animation.Bindings.Add("Mover.Gait", entity => 1);
        _builder.SetParameter("Gait", 4);
        _builder.Play(0.1f);

        _builder.Animation.Animators.ClearParameter(_builder.Hero, "Gait").Should().BeTrue();
        _builder.Play(0.1f);

        _builder.Instance.GetParameter("Gait").Should().Be(1);
    }

    [Fact]
    public void PutsTheMachinesBackAsASnapshotHoldsThem()
    {
        _builder.WithState("Idle").WithState("Walk").WithTransition("Idle", "Walk", ActorLogicTestsBuilder.Faster(0.5f));
        _builder.WithMotion("Idle", "Idle", "Idle.slclip").WithMotion("Walk", "Walk", "Walk.slclip").Build();
        _builder.Play(0.1f);
        LogicSnapshot standing = _builder.Logic.Snapshot();
        PoseGraphSnapshot pose = _builder.Instance.Snapshot();
        _builder.SetParameter("Speed", 1);
        _builder.Play(0.1f);

        _builder.SetParameter("Speed", 0);
        _builder.Logic.Restore(standing);
        _builder.Instance.Restore(pose);
        _builder.Play(0.1f);

        _builder.Logic.GetState(Machine).Should().Be("Idle");
        _builder.Logic.GetPlaying(Machine).Should().Be("Idle");
        _builder.IsPlaying("FullBody", "Idle.slclip").Should().BeTrue();
    }

    [Fact]
    public void PlaysOnFromASaveWhereItLeftTheMachinesAndTheScopes()
    {
        _builder.WithState("Idle").WithState("Walk").WithTransition("Idle", "Walk", ActorLogicTestsBuilder.Faster(0.5f));
        _builder.WithParameter("Gait", """{ "binding": { "from": "Mover.Gait", "smoothing": 0.5 } }""");
        _builder.WithMotion("Idle", "Idle", "Idle.slclip").WithMotion("Walk", "Walk", "Walk.slclip").WithPlays("UpperBody", "Wave.slclip").Build();
        float gait = 1;
        _builder.Animation.Bindings.Add("Mover.Gait", entity => gait);
        _builder.Play(0.1f);
        _builder.SetParameter("Speed", 1);
        _builder.Play(0.1f, frames: 3);
        SavedAnimation written = _builder.Animation.Animators.Save(_builder.Hero)!;
        byte[] save = _builder.Manager.Save();
        float gaitThen = _builder.Instance.GetParameter("Gait");
        float bodyTime = _builder.Instance.GetPlayState("FullBody").Time;
        _builder.SetParameter("Speed", 0);
        AnimatorDescription description = _builder.Animation.Animators.GetDescription(_builder.Hero);
        description.Plays.Clear();
        _builder.Play(0.1f, frames: 4);

        description.Plays["UpperBody"] = "Wave.slclip";
        _builder.Manager.Load(save);
        gait = gaitThen;
        _builder.Play(0);

        written.Scopes["FullBody"].Plays.Should().Be("Walk.slclip");
        written.Scopes["UpperBody"].Time.Should().BeApproximately(0.4f, 1e-5f);
        _builder.Instance.GetParameter("Speed").Should().Be(1, "the speed the game set is saved with the animator");
        _builder.Logic.GetState(Machine).Should().Be("Walk");
        _builder.IsPlaying("FullBody", "Walk.slclip").Should().BeTrue();
        _builder.IsPlaying("UpperBody", "Wave.slclip").Should().BeTrue();
        _builder.Instance.GetPlayState("UpperBody").Time.Should().BeApproximately(0.4f, 1e-5f, "the wave plays on from where it was saved, not from its start");
        _builder.Instance.GetPlayState("FullBody").Time.Should().BeApproximately(bodyTime, 1e-5f);
    }

    [Fact]
    public void PlaysTheTimelineAnEntryNamesAndIsDoneOnceItEnds()
    {
        _builder.WithState("Use").WithState("Idle").WithMotion("Idle", "Idle", "Idle.slclip").WithTimelineMotion("Use", "Use_Door", "Use.Door", 0.5f);
        _builder.WithTransition("Use", "Idle", ActorLogicTestsBuilder.Done()).Build();

        _builder.Play(0.1f, frames: 3);

        _builder.Logic.GetState(Machine).Should().Be("Use");
        _builder.Logic.GetPlaying(Machine).Should().Be("Use_Door");
        _builder.PlayingTimeline.Should().Be("Use.Door");
        _builder.IsPlaying("FullBody", "Wave.slclip").Should().BeTrue();

        _builder.Play(0.1f, frames: 5);

        _builder.Logic.GetState(Machine).Should().Be("Idle");
        _builder.IsPlaying("FullBody", "Idle.slclip").Should().BeTrue();
    }

    [Fact]
    public void CutsTheTimelineOfAnEntryWhenItsStateIsLeft()
    {
        _builder.WithState("Use").WithState("Idle").WithMotion("Idle", "Idle", "Idle.slclip").WithTimelineMotion("Use", "Use_Door", "Use.Door", 2);
        _builder.WithTransition("Use", "Idle", ActorLogicTestsBuilder.HasTag("Stop")).Build();
        _builder.Play(0.1f, frames: 2);

        _builder.GrantTags("Stop");
        _builder.Play(0.1f);

        _builder.Logic.GetState(Machine).Should().Be("Idle");
        _builder.PlayingTimeline.Should().BeEmpty();
        _builder.IsPlaying("FullBody", "Idle.slclip").Should().BeTrue();
    }

    [Fact]
    public void CutsTheTimelineOfAnEntryWhenTheTagsPickAnother()
    {
        _builder.WithState("Use").WithMotion("Use", "Use_Drunk", "Drunk Walk.slclip", Drunk).WithTimelineMotion("Use", "Use_Door", "Use.Door", 2).Build();
        _builder.Play(0.1f, frames: 2);

        _builder.GrantTags(Drunk);
        _builder.Play(0.1f);

        _builder.Logic.GetPlaying(Machine).Should().Be("Use_Drunk");
        _builder.PlayingTimeline.Should().BeEmpty();
        _builder.IsPlaying("FullBody", "Drunk Walk.slclip").Should().BeTrue();
    }

    [Fact]
    public void WaitsForAnEntrysTimelineAgainAfterALoad()
    {
        _builder.WithState("Use").WithState("Idle").WithMotion("Idle", "Idle", "Idle.slclip").WithTimelineMotion("Use", "Use_Door", "Use.Door", 0.5f);
        _builder.WithTransition("Use", "Idle", ActorLogicTestsBuilder.Done()).Build();
        _builder.Play(0.1f, frames: 3);
        byte[] save = _builder.Manager.Save();
        _builder.Play(0.1f, frames: 5);

        _builder.Manager.Load(save);
        _builder.Play(0.1f);

        _builder.Logic.GetState(Machine).Should().Be("Use");
        _builder.PlayingTimeline.Should().Be("Use.Door");

        _builder.Play(0.1f, frames: 4);

        _builder.Logic.GetState(Machine).Should().Be("Idle");
    }
}
