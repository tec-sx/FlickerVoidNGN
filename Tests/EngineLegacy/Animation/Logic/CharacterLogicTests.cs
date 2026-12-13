using System.Numerics;

using FlickerVoid.EngineLegacy.Animation.Animators;
using FlickerVoid.EngineLegacy.Animation.Frames;
using FlickerVoid.EngineLegacy.Animation.Graphs;
using FlickerVoid.EngineLegacy.Animation.Logic;
using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Gameplay.Facts;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Animation.Tests.Logic;

public sealed class CharacterLogicTests : IDisposable
{
    private const string Machine = CharacterLogicTestsBuilder.Machine;
    private const string Drunk = "Status.Drunk";

    private readonly CharacterLogicTestsBuilder _builder = new();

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
        _builder.WithState("Wave", new SetupState { Plays = "Wave.fvclip" }).Build();

        _builder.Play(0.1f);

        _builder.Logic.GetPlaying(Machine).Should().Be("Wave.fvclip");
        _builder.IsPlaying("FullBody", "Wave.fvclip").Should().BeTrue();
    }

    [Fact]
    public void TakesATransitionOnceItsConditionsHold()
    {
        _builder.WithState("Idle").WithState("Walk").WithTransition("Idle", "Walk", Faster(0.5f));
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
        _builder.WithTransition(new SetupTransition { From = "Idle", To = "Walk", Conditions = [Faster(0.5f)], HeldFor = 0.25f }).Build();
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
        _builder.WithTransition(new SetupTransition { From = "Idle", To = "Walk", Conditions = [Faster(0.5f)], HeldFor = 0.25f }).Build();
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
        _builder.WithTransition(new SetupTransition { From = "Idle", To = "Jump", Priority = 1 }).Build();

        _builder.Play(0.1f, frames: 2);

        _builder.Logic.GetState(Machine).Should().Be("Jump");
    }

    [Fact]
    public void LeavesEveryStateOfAGroupAndAnyStateForNoName()
    {
        _builder.WithState("Idle").WithState("Walk").WithState("Fall").WithState("Dead").WithGroup("Ground", "Idle", "Walk");
        _builder.WithTransition("Idle", "Walk", Faster(0.5f));
        _builder.WithTransition("Ground", "Fall", new AnimationTagCondition { Tag = new Tag("Status.Falling") });
        _builder.WithTransition("", "Dead", new FactCondition { Fact = new Tag("Hero.Dead") }).Build();
        _builder.Play(0.1f);
        _builder.SetParameter("Speed", 1);
        _builder.Play(0.1f);

        _builder.SetTags("Status.Falling");
        _builder.Play(0.1f);
        _builder.Logic.GetState(Machine).Should().Be("Fall", "Walk is on the ground");

        _builder.Facts.SetFact(new Tag("Hero.Dead"), 1);
        _builder.Play(0.1f);
        _builder.Logic.GetState(Machine).Should().Be("Dead");
    }

    [Fact]
    public void PicksTheEntryForTheTagsTheCharacterHoldsAndPicksAgainWhenTheyChange()
    {
        _builder.WithState("Walk").WithMotion("Walk", "Walk", "Walk.fvclip").WithMotion("Walk", "Drunk Walk", "Drunk Walk.fvclip", Drunk).Build();
        _builder.Play(0.1f);
        _builder.Logic.GetPlaying(Machine).Should().Be("Walk");

        _builder.SetTags(Drunk);
        _builder.Play(0.1f);
        _builder.Logic.GetPlaying(Machine).Should().Be("Drunk Walk");
        _builder.IsPlaying("FullBody", "Drunk Walk.fvclip").Should().BeTrue();

        _builder.SetTags();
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

        _builder.SetTags(Drunk);
        _builder.Play(0.1f);
        _builder.Logic.GetPlaying(Machine).Should().Be("Drunk Walk", "it holds more tags");

        _builder.SetTags();
        _builder.PopMaps();
        _builder.Play(0.1f);
        _builder.Logic.GetPlaying(Machine).Should().Be("Walk");
    }

    [Fact]
    public void PlaysTheTransitionBetweenMotionsFirstThenTheEntry()
    {
        _builder.WithState("Idle").WithState("Walk").WithTransition("Idle", "Walk", Faster(0.5f));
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
        _builder.WithState("Wave", new SetupState { Plays = "Wave.fvclip", WhenBusy = WhenBusy.Queue }).WithState("Idle");
        _builder.WithTransition("Wave", "Idle").Build();

        _builder.Play(0.1f, frames: 8);
        _builder.Logic.GetState(Machine).Should().Be("Wave");

        _builder.Play(0.1f, frames: 4);
        _builder.Logic.GetState(Machine).Should().Be("Idle");
    }

    [Fact]
    public void LeavesWhenItsPlayIsDoneOnTheDoneCondition()
    {
        _builder.WithState("Stop", new SetupState { Plays = "Stop.fvclip" }).WithState("Idle");
        _builder.WithTransition("Stop", "Idle", new StateDoneCondition()).Build();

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
        SetupMachine gestures = new() { States = { ["Rest"] = new SetupState(), ["Wave"] = new SetupState { Plays = "Wave.fvclip" } } };
        gestures.Transitions.Add(new SetupTransition { From = "Rest", To = "Wave", Conditions = [new AnimationTagCondition { Tag = new Tag("Gesture.Wave") }] });
        _builder.WithState("Idle").WithMotion("Idle", "Idle", "Idle.fvclip").WithUpperMachine(gestures).Build();
        _builder.Play(0.1f);

        _builder.SetTags("Gesture.Wave");
        _builder.Play(0.1f);

        _builder.Logic.GetState(CharacterLogicTestsBuilder.Upper).Should().Be("Wave");
        _builder.IsPlaying("UpperBody", "Wave.fvclip").Should().BeTrue();
        _builder.IsPlaying("FullBody", "Idle.fvclip").Should().BeTrue();
    }

    [Fact]
    public void FillsABoundParameterRemappedThroughItsCurve()
    {
        ParameterBinding binding = new()
        {
            From = "Mover.Gait",
            Remap = new BindingRemap { From = new Vector2(0, 10), To = new Vector2(0, 1) },
            Curve = [new Vector2(0, 0), new Vector2(0.5f, 2), new Vector2(1, 3)],
        };
        _builder.WithState("Idle").WithParameter("Gait", new SetupParameter { Default = -1, Binding = binding }).Build();
        float gait = 5;
        _builder.System.Bindings.Add("Mover.Gait", (_, _) => gait);

        _builder.Play(0.1f);
        _builder.Instance.GetParameter("Gait").Should().BeApproximately(2, 1e-5f);

        gait = 20;
        _builder.Play(0.1f);
        _builder.Instance.GetParameter("Gait").Should().BeApproximately(3, 1e-5f, "the remap holds the source within its range");
    }

    [Fact]
    public void SmoothsABoundParameterTowardItsSource()
    {
        ParameterBinding binding = new() { From = "Mover.Gait", Smoothing = 0.1f };
        _builder.WithState("Idle").WithParameter("Gait", new SetupParameter { Binding = binding }).Build();
        float gait = 0;
        _builder.System.Bindings.Add("Mover.Gait", (_, _) => gait);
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
        _builder.WithParameter("Mood", new SetupParameter { Default = 0.5f });
        _builder.WithParameter("Pace", new SetupParameter { Binding = new ParameterBinding { From = AnimationBindings.MotionSpeed } }).Build();
        _builder.Play(0.1f);

        _builder.World.Get<Runtime.Components.Transform>(_builder.Hero).Position = new Vector3(0, 0, 1);
        _builder.Play(0.1f);

        _builder.Instance.GetParameter("Mood").Should().Be(0.5f);
        _builder.Instance.GetParameter("Pace").Should().BeApproximately(_builder.Instance.GetParameter(Animator.SpeedParameter), 1e-5f);
        _builder.Instance.GetParameter("Pace").Should().BeGreaterThan(0);
    }

    [Fact]
    public void HoldsAMockedParameterAgainstItsBindingAndTheGameUntilFreed()
    {
        _builder.WithState("Idle").WithParameter("Gait", new SetupParameter { Binding = new ParameterBinding { From = "Mover.Gait" } }).Build();
        _builder.System.Bindings.Add("Mover.Gait", (_, _) => 1);
        _builder.SetParameter("Gait", 4);
        _builder.Play(0.1f);

        _builder.System.Mock(_builder.Hero, "Gait", 7);
        _builder.Play(0.1f);
        _builder.Instance.GetParameter("Gait").Should().Be(7);

        _builder.System.ClearMocks(_builder.Hero);
        _builder.Play(0.1f);
        _builder.Instance.GetParameter("Gait").Should().Be(4);
    }

    [Fact]
    public void HoldsMockedTagsOverTheGamesSoTheMapsPickForThem()
    {
        _builder.WithState("Walk").WithMotion("Walk", "Walk", "Walk.fvclip").WithMotion("Walk", "Drunk Walk", "Drunk Walk.fvclip", Drunk).Build();
        _builder.Play(0.1f);

        _builder.System.MockTags(_builder.Hero, [new Tag(Drunk)]);
        _builder.SetTags();
        _builder.Play(0.1f);
        _builder.Logic.GetPlaying(Machine).Should().Be("Drunk Walk");
        _builder.System.GetMockedTags(_builder.Hero).Should().Equal(new Tag(Drunk));

        _builder.System.ClearMocks(_builder.Hero);
        _builder.Play(0.1f);
        _builder.Logic.GetPlaying(Machine).Should().Be("Walk");
    }

    [Fact]
    public void ReadsTheTagsGrantedToTheCharacterSoADrunkModifierPicksTheDrunkWalk()
    {
        _builder.WithState("Walk").WithMotion("Walk", "Walk", "Walk.fvclip").WithMotion("Walk", "Drunk Walk", "Drunk Walk.fvclip", Drunk).Build();
        _builder.Play(0.1f);

        _builder.GrantTags(Drunk);
        _builder.Play(0.1f);
        _builder.Logic.GetPlaying(Machine).Should().Be("Drunk Walk");

        _builder.GrantTags();
        _builder.Play(0.1f);
        _builder.Logic.GetPlaying(Machine).Should().Be("Walk");
    }

    [Fact]
    public void LetsTheValuesTheGameSetsWinOverBindings()
    {
        _builder.WithState("Idle").WithParameter("Gait", new SetupParameter { Binding = new ParameterBinding { From = "Mover.Gait" } }).Build();
        _builder.System.Bindings.Add("Mover.Gait", (_, _) => 1);
        _builder.SetParameter("Gait", 4);

        _builder.Play(0.1f);

        _builder.Instance.GetParameter("Gait").Should().Be(4);
    }

    [Fact]
    public void PutsTheMachinesBackAsASnapshotHoldsThem()
    {
        _builder.WithState("Idle").WithState("Walk").WithTransition("Idle", "Walk", Faster(0.5f));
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
        ParameterBinding binding = new() { From = "Mover.Gait", Smoothing = 0.5f };
        _builder.WithState("Idle").WithState("Walk").WithTransition("Idle", "Walk", Faster(0.5f)).WithParameter("Gait", new SetupParameter { Binding = binding });
        _builder.WithMotion("Idle", "Idle", "Idle.fvclip").WithMotion("Walk", "Walk", "Walk.fvclip").WithPlays("UpperBody", "Wave.fvclip").Build();
        float gait = 1;
        _builder.System.Bindings.Add("Mover.Gait", (_, _) => gait);
        _builder.Play(0.1f);
        _builder.SetParameter("Speed", 1);
        _builder.Play(0.1f, frames: 3);
        SavedAnimation saved = _builder.ThroughSave(_builder.System.Save(_builder.Hero)!);
        float gaitThen = _builder.Instance.GetParameter("Gait");
        _builder.SetParameter("Speed", 0);
        _builder.World.Get<Animator>(_builder.Hero).Plays.Clear();
        _builder.Play(0.1f, frames: 4);

        _builder.SetParameter("Speed", 1);
        _builder.World.Get<Animator>(_builder.Hero).Plays["UpperBody"] = "Wave.fvclip";
        _builder.System.Restore(_builder.Hero, saved);
        gait = gaitThen;
        _builder.Play(0);

        saved.Scopes["FullBody"].Plays.Should().Be("Walk.fvclip");
        saved.Scopes["UpperBody"].Time.Should().BeApproximately(0.4f, 1e-5f);
        _builder.Logic.GetState(Machine).Should().Be("Walk");
        _builder.IsPlaying("FullBody", "Walk.fvclip").Should().BeTrue();
        _builder.IsPlaying("UpperBody", "Wave.fvclip").Should().BeTrue();
        _builder.Instance.GetPlayState("UpperBody").Time.Should().BeApproximately(0.4f, 1e-5f, "the wave plays on from where it was saved, not from its start");
        _builder.Instance.GetPlayState("FullBody").Time.Should().Be(saved.Scopes["FullBody"].Time);
    }

    [Fact]
    public void PlaysTheTimelineAnEntryNamesAndIsDoneOnceItEnds()
    {
        _builder.WithState("Use").WithState("Idle").WithMotion("Idle", "Idle", "Idle.fvclip").WithTimelineMotion("Use", "Use_Door", "Use.Door", 0.5f);
        _builder.WithTransition("Use", "Idle", new StateDoneCondition()).Build();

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
        _builder.WithTransition("Use", "Idle", new AnimationTagCondition { Tag = new Tag("Stop") }).Build();
        _builder.Play(0.1f, frames: 2);

        _builder.SetTags("Stop");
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

        _builder.SetTags(Drunk);
        _builder.Play(0.1f);

        _builder.Logic.GetPlaying(Machine).Should().Be("Use_Drunk");
        _builder.PlayingTimeline.Should().BeEmpty();
        _builder.IsPlaying("FullBody", "Drunk Walk.fvclip").Should().BeTrue();
    }

    [Fact]
    public void WaitsForAnEntrysTimelineAgainAfterALoad()
    {
        _builder.WithState("Use").WithState("Idle").WithMotion("Idle", "Idle", "Idle.fvclip").WithTimelineMotion("Use", "Use_Door", "Use.Door", 0.5f);
        _builder.WithTransition("Use", "Idle", new StateDoneCondition()).Build();
        _builder.Play(0.1f, frames: 3);
        SavedAnimation saved = _builder.ThroughSave(_builder.System.Save(_builder.Hero)!);
        _builder.Play(0.1f, frames: 5);

        _builder.System.Restore(_builder.Hero, saved);
        _builder.Play(0.1f);

        _builder.Logic.GetState(Machine).Should().Be("Use");
        _builder.PlayingTimeline.Should().Be("Use.Door");

        _builder.Play(0.1f, frames: 4);

        _builder.Logic.GetState(Machine).Should().Be("Idle");
    }

    private static ParameterCondition Faster(float speed) => new() { Parameter = "Speed", Compare = Gameplay.Conditions.Compare.Greater, Value = speed };
}
