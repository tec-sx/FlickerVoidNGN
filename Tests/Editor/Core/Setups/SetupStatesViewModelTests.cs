using Straylight.Framework.Rules;
using Straylight.Editor.Core.Setups.Files;
using Straylight.Editor.Core.Flows;
using Straylight.Editor.Core.Setups;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Logic;

namespace Straylight.Editor.Core.Tests.Setups;

public sealed class SetupStatesViewModelTests
{
    private readonly SetupStatesViewModelTestsBuilder _builder = new();

    [Fact]
    public void ShowsTheFirstMachinesStatesWithTheirVariationsByTag()
    {
        SetupStatesViewModel states = _builder.Build();

        states.Machines.Should().Equal("FullBody", "UpperBody");
        states.Machine.Should().Be("FullBody");
        states.States.Select(static state => state.Name).Should().Equal("Idle", "Move", "Use", "Talk");
        SetupStateNode move = states.Find("Move")!;
        move.Rows.Select(static row => (row.Name, row.Note)).Should().Equal(
            ("Locomotion", "default"), ("Locomotion_Lantern", "Carry.Lantern"), ("Locomotion_Hurt", "Injury.Leg"));
        move.Scope.Should().Be("FullBody");
    }

    [Fact]
    public void ShowsWhatAStateWithoutVariationsDoes()
    {
        SetupStatesViewModel states = _builder.Build();

        states.Find("Use")!.Rows.Select(static row => (row.Name, row.Note)).Should().Equal(("Motion", "Use"), ("When busy", "Queue"));
    }

    [Fact]
    public void MarksTheEntryAndDrawsTheGroupRoundItsStates()
    {
        SetupStatesViewModel states = _builder.Build();

        states.Find("Idle")!.IsEntry.Should().BeTrue();
        SetupGroupBox ground = states.Groups.Should().ContainSingle().Subject;
        SetupStateNode move = states.Find("Move")!;
        ground.Name.Should().Be("Ground");
        ground.X.Should().BeLessThan(0);
        ground.Right.Should().BeGreaterThan(move.X + SetupStateNode.Width);
        ground.Bottom.Should().BeGreaterThan(move.Y + move.Height);
    }

    [Fact]
    public void LabelsEachArrowWithItsConditionsAndHold()
    {
        SetupStatesViewModel states = _builder.Build();

        states.Arrows.Select(static arrow => arrow.Label).Should().Equal(
            "Move.Speed > 0.1", "Move.Speed < 0.05 · 0.2 s", "Action.Use", "done", "Conversation", "not Conversation");
    }

    [Fact]
    public void DrawsArrowsBetweenTheSidesFacingEachOtherAndTwoWaysApart()
    {
        SetupStatesViewModel states = _builder.Build();
        SetupStateNode idle = states.Find("Idle")!;
        SetupStateNode move = states.Find("Move")!;

        SetupArrow there = states.Arrows[0];
        SetupArrow back = states.Arrows[1];

        there.Start.X.Should().Be(idle.X + SetupStateNode.Width);
        there.End.X.Should().Be(move.X);
        back.Start.X.Should().Be(move.X);
        back.End.X.Should().Be(idle.X + SetupStateNode.Width);
        back.Start.Y.Should().BeGreaterThan(there.Start.Y);
    }

    [Fact]
    public void TwoStatesGoingBothWaysShareOneCardWithTheUpperArrowFirst()
    {
        SetupStatesViewModel states = _builder.Build();
        SetupArrow there = states.Arrows[0];
        SetupArrow back = states.Arrows[1];

        there.Card.Should().Equal(there, back);
        back.Card.Should().BeEmpty();
        there.CardMiddle.Y.Should().Be((there.Middle.Y + back.Middle.Y) / 2);
        there.IsRightward.Should().BeTrue();
        back.IsRightward.Should().BeFalse();
        back.IsLaterRow.Should().BeTrue();
        states.Arrows.Count(static arrow => arrow.ShowsCard).Should().Be(3, "the six transitions go both ways between three pairs");
    }

    [Fact]
    public void ArrowsFromOutsideAGroupMeetItsEdgeAndPairWithThoseLeavingIt()
    {
        SetupStatesViewModel states = _builder.Build();
        SetupGroupBox ground = states.Groups.Single();

        SetupArrow toTalk = states.Arrows[4];
        SetupArrow backToIdle = states.Arrows[5];

        backToIdle.End.X.Should().Be(ground.X + ground.Width);
        toTalk.Start.X.Should().Be(ground.X + ground.Width);
        backToIdle.End.Y.Should().BeGreaterThan(toTalk.Start.Y);
    }

    [Fact]
    public void ListsTheTransitionsLeavingTheSelectedStateAndItsGroup()
    {
        SetupStatesViewModel states = _builder.Build();

        states.Select(states.Find("Move"));

        states.Transitions.Select(static row => (row.To, row.Label)).Should().Equal(
            ("Idle", "Move.Speed < 0.05 · 0.2 s"), ("Use", "Action.Use"), ("Talk", "Conversation"));
        states.GroupNote.Should().Be("Use and Talk from Ground");
    }

    [Fact]
    public void SelectingAnArrowSelectsItsTransitionAndTheStateItLeaves()
    {
        SetupStatesViewModel states = _builder.Build();

        states.Select(states.Arrows[1]);

        states.SelectedState!.Name.Should().Be("Move");
        states.SelectedTransition!.To.Should().Be("Idle");
        states.Arrows[1].IsSelected.Should().BeTrue();
        states.Conditions.Should().ContainSingle().Which.Parameter.Should().Be("Move.Speed");
    }

    [Fact]
    public void AConditionsListLettingGoOfItsChoiceKeepsTheParameterAndTheTag()
    {
        SetupStatesViewModel states = _builder.Build();
        states.Select(states.Arrows[1]);
        SetupConditionRow row = states.Conditions[0];

        row.Parameter = null!;
        row.Tag = null!;

        row.Parameter.Should().Be("Move.Speed", "a list whose items are made again sets its choice to nothing, which is not a choice");
    }

    [Fact]
    public void RenamingAStateRenamesItWhereverTheMachineNamesIt()
    {
        SetupStatesViewModel states = _builder.Build();
        states.Select(states.Find("Idle"));

        states.StateName = "Stand";

        _builder.Machine.States.Keys.Should().Contain("Stand").And.NotContain("Idle");
        _builder.Machine.Entry.Should().Be("Stand");
        _builder.Machine.Groups["Ground"].Should().Equal("Stand", "Move");
        _builder.Machine.Transitions[0].From.Should().Be("Stand");
        _builder.Machine.Transitions[5].To.Should().Be("Stand");
        states.Find("Stand")!.IsSelected.Should().BeTrue();
        _builder.Edits.Should().Be(1);
    }

    [Fact]
    public void RefusesANameAnotherStateHas()
    {
        SetupStatesViewModel states = _builder.Build();
        states.Select(states.Find("Idle"));

        states.StateName = "Move";

        _builder.Machine.States.Keys.Should().Contain("Idle");
        _builder.Edits.Should().Be(0);
    }

    [Fact]
    public void EditsTheSelectedStatesValues()
    {
        SetupStatesViewModel states = _builder.Build();
        states.Select(states.Find("Move"));

        states.StateBlendIn = 0.35f;
        states.StateWhenBusy = WhenBusy.Queue;
        states.StatePlays = "Swim.slclip";

        SetupState move = _builder.Machine.States["Move"];
        move.BlendIn.Should().Be(0.35f);
        move.WhenBusy.Should().Be(WhenBusy.Queue);
        move.Plays.Should().Be("Swim.slclip");
        _builder.Edits.Should().Be(3);
    }

    [Fact]
    public void AddsAStateWhereAskedAndSelectsIt()
    {
        SetupStatesViewModel states = _builder.Build();

        states.AddState(120, 300);

        SetupStateNode added = states.SelectedState!;
        added.Name.Should().Be("State");
        _builder.Machine.States["State"].X.Should().Be(120);
        _builder.Machine.States["State"].Y.Should().Be(300);
        _builder.Edits.Should().Be(1);
    }

    [Fact]
    public void RemovingAStateTakesItsTransitionsAndItsPlaceInGroups()
    {
        SetupStatesViewModel states = _builder.Build();

        states.Remove(states.Find("Move")!);

        _builder.Machine.States.Keys.Should().NotContain("Move");
        _builder.Machine.Groups["Ground"].Should().Equal("Idle");
        _builder.Machine.Transitions.Should().NotContain(static transition => transition.From == "Move" || transition.To == "Move");
        states.Arrows.Should().HaveCount(4);
    }

    [Fact]
    public void ConnectingTwoStatesAddsATransitionWithoutConditions()
    {
        SetupStatesViewModel states = _builder.Build();

        states.Connect(states.Find("Use")!, states.Find("Talk")!);

        SetupTransition added = _builder.Machine.Transitions[^1];
        added.From.Should().Be("Use");
        added.To.Should().Be("Talk");
        states.SelectedTransition!.Transition.Should().BeSameAs(added);
        states.Arrows[^1].Label.Should().Be("always");
    }

    [Fact]
    public void EditsTheSelectedTransitionAndItsConditions()
    {
        SetupStatesViewModel states = _builder.Build();
        states.Select(states.Arrows[1]);

        states.TransitionHeldFor = 0.5f;
        states.TransitionBlend = 0.25f;
        states.TransitionCurve = FadeCurve.Linear;
        states.TransitionSync = TransitionSync.Phase;
        states.TransitionPriority = 2;
        SetupConditionRow speed = states.Conditions[0];
        speed.Compare = CompareType.LessOrEqual;
        speed.Value = 0.08f;

        SetupTransition back = _builder.Machine.Transitions[1];
        back.HeldFor.Should().Be(0.5f);
        back.Blend.Should().Be(0.25f);
        back.Curve.Should().Be(FadeCurve.Linear);
        back.Sync.Should().Be(TransitionSync.Phase);
        back.Priority.Should().Be(2);
        ParameterCondition condition = (ParameterCondition)back.Conditions[0];
        condition.Compare.Should().Be(CompareType.LessOrEqual);
        condition.Value.Should().Be(0.08f);
        states.Arrows[1].Label.Should().Be("Move.Speed <= 0.08 · 0.5 s");
        _builder.Edits.Should().Be(7);
    }

    [Fact]
    public void AddsAndRemovesConditions()
    {
        SetupStatesViewModel states = _builder.Build();
        states.Select(states.Arrows[0]);

        states.AddCondition(SetupConditionKind.Tag);
        states.Conditions[1].Tag = "Carry.Lantern";
        states.RemoveCondition(states.Conditions[0]);

        SetupTransition there = _builder.Machine.Transitions[0];
        there.Conditions.Should().ContainSingle().Which.Should().BeOfType<AnimationTagCondition>();
        states.Arrows[0].Label.Should().Be("Carry.Lantern");
    }

    [Fact]
    public void MovingAStateMovesItAndItsArrows()
    {
        SetupStatesViewModel states = _builder.Build();
        SetupStateNode move = states.Find("Move")!;

        states.MoveState(move, 600, 40);

        _builder.Machine.States["Move"].X.Should().Be(600);
        states.Arrows[0].End.X.Should().Be(600);
    }

    [Fact]
    public void ArrowsComeOnTheCanvasWithTheirCardsAlreadyPlaced()
    {
        SetupStatesViewModel states = _builder.Build();
        SetupStateNode move = states.Find("Move")!;
        List<(bool ShowsCard, FlowPoint Middle)> added = [];
        states.Arrows.CollectionChanged += (_, change) =>
        {
            foreach (SetupArrow arrow in change.NewItems?.OfType<SetupArrow>() ?? [])
            {
                added.Add((arrow.ShowsCard, arrow.CardMiddle));
            }
        };

        states.Select(move);
        states.MoveState(move, move.X, move.Y);

        added.Count(static arrow => arrow.ShowsCard).Should().Be(3, "a canvas shows an arrow's card as the arrow arrives, and is not told of it later");
        added.Where(static arrow => arrow.ShowsCard).Should().NotContain(static arrow => arrow.Middle.X == 0 && arrow.Middle.Y == 0);
    }

    [Fact]
    public void ShowsAnotherMachine()
    {
        SetupStatesViewModel states = _builder.Build();

        states.Machine = "UpperBody";

        states.States.Should().BeEmpty();
        states.Arrows.Should().BeEmpty();
    }

    [Fact]
    public void GroupsTheStatesInsideABox()
    {
        SetupStatesViewModel states = _builder.Build();

        states.Group(850, -250, 1200, 300);

        _builder.Machine.Groups["Group"].Should().Equal("Use", "Talk");
        states.Groups.Select(static group => group.Name).Should().Equal("Ground", "Group");
        _builder.Edits.Should().Be(1);
    }

    [Fact]
    public void LeavesNoGroupForABoxWithoutWholeStates()
    {
        SetupStatesViewModel states = _builder.Build();

        states.Group(850, -250, 1000, 300);

        _builder.Machine.Groups.Keys.Should().Equal("Ground");
        _builder.Edits.Should().Be(0);
    }

    [Fact]
    public void RenamingAGroupRenamesTheTransitionsLeavingIt()
    {
        SetupStatesViewModel states = _builder.Build();

        states.RenameGroup("Ground", "Standing").Should().BeTrue();

        _builder.Machine.Groups.Keys.Should().Equal("Standing");
        _builder.Machine.Transitions.Count(static transition => transition.From == "Standing").Should().Be(2);
        _builder.Machine.Transitions.Single(static transition => transition.From == "Use").To.Should().Be("Standing");
        states.Groups.Single().Name.Should().Be("Standing");
        states.RenameGroup("Standing", "Idle").Should().BeFalse();
    }

    [Fact]
    public void UngroupingTakesTheTransitionsOfTheGroup()
    {
        SetupStatesViewModel states = _builder.Build();

        states.Ungroup("Ground");

        _builder.Machine.Groups.Should().BeEmpty();
        _builder.Machine.Transitions.Should().HaveCount(3);
        states.Groups.Should().BeEmpty();
    }

    [Fact]
    public void AddsMovesEditsAndRemovesComments()
    {
        SetupStatesViewModel states = _builder.Build();

        states.AddComment(100, 300);
        SetupCommentNode comment = states.Comments.Should().ContainSingle().Subject;
        comment.Text = "Sit comes later";
        states.MoveComment(comment, 120, 320);
        states.EndMove();

        SetupComment saved = _builder.Machine.Comments.Should().ContainSingle().Subject;
        saved.Text.Should().Be("Sit comes later");
        saved.X.Should().Be(120);
        _builder.Edits.Should().Be(3);
        states.Remove(comment);
        _builder.Machine.Comments.Should().BeEmpty();
        states.Comments.Should().BeEmpty();
    }

    [Fact]
    public void ShowsTheSelectedStatesPlaceVariationsAndMotions()
    {
        SetupStatesViewModel states = _builder.Build();

        states.Select(states.Find("Move"));

        states.StatePlace.Should().Be("FullBody · Ground");
        states.StateVariations.Select(static row => row.Name).Should().Equal("Locomotion", "Locomotion_Lantern", "Locomotion_Hurt");
        states.MotionChoices.Should().Equal("Idle", "Move", "Talk", "Use");
        states.Select(states.Find("Use"));
        states.StatePlace.Should().Be("FullBody");
        states.StateVariations.Should().BeEmpty();
    }

    [Fact]
    public void PicksTheFileTheSelectedStatePlays()
    {
        _builder.Files = ["Animations/Swim.slclip", "Animations/Run.slblend"];
        SetupStatesViewModel states = _builder.Build();
        states.Select(states.Find("Move"));

        states.PlaysPicker.Choose("Animations/Swim.slclip");

        _builder.Machine.States["Move"].Plays.Should().Be("Animations/Swim.slclip");
        states.Select(states.Find("Idle"));
        states.PlaysPicker.Current.Should().BeNull();
        states.PlaysPicker.IsOpen = true;
        states.PlaysPicker.Matches.Should().Equal("Animations/Swim.slclip", "Animations/Run.slblend");
    }

    [Fact]
    public void AddsRenamesScopesAndRemovesMachines()
    {
        SetupStatesViewModel states = _builder.Build();

        states.AddMachine();
        states.Machine.Should().Be("Machine");
        states.MachineName = "Face";
        states.MachineScope = "UpperBody";

        _builder.Setup.Machines.Keys.Should().Equal("FullBody", "UpperBody", "Face");
        _builder.Setup.Machines["Face"].Scope.Should().Be("UpperBody");
        states.Machines.Should().Equal("FullBody", "UpperBody", "Face");
        states.RemoveMachine();
        _builder.Setup.Machines.Keys.Should().Equal("FullBody", "UpperBody");
        states.Machine.Should().Be("FullBody");
        _builder.Edits.Should().Be(4);
    }
}
