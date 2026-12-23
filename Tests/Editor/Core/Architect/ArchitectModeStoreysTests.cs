using System;
using System.Collections.Generic;
using System.Numerics;

using AwesomeAssertions;
using Straylight.Editor.Core.Architect;
using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Extensions.Architect.Plans;
using Xunit;

namespace Straylight.Editor.Core.Tests.Architect;

/// <summary>Storeys, stairs, holes and roofs made with the mouse in the hall of <see cref="ArchitectModeTestsBuilder"/>.</summary>
[Collection(Straylight.Editor.Tests.GameCollection.Name)]
public sealed class ArchitectModeStoreysTests : IDisposable
{
    private const int Width = ArchitectModeTestsBuilder.Width;
    private const int Height = ArchitectModeTestsBuilder.Height;

    private readonly ArchitectModeTestsBuilder _builder = new ArchitectModeTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void AddingAStoreyCopiesTheOutsideWallsGoesThereAndUndoesInOneStep()
    {
        using ArchitectMode mode = _builder.Enter();

        mode.AddStorey();

        mode.StoreyIndex.Should().Be(1);
        mode.Storey.Walls.Count.Should().Be(4);
        mode.Storey.Rooms.Count.Should().Be(1);
        mode.Storey.Level.Should().BeApproximately(3.2f, 0.001f);
        _builder.Scene.ShowChanges();

        mode.History.Undo();
        mode.Plan.Storeys.Count.Should().Be(1);
        mode.StoreyIndex.Should().Be(0);
    }

    [Fact]
    public void ACellarGoesUnderTheHouseWhichStaysWhereItIs()
    {
        using ArchitectMode mode = _builder.Enter();

        mode.AddCellar();

        mode.StoreyIndex.Should().Be(0);
        mode.Plan.GetName(0).Should().Be("Cellar");
        mode.Plan.Storeys[1].Level.Should().BeApproximately(0, 0.001f);
        mode.StepStorey(1);
        mode.Plan.GetName(mode.StoreyIndex).Should().Be("Ground");
    }

    [Fact]
    public void TheStairsToolDrawsFromTheFootTheWayTheMouseGoesAsOneStep()
    {
        using ArchitectMode mode = _builder.Enter();
        mode.AddStorey();
        mode.ChooseStorey(0);
        mode.Tool = ArchitectToolType.Stairs;

        DrawStairs(mode);

        PlanStairs stairs = mode.SelectedStairs!;
        stairs.Should().NotBeNull();
        stairs.X.Should().BeApproximately(1, 0.01f);
        stairs.Z.Should().BeApproximately(1, 0.01f);
        stairs.Heading.Should().BeApproximately(90, 0.01f);
        mode.DescribeStairs(stairs).Should().Be("18 steps of 0.178 m");

        mode.TakeNextKind().Should().BeTrue();
        mode.SelectedStairs!.Kind.Should().Be(StairsKindType.L);
        mode.FlipTurn().Should().BeTrue();
        mode.SelectedStairs!.TurnsRight.Should().BeTrue();

        mode.History.Undo();
        mode.History.Undo();
        mode.History.Undo();
        mode.Storey.Stairs.Should().BeEmpty();
        mode.Plan.Storeys.Count.Should().Be(2);
    }

    [Fact]
    public void WithoutAStoreyAboveTheStairsToolSaysSo()
    {
        using ArchitectMode mode = _builder.Enter();
        string said = string.Empty;
        mode.Refused += text => said = text;
        mode.Tool = ArchitectToolType.Stairs;

        DrawStairs(mode);

        mode.Storey.Stairs.Should().BeEmpty();
        said.Should().StartWith("Add a storey above first");
    }

    [Fact]
    public void AClickOnAStairPicksItAndADragMovesIt()
    {
        using ArchitectMode mode = _builder.Enter();
        mode.AddStorey();
        mode.ChooseStorey(0);
        mode.Tool = ArchitectToolType.Stairs;
        DrawStairs(mode);
        mode.Tool = ArchitectToolType.Select;
        mode.Select(PlanPartType.None, -1);

        Vector3 onStep = new Vector3(2.3f, 0.889f, 1);
        mode.PointerPressed(_builder.See(onStep), Width, Height);
        mode.SelectedStairs.Should().NotBeNull();
        mode.PointerMoved(_builder.See(new Vector3(2.3f, 0, 2)), Width, Height);
        mode.PointerMoved(_builder.See(new Vector3(3.3f, 0, 2)), Width, Height);
        mode.PointerReleased();

        mode.SelectedStairs!.X.Should().BeGreaterThan(1.2f);
        mode.DeleteSelected().Should().BeTrue();
        mode.Storey.Stairs.Should().BeEmpty();
    }

    [Fact]
    public void TheHoleToolCutsTheFloorItDragsOverButNotTheLowest()
    {
        using ArchitectMode mode = _builder.Enter();
        mode.Tool = ArchitectToolType.Hole;
        Drag(mode, new Vector3(2, 0, 1), new Vector3(4, 0, 3));
        mode.Storey.Holes.Should().BeEmpty();

        mode.AddStorey();
        mode.Tool = ArchitectToolType.Hole;
        Drag(mode, new Vector3(2, 3.2f, 1), new Vector3(4, 3.2f, 3));

        mode.SelectedHole.Should().NotBeNull();
        mode.SelectedHole!.Points.Length.Should().Be(4);
        mode.History.Undo();
        mode.Storey.Holes.Should().BeEmpty();
    }

    [Fact]
    public void TheRoofToolRoofsTheTopStoreyWhicheverIsWorkedOnAndTheRoofGoesUpWithTheHouse()
    {
        using ArchitectMode mode = _builder.Enter();
        mode.AddStorey();
        int top = mode.Storey.Id;
        mode.ChooseStorey(0);
        mode.Tool = ArchitectToolType.Roof;

        mode.PointerPressed(_builder.See(new Vector3(3, 0, 2)), Width, Height);

        mode.SelectedRoof!.Storey.Should().Be(top);
        mode.PointerPressed(_builder.See(new Vector3(3, 0, 2)), Width, Height);
        mode.Plan.Roofs.Count.Should().Be(1);

        mode.ChooseStorey(1);
        mode.AddStorey();
        mode.Plan.Roofs[0].Storey.Should().Be(mode.Storey.Id);
        mode.DeleteStorey();
        mode.Plan.Roofs[0].Storey.Should().Be(top);
        _builder.Scene.ShowChanges();
        _builder.Render();
    }

    [Fact]
    public void AClickOnARoofsEdgeMakesItAGableAndAnotherPutsTheHipBack()
    {
        using ArchitectMode mode = _builder.Enter();
        mode.Tool = ArchitectToolType.Roof;
        mode.PointerPressed(_builder.See(new Vector3(3, 0, 2)), Width, Height);
        PlanRoof roof = mode.SelectedRoof!;
        roof.Kind.Should().Be(RoofKindType.Hip);
        Vector2 edge = _builder.See(new Vector3(6 + 0.15f + roof.Overhang, 3.0f, 2));

        mode.PointerPressed(edge, Width, Height);
        mode.PointerReleased();

        mode.SelectedRoof!.Kind.Should().Be(RoofKindType.Gable);
        mode.SelectedRoof!.Gables.Count.Should().Be(1);
        _builder.Render();

        mode.PointerPressed(edge, Width, Height);
        mode.PointerReleased();
        mode.SelectedRoof!.Kind.Should().Be(RoofKindType.Hip);

        mode.SelectedRoof!.Kind = RoofKindType.Shed;
        mode.ApplyRoof("Change the roof's form");
        mode.PointerPressed(edge, Width, Height);
        mode.PointerReleased();
        mode.SelectedRoof!.Eave.Should().BeGreaterThan(0);
    }

    [Fact]
    public void TheHandleOnTheRidgeDragsThePitchAsOneStep()
    {
        using ArchitectMode mode = _builder.Enter();
        mode.Tool = ArchitectToolType.Roof;
        mode.PointerPressed(_builder.See(new Vector3(3, 0, 2)), Width, Height);
        float before = mode.SelectedRoof!.Pitch;
        List<ArchitectLabel> labels = new List<ArchitectLabel>();
        mode.CollectLabels(labels);
        ArchitectLabel ridge = labels.Find(IsRidge);
        Vector2 handle = _builder.See(ridge.Point);

        mode.PointerPressed(handle, Width, Height);
        mode.PointerMoved(handle - new Vector2(0, 20), Width, Height);
        mode.PointerMoved(handle - new Vector2(0, 40), Width, Height);
        mode.PointerReleased();

        mode.SelectedRoof!.Pitch.Should().BeInRange(before + 2, 70);
        mode.History.Undo();
        mode.SelectedRoof!.Pitch.Should().Be(before);
    }

    [Fact]
    public void AClickStandsAnElevatorThroughEveryStoreyAndADragTurnsItsDoor()
    {
        using ArchitectMode mode = _builder.Enter();
        mode.AddStorey();
        mode.ChooseStorey(0);
        mode.Tool = ArchitectToolType.Elevator;

        Drag(mode, new Vector3(2, 0, 2), new Vector3(4, 0, 2));

        PlanElevator elevator = mode.SelectedElevator!;
        elevator.Should().NotBeNull();
        elevator.X.Should().BeApproximately(2, 0.01f);
        elevator.Z.Should().BeApproximately(2, 0.01f);
        elevator.Heading.Should().BeApproximately(90, 0.01f, "one steps in from where the mouse went");
        mode.DescribeElevator(elevator).Should().Be("Ground to Storey 1, 2 stops");

        mode.FlipTurn().Should().BeTrue();
        mode.SelectedElevator!.Heading.Should().BeApproximately(270, 0.01f);
        mode.TakeNextKind().Should().BeTrue();
        mode.SelectedElevator!.Platform.Should().BeTrue();
        _builder.Scene.ShowChanges();
        _builder.Render();

        mode.History.Undo();
        mode.History.Undo();
        mode.History.Undo();
        mode.Plan.Elevators.Should().BeEmpty();
    }

    [Fact]
    public void AnElevatorIsPickedOnAnyStoreyItPassesMovedAndTakenOut()
    {
        using ArchitectMode mode = _builder.Enter();
        mode.AddStorey();
        mode.Tool = ArchitectToolType.Elevator;
        Drag(mode, new Vector3(2, 3.2f, 2), new Vector3(2, 3.2f, 3.5f));
        mode.ChooseStorey(0);
        mode.Tool = ArchitectToolType.Select;
        mode.Select(PlanPartType.None, -1);

        Drag(mode, new Vector3(2, 2.8f, 2), new Vector3(3, 2.8f, 2));

        mode.SelectedElevator.Should().NotBeNull("its shaft is under the mouse");
        mode.SelectedElevator!.X.Should().BeApproximately(3, 0.11f);
        mode.SelectedElevator!.Heading.Should().BeApproximately(0, 0.01f);
        mode.DeleteSelected().Should().BeTrue();
        mode.Plan.Elevators.Should().BeEmpty();
    }

    [Fact]
    public void AnElevatorPassesAStoreyAndKeepsTwoStopsWhenStoreysGo()
    {
        using ArchitectMode mode = _builder.Enter();
        mode.AddStorey();
        mode.AddStorey();
        mode.Tool = ArchitectToolType.Elevator;
        Drag(mode, new Vector3(2, 6.4f, 2), new Vector3(2, 6.4f, 3.5f));
        int ground = mode.Plan.Storeys[0].Id;
        int middle = mode.Plan.Storeys[1].Id;

        mode.SetStop(1, false);
        mode.SelectedElevator!.Skips.Should().Equal(middle);
        mode.SetStop(0, false);
        mode.SelectedElevator!.From.Should().Be(ground, "one stop is no elevator");
        mode.SetStop(1, true);

        mode.DeleteStorey();
        mode.Plan.Elevators[0].To.Should().Be(middle);
        mode.DeleteStorey();
        mode.Plan.Elevators.Should().BeEmpty();
    }

    [Fact]
    public void TheHouseOpensAsInTheGameWhileTheSwitchIsOn()
    {
        using ArchitectMode mode = _builder.Enter();
        mode.AddStorey();
        mode.ChooseStorey(0);
        _builder.Scene.ShowChanges();

        mode.CutsLikeGame = true;
        Straylight.Engine.Graphics.Scene.Cutaway cut = _builder.Scene.Game.Lighting.Indoors.Cutaway;
        cut.OpensHouse.Should().BeTrue();
        cut.Top.Should().BeApproximately(2.99f, 0.02f);

        mode.CutsLikeGame = false;
        _builder.Scene.Game.Lighting.Indoors.Cutaway.OpensHouse.Should().BeFalse();
    }

    [Fact]
    public void ARoofInHandClosesTheHouseAndOpeningItPutsTheRoofDown()
    {
        using ArchitectMode mode = _builder.Enter();
        mode.AddStorey();
        mode.ChooseStorey(0);
        _builder.Scene.ShowChanges();
        mode.CutsLikeGame = true;

        mode.Tool = ArchitectToolType.Roof;
        bool withRoof = mode.CutsLikeGame;
        bool openWithRoof = _builder.Scene.Game.Lighting.Indoors.Cutaway.OpensHouse;
        mode.CutsLikeGame = true;

        withRoof.Should().BeFalse("the switch tells what is shown");
        openWithRoof.Should().BeFalse();
        mode.Tool.Should().Be(ArchitectToolType.Select);
        _builder.Scene.Game.Lighting.Indoors.Cutaway.OpensHouse.Should().BeTrue();
    }

    [Fact]
    public void CopyingAStoreyGivesItsDoorAFittingOfItsOwn()
    {
        FittingChoice door = _builder.WithDoor();
        using ArchitectMode mode = _builder.Enter();
        mode.Fitting = door;
        mode.Tool = ArchitectToolType.Fitting;
        Vector2 wall = _builder.See(new Vector3(3, 1, 0));
        mode.PointerMoved(wall, Width, Height);
        mode.PointerPressed(wall, Width, Height);
        mode.PointerReleased();
        mode.Storey.Openings.Count.Should().Be(1);

        mode.CopyStorey();

        PlanOpening first = mode.Plan.Storeys[0].Openings[0];
        PlanOpening second = mode.Plan.Storeys[1].Openings[0];
        second.Fitting.IsNone.Should().BeFalse();
        second.Fitting.Should().NotBe(first.Fitting);
        mode.History.Undo();
        mode.Plan.Storeys.Count.Should().Be(1);
        mode.Storey.Openings.Count.Should().Be(1);
    }

    private static bool IsRidge(ArchitectLabel label)
    {
        return label.Detail.StartsWith("ridge", StringComparison.Ordinal);
    }

    private void DrawStairs(ArchitectMode mode)
    {
        Drag(mode, new Vector3(1, 0, 1), new Vector3(3, 0, 1));
    }

    private void Drag(ArchitectMode mode, Vector3 from, Vector3 to)
    {
        Vector2 start = _builder.See(from);
        Vector2 end = _builder.See(to);
        mode.PointerMoved(start, Width, Height);
        mode.PointerPressed(start, Width, Height);
        mode.PointerMoved((start + end) / 2, Width, Height);
        mode.PointerMoved(end, Width, Height);
        mode.PointerReleased();
    }
}
