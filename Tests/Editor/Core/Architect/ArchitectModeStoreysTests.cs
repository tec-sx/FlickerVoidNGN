using System;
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
        mode.Reported += text => said = text;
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
