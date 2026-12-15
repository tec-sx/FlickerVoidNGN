using System;
using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation.Animators;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Logic;
using Straylight.Framework.Gameplay.Animation.Tests.Frames;

namespace Straylight.Framework.Gameplay.Animation.Tests.Logic;

public sealed class CharacterLogicTests : IDisposable
{
    private const string Machine = CharacterLogicTestsBuilder.Machine;
    private const string Drunk = "Status.Drunk";

    private readonly CharacterLogicTestsBuilder _builder = new CharacterLogicTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void EntersTheFirstStateOnTheFirstFramePlayingItsMotionsEntry()
    {
        _builder.WithState("Idle").WithState("Walk").WithMotion("Idle", "Idle", "Idle.fvclip").Build();

        _builder.Play(0.1f);

        _builder.Logic.GetState(Machine).Should().Be("Idle");
        _builder.Logic.GetPlaying(Machine).Should().Be("Idle");
        _builder.IsPlaying("FullBody", "Idle.fvclip").Should().BeTrue();
    }

    [Fact]
    public void EntersTheStateTheMachineNamesAsItsEntry()
    {
        _builder.WithState("Idle").WithState("Walk").WithEntryState("Walk").WithMotion("Walk", "Walk", "Walk.fvclip").Build();

        _builder.Play(0.1f);

        _builder.Logic.GetState(Machine).Should().Be("Walk");
    }

    [Fact]
    public void PlaysTheFileAStateNamesStraight()
    {
        _builder.WithState("Wave", """{ "plays": "Wave.fvclip" }""").Build();

        _builder.Play(0.1f);

        _builder.Logic.GetPlaying(Machine).Should().Be("Wave.fvclip");
        _builder.IsPlaying("FullBody", "Wave.fvclip").Should().BeTrue();
    }

    [Fact]
    public void TakesATransitionOnceItsConditionsHold()
    {
        _builder.WithState("Idle").WithState("Walk").WithTransition("Idle", "Walk", CharacterLogicTestsBuilder.Faster(0.5f));
        _builder.WithMotion("Idle", "Idle", "Idle.fvclip").WithMotion("Walk", "Walk", "Walk.fvclip").Build();
        _builder.Play(0.1f);

        _builder.Play(0.1f);
        _builder.Logic.GetState(Machine).Should().Be("Idle", "the character stands still");

        _builder.SetParameter("Speed", 1);
        _builder.Play(0.1f);
        _builder.Logic.GetState(Machine).Should().Be("Walk");
        _builder.IsPlaying("FullBody", "Walk.fvclip").Should().BeTrue();
    }

    [Fact]
    public void WaitsForTheConditionsToHoldForTheTransitionsHeldFor()
    {
        _builder.WithState("Idle").WithState("Walk");
        _builder.WithTransition("""{ "from": "Idle", "to": "Walk", "heldFor": 0.25, "conditions": [ """ + CharacterLogicTestsBuilder.Faster(0.5f) + " ] }").Build();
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
        _builder.WithTransition("""{ "from": "Idle", "to": "Walk", "heldFor": 0.25, "conditions": [ """ + CharacterLogicTestsBuilder.Faster(0.5f) + " ] }").Build();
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
        _builder.WithTransition("Idle", "Walk", CharacterLogicTestsBuilder.Faster(0.5f));
        _builder.WithTransition("Ground", "Fall", CharacterLogicTestsBuilder.HasTag("Status.Falling"));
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
    public void PicksTheEntryForTheTagsTheGameGrantsTheCharacterAndPicksAgainWhenTheyChange()
    {
        _builder.WithState("Walk").WithMotion("Walk", "Walk", "Walk.fvclip").WithMotion("Walk", "Drunk Walk", "Drunk Walk.fvclip", Drunk).Build();
        _builder.Play(0.1f);
        _builder.Logic.GetPlaying(Machine).Should().Be("Walk");

        _builder.GrantTags(Drunk);
        _builder.Play(0.1f);
        _builder.Logic.GetPlaying(Machine).Should().Be("Drunk Walk", "a drunk modifier grants the tag");
        _builder.IsPlaying("FullBody", "Drunk Walk.fvclip").Should().BeTrue();

        _builder.GrantTags();
        _builder.Play(0.1f);
        _builder.Logic.GetPlaying(Machine).Should().Be("Walk");
    }

    [Fact]
    public void PicksFromTheMapTheGamePushedOverTheCharactersOwnBetweenEntriesOfAsManyTags()
    {
        _builder.WithState("Walk").WithMotion("Walk", "Walk", "Walk.fvclip").WithMotion("Walk", "Drunk Walk", "Drunk Walk.fvclip", Drunk);
        _builder.WithPushedMap("Sword.fvmotions", "Walk", "Sword Walk", "Idle.fvclip").Build();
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
        _builder.WithState("Idle").WithState("Walk").WithTransition("Idle", "Walk", CharacterLogicTestsBuilder.Faster(0.5f));
        _builder.WithMotion("Idle", "Idle", "Idle.fvclip").WithMotion("Walk", "Walk", "Walk.fvclip");
        _builder.WithMotionTransition("Idle", "Walk", "Start.fvclip").Build();
        _builder.Play(0.1f);
        _builder.SetParameter("Speed", 1);

        _builder.Play(0.1f);
        _builder.Logic.GetPlaying(Machine).Should().Be("Start.fvclip");
        _builder.IsPlaying("FullBody", "Start.fvclip").Should().BeTrue();

        _builder.Play(0.1f, frames: 5);
        _builder.Logic.GetPlaying(Machine).Should().Be("Walk");
        _builder.IsPlaying("FullBody", "Walk.fvclip").Should().BeTrue();
    }

    [Fact]
    public void QueuesTransitionsUntilAQueuingStatesPlayIsDone()
    {
        _builder.WithState("Wave", """{ "plays": "Wave.fvclip", "whenBusy": "queue" }""").WithState("Idle");
        _builder.WithTransition("Wave", "Idle").Build();

        _builder.Play(0.1f, frames: 8);
        _builder.Logic.GetState(Machine).Should().Be("Wave");

        _builder.Play(0.1f, frames: 4);
        _builder.Logic.GetState(Machine).Should().Be("Idle");
    }

    [Fact]
    public void LeavesWhenItsPlayIsDoneOnTheDoneCondition()
    {
        _builder.WithState("Stop", """{ "plays": "Stop.fvclip" }""").WithState("Idle");
        _builder.WithTransition("Stop", "Idle", CharacterLogicTestsBuilder.Done()).Build();

        _builder.Play(0.1f, frames: 2);
        _builder.Logic.GetState(Machine).Should().Be("Stop");

        _builder.Play(0.1f, frames: 3);
        _builder.Logic.GetState(Machine).Should().Be("Idle");
    }

    [Fact]
    public void LeavesTheMachinesScopeToItAndPlaysWhatTheAnimatorAsksInTheOthers()
    {
        _builder.WithState("Idle").WithMotion("Idle", "Idle", "Idle.fvclip");
        _builder.WithPlays("FullBody", "Walk.fvclip").WithPlays("UpperBody", "Wave.fvclip").Build();

        _builder.Play(0.1f, frames: 2);

        _builder.IsPlaying("FullBody", "Idle.fvclip").Should().BeTrue();
        _builder.IsPlaying("UpperBody", "Wave.fvclip").Should().BeTrue();
    }

    [Fact]
    public void RunsAMachineInEachOfItsScopes()
    {
        string gestures = """
            "states": { "Rest": {}, "Wave": { "plays": "Wave.fvclip" } },
            "transitions": [ { "from": "Rest", "to": "Wave", "conditions": [ { "type": "animationTag", "tag": "Gesture.Wave" } ] } ]
            """;
        _builder.WithState("Idle").WithMotion("Idle", "Idle", "Idle.fvclip").WithUpperMachine(gestures).Build();
        _builder.Play(0.1f);

        _builder.GrantTags("Gesture.Wave");
        _builder.Play(0.1f);

        _builder.Logic.GetState(CharacterLogicTestsBuilder.Upper).Should().Be("Wave");
        _builder.IsPlaying("UpperBody", "Wave.fvclip").Should().BeTrue();
        _builder.IsPlaying("FullBody", "Idle.fvclip").Should().BeTrue();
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
        _builder.WithState("Idle").WithState("Walk").WithTransition("Idle", "Walk", CharacterLogicTestsBuilder.Faster(0.5f));
        _builder.WithMotion("Idle", "Idle", "Idle.fvclip").WithMotion("Walk", "Walk", "Walk.fvclip").Build();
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
        _builder.IsPlaying("FullBody", "Idle.fvclip").Should().BeTrue();
    }

    [Fact]
    public void PlaysOnFromASaveWhereItLeftTheMachinesAndTheScopes()
    {
        _builder.WithState("Idle").WithState("Walk").WithTransition("Idle", "Walk", CharacterLogicTestsBuilder.Faster(0.5f));
        _builder.WithParameter("Gait", """{ "binding": { "from": "Mover.Gait", "smoothing": 0.5 } }""");
        _builder.WithMotion("Idle", "Idle", "Idle.fvclip").WithMotion("Walk", "Walk", "Walk.fvclip").WithPlays("UpperBody", "Wave.fvclip").Build();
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

        description.Plays["UpperBody"] = "Wave.fvclip";
        _builder.Manager.Load(save);
        gait = gaitThen;
        _builder.Play(0);

        written.Scopes["FullBody"].Plays.Should().Be("Walk.fvclip");
        written.Scopes["UpperBody"].Time.Should().BeApproximately(0.4f, 1e-5f);
        _builder.Instance.GetParameter("Speed").Should().Be(1, "the speed the game set is saved with the animator");
        _builder.Logic.GetState(Machine).Should().Be("Walk");
        _builder.IsPlaying("FullBody", "Walk.fvclip").Should().BeTrue();
        _builder.IsPlaying("UpperBody", "Wave.fvclip").Should().BeTrue();
        _builder.Instance.GetPlayState("UpperBody").Time.Should().BeApproximately(0.4f, 1e-5f, "the wave plays on from where it was saved, not from its start");
        _builder.Instance.GetPlayState("FullBody").Time.Should().BeApproximately(bodyTime, 1e-5f);
    }

    [Fact]
    public void PlaysTheTimelineAnEntryNamesAndIsDoneOnceItEnds()
    {
        _builder.WithState("Use").WithState("Idle").WithMotion("Idle", "Idle", "Idle.fvclip").WithTimelineMotion("Use", "Use_Door", "Use.Door", 0.5f);
        _builder.WithTransition("Use", "Idle", CharacterLogicTestsBuilder.Done()).Build();

        _builder.Play(0.1f, frames: 3);

        _builder.Logic.GetState(Machine).Should().Be("Use");
        _builder.Logic.GetPlaying(Machine).Should().Be("Use_Door");
        _builder.PlayingTimeline.Should().Be("Use.Door");
        _builder.IsPlaying("FullBody", "Wave.fvclip").Should().BeTrue();

        _builder.Play(0.1f, frames: 5);

        _builder.Logic.GetState(Machine).Should().Be("Idle");
        _builder.IsPlaying("FullBody", "Idle.fvclip").Should().BeTrue();
    }

    [Fact]
    public void CutsTheTimelineOfAnEntryWhenItsStateIsLeft()
    {
        _builder.WithState("Use").WithState("Idle").WithMotion("Idle", "Idle", "Idle.fvclip").WithTimelineMotion("Use", "Use_Door", "Use.Door", 2);
        _builder.WithTransition("Use", "Idle", CharacterLogicTestsBuilder.HasTag("Stop")).Build();
        _builder.Play(0.1f, frames: 2);

        _builder.GrantTags("Stop");
        _builder.Play(0.1f);

        _builder.Logic.GetState(Machine).Should().Be("Idle");
        _builder.PlayingTimeline.Should().BeEmpty();
        _builder.IsPlaying("FullBody", "Idle.fvclip").Should().BeTrue();
    }

    [Fact]
    public void CutsTheTimelineOfAnEntryWhenTheTagsPickAnother()
    {
        _builder.WithState("Use").WithMotion("Use", "Use_Drunk", "Drunk Walk.fvclip", Drunk).WithTimelineMotion("Use", "Use_Door", "Use.Door", 2).Build();
        _builder.Play(0.1f, frames: 2);

        _builder.GrantTags(Drunk);
        _builder.Play(0.1f);

        _builder.Logic.GetPlaying(Machine).Should().Be("Use_Drunk");
        _builder.PlayingTimeline.Should().BeEmpty();
        _builder.IsPlaying("FullBody", "Drunk Walk.fvclip").Should().BeTrue();
    }

    [Fact]
    public void WaitsForAnEntrysTimelineAgainAfterALoad()
    {
        _builder.WithState("Use").WithState("Idle").WithMotion("Idle", "Idle", "Idle.fvclip").WithTimelineMotion("Use", "Use_Door", "Use.Door", 0.5f);
        _builder.WithTransition("Use", "Idle", CharacterLogicTestsBuilder.Done()).Build();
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
