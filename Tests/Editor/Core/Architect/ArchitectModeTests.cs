using System.Collections.Generic;
using System.Numerics;

using Straylight.Editor.Core.Architect;
using Straylight.Extensions.Presentation.Architect.Plans;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Tests.Architect;

[Collection(Straylight.Editor.Tests.GameCollection.Name)]
public sealed class ArchitectModeTests : System.IDisposable
{
    private const int Width = ArchitectModeTestsBuilder.Width;
    private const int Height = ArchitectModeTestsBuilder.Height;

    private readonly ArchitectModeTestsBuilder _builder = new ArchitectModeTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void PicksTheWallUnderAClick()
    {
        ArchitectMode mode = _builder.Enter();
        Vector2 pixel = _builder.See(new Vector3(3, 1.5f, -0.15f));

        mode.PointerPressed(pixel, Width, Height);
        mode.PointerReleased();

        mode.SelectedType.Should().Be(PlanPartType.Wall);
        mode.SelectedId.Should().Be(5);
    }

    [Fact]
    public void PushesAWallOutByDraggingItAndWritesTheRow()
    {
        ArchitectMode mode = _builder.Enter();
        Vector2 from = _builder.See(new Vector3(3, 1.5f, -0.15f));
        Vector2 to = _builder.See(new Vector3(3, 1.5f, -1.15f));

        mode.PointerPressed(from, Width, Height);
        mode.PointerMoved(to, Width, Height);
        mode.PointerReleased();

        PlanCorner corner = mode.Storey.FindCorner(1)!;
        corner.Z.Should().BeApproximately(-1, 0.01f);
        string row = mode.Building.Entry[ArchitectMode.BuildingKind]!.ToJsonString();
        row.Should().Contain("\"z\":-1");
    }

    [Fact]
    public void ShiftClickAddsAWallToThePickedOnesAndDropsItAgain()
    {
        ArchitectMode mode = _builder.Enter();
        Vector2 bottom = _builder.See(new Vector3(3, 1.5f, -0.15f));
        Vector2 top = _builder.See(new Vector3(3, 1.5f, 4.15f));
        mode.PointerPressed(bottom, Width, Height);
        mode.PointerReleased();

        mode.PointerPressed(top, Width, Height, true);
        mode.PointerReleased();
        List<int> both = new List<int>(mode.PickedWallIds);
        mode.PointerPressed(top, Width, Height, true);
        mode.PointerReleased();

        both.Should().Equal(5, 7);
        mode.PickedWallIds.Should().Equal(5);
        mode.SelectedId.Should().Be(5);
    }

    [Fact]
    public void AClickWithoutShiftOnOneOfThePickedWallsPicksOnlyIt()
    {
        ArchitectMode mode = _builder.Enter();
        mode.PickWall(5, false);
        mode.PickWall(7, true);
        Vector2 top = _builder.See(new Vector3(3, 1.5f, 4.15f));

        mode.PointerPressed(top, Width, Height);
        mode.PointerReleased();

        mode.PickedWallIds.Should().Equal(7);
    }

    [Fact]
    public void DraggingOneOfTwoParallelPickedWallsPushesBothTheSameWay()
    {
        ArchitectMode mode = _builder.Enter();
        mode.PickWall(5, false);
        mode.PickWall(7, true);
        Vector2 from = _builder.See(new Vector3(3, 1.5f, 4.15f));
        Vector2 to = _builder.See(new Vector3(3, 1.5f, 5.15f));

        mode.PointerPressed(from, Width, Height);
        mode.PointerMoved(to, Width, Height);
        mode.PointerReleased();

        mode.Storey.FindCorner(1)!.Z.Should().BeApproximately(1, 0.01f, "the bottom wall moved one metre in, along with the mouse");
        mode.Storey.FindCorner(2)!.Z.Should().BeApproximately(1, 0.01f);
        mode.Storey.FindCorner(3)!.Z.Should().BeApproximately(5, 0.01f);
        mode.Storey.FindCorner(4)!.Z.Should().BeApproximately(5, 0.01f);
        mode.PickedWallIds.Should().Equal(new int[] { 5, 7 }, "a drag keeps both picked");
    }

    [Fact]
    public void TwoPickedWallsMeetingAtACornerCarryItWithTheMouse()
    {
        ArchitectMode mode = _builder.Enter();
        mode.PickWall(5, false);
        mode.PickWall(8, true);
        Vector2 from = _builder.See(new Vector3(-0.15f, 1.5f, 2));
        Vector2 to = _builder.See(new Vector3(-1.15f, 1.5f, 3));

        mode.PointerPressed(from, Width, Height);
        mode.PointerMoved(to, Width, Height);
        mode.PointerReleased();

        PlanCorner corner = mode.Storey.FindCorner(1)!;
        corner.X.Should().BeApproximately(-1, 0.01f);
        corner.Z.Should().BeApproximately(1, 0.01f);
        mode.History.Undo();
        mode.Storey.FindCorner(1)!.X.Should().BeApproximately(0, 0.01f, "both walls moved in one step");
        mode.Storey.FindCorner(1)!.Z.Should().BeApproximately(0, 0.01f);
    }

    [Fact]
    public void PickAllWallsPicksEveryWallAndInvertPicksTheOthers()
    {
        ArchitectMode mode = _builder.Enter();
        int walls = mode.Storey.Walls.Count;

        mode.PickAllWalls(false);
        int all = mode.PickedWallIds.Count;
        mode.PickWall(5, false);
        mode.PickAllWalls(true);

        all.Should().Be(walls);
        mode.PickedWallIds.Should().HaveCount(walls - 1);
        mode.IsWallPicked(5).Should().BeFalse();
        mode.SelectedType.Should().Be(PlanPartType.Wall);
    }

    [Fact]
    public void DeleteTakesOutEveryPickedWall()
    {
        ArchitectMode mode = _builder.Enter();
        mode.PickWall(5, false);
        mode.PickWall(6, true);

        bool deleted = mode.DeleteSelected();

        deleted.Should().BeTrue();
        mode.Storey.FindWall(5).Should().BeNull();
        mode.Storey.FindWall(6).Should().BeNull();
        mode.Storey.Walls.Should().HaveCount(2);
        mode.PickedWallIds.Should().BeEmpty();
    }

    [Fact]
    public void TheHeightHandleSetsEveryPickedWall()
    {
        ArchitectMode mode = _builder.Enter();
        mode.PickWall(6, false);
        mode.PickWall(5, true);
        Vector2 handle = _builder.See(new Vector3(3, 3, 0));
        Vector2 raised = new Vector2(handle.X, handle.Y + 40);

        mode.PointerPressed(handle, Width, Height);
        mode.PointerMoved(raised, Width, Height);
        mode.PointerReleased();

        float height = mode.Storey.FindWall(5)!.Height;
        height.Should().BeGreaterThan(0, "the walls were lowered from the ceiling");
        mode.Storey.FindWall(6)!.Height.Should().Be(height);
    }

    [Fact]
    public void UndoPutsAPushedWallBack()
    {
        ArchitectMode mode = _builder.Enter();
        Vector2 from = _builder.See(new Vector3(3, 1.5f, -0.15f));
        Vector2 to = _builder.See(new Vector3(3, 1.5f, -1.15f));
        mode.PointerPressed(from, Width, Height);
        mode.PointerMoved(to, Width, Height);
        mode.PointerReleased();

        mode.History.Undo();

        PlanCorner corner = mode.Storey.FindCorner(1)!;
        corner.Z.Should().BeApproximately(0, 0.01f);
    }

    [Fact]
    public void MovesACornerByDraggingIt()
    {
        ArchitectMode mode = _builder.Enter();
        mode.Tool = ArchitectToolType.MoveCorner;
        Vector2 from = _builder.See(new Vector3(6, 0, 4));
        Vector2 to = _builder.See(new Vector3(7, 0, 5));

        mode.PointerPressed(from, Width, Height);
        mode.PointerMoved(to, Width, Height);
        mode.PointerReleased();

        PlanCorner corner = mode.Storey.FindCorner(3)!;
        corner.X.Should().BeApproximately(7, 0.01f);
        corner.Z.Should().BeApproximately(5, 0.01f);
    }

    [Fact]
    public void CutsAnOpeningWhereTheOpeningToolClicks()
    {
        ArchitectMode mode = _builder.Enter();
        mode.Tool = ArchitectToolType.Opening;
        Vector2 pixel = _builder.See(new Vector3(6.15f, 1, 2));

        mode.PointerMoved(pixel, Width, Height);
        mode.PointerPressed(pixel, Width, Height);
        mode.PointerReleased();

        mode.Storey.Openings.Should().ContainSingle().Which.Wall.Should().Be(6);
    }

    [Fact]
    public void PlacesADoorUnderTheBuildingInTheOpeningItCuts()
    {
        FittingChoice door = _builder.WithDoor();
        ArchitectMode mode = _builder.Enter();
        mode.Tool = ArchitectToolType.Opening;
        Vector2 window = _builder.See(new Vector3(3, 1, -0.15f));
        mode.PointerMoved(window, Width, Height);
        mode.PointerPressed(window, Width, Height);
        mode.PointerReleased();
        mode.Tool = ArchitectToolType.Fitting;
        mode.Fitting = door;
        Vector2 pixel = _builder.See(new Vector3(6.15f, 1, 2));

        mode.PointerMoved(pixel, Width, Height);
        mode.PointerPressed(pixel, Width, Height);
        mode.PointerReleased();

        _builder.Render();

        mode.Storey.Openings.Should().HaveCount(2);
        mode.Storey.Openings[1].Fitting.IsNone.Should().BeFalse();
        Entity? placed = _builder.Scene.Find("Door 1");
        placed.Should().NotBeNull();
        _builder.Scene.View.Problem.Should().BeEmpty();
    }

    [Fact]
    public void TheDoorToolShowsTheFittingsLookToChangeBeforeItIsPlaced()
    {
        FittingChoice door = _builder.WithDoor();
        ArchitectMode mode = _builder.Enter();
        mode.Tool = ArchitectToolType.Fitting;
        mode.Fitting = door;
        PlanOpening draft = mode.EditedOpening!;
        draft.Width = 1.4f;
        draft.Door!.Hinge = DoorHingeType.Top;
        Vector2 pixel = _builder.See(new Vector3(6.15f, 1, 2));

        mode.PointerMoved(pixel, Width, Height);
        mode.PointerPressed(pixel, Width, Height);
        mode.PointerReleased();

        mode.EditsDraft.Should().BeTrue("the tool in hand keeps the Tool tab on the next door");
        PlanOpening placed = mode.Storey.Openings.Should().ContainSingle().Subject;
        placed.Width.Should().Be(1.4f);
        placed.Door.Should().NotBeNull();
        placed.Door!.Hinge.Should().Be(DoorHingeType.Top);
        placed.Door.Should().NotBeSameAs(draft.Door, "the placed door keeps a look of its own");
        placed.Frame.Should().BeGreaterThan(0);
    }

    [Fact]
    public void AfterPlacingADoorTheToolTabStillEditsTheNextOne()
    {
        FittingChoice door = _builder.WithDoor();
        ArchitectMode mode = _builder.Enter();
        mode.Tool = ArchitectToolType.Fitting;
        mode.Fitting = door;
        Vector2 first = _builder.See(new Vector3(6.15f, 1, 1));
        Vector2 second = _builder.See(new Vector3(6.15f, 1, 3));
        mode.PointerMoved(first, Width, Height);
        mode.PointerPressed(first, Width, Height);
        mode.PointerReleased();

        PlanOpening edited = mode.EditedOpening!;
        edited.Door!.Hinge = DoorHingeType.Top;
        mode.EditDraft();
        mode.PointerMoved(second, Width, Height);
        mode.PointerPressed(second, Width, Height);
        mode.PointerReleased();

        mode.SelectedType.Should().Be(PlanPartType.None, "placing picks nothing");
        edited.Should().BeSameAs(mode.Draft);
        mode.Storey.Openings.Should().HaveCount(2);
        mode.Storey.Openings[0].Door!.Hinge.Should().NotBe(DoorHingeType.Top, "the first door was placed before the change");
        mode.Storey.Openings[1].Door!.Hinge.Should().Be(DoorHingeType.Top);
    }

    [Fact]
    public void DeletesAPlacedDoorWithItsFitting()
    {
        FittingChoice door = _builder.WithDoor();
        ArchitectMode mode = _builder.Enter();
        mode.Tool = ArchitectToolType.Fitting;
        mode.Fitting = door;
        Vector2 pixel = _builder.See(new Vector3(6.15f, 1, 2));
        mode.PointerMoved(pixel, Width, Height);
        mode.PointerPressed(pixel, Width, Height);
        mode.PointerReleased();
        mode.Tool = ArchitectToolType.Select;
        mode.Select(PlanPartType.Opening, mode.Storey.Openings[0].Id);

        bool deleted = mode.DeleteSelected();

        deleted.Should().BeTrue();
        mode.Storey.Openings.Should().BeEmpty();
        _builder.Scene.Find("Door 1").Should().BeNull();
    }

    [Fact]
    public void DeletesThePickedWall()
    {
        ArchitectMode mode = _builder.Enter();
        mode.Select(PlanPartType.Wall, 7);

        bool deleted = mode.DeleteSelected();

        deleted.Should().BeTrue();
        mode.Storey.FindWall(7).Should().BeNull();
    }

    [Fact]
    public void TheSplitWallToolPutsACornerWhereItClicks()
    {
        ArchitectMode mode = _builder.Enter();
        mode.Tool = ArchitectToolType.SplitWall;
        Vector2 pixel = _builder.See(new Vector3(2, 1.5f, -0.15f));

        mode.PointerPressed(pixel, Width, Height);
        mode.PointerReleased();

        mode.Storey.Corners.Should().HaveCount(5);
        mode.Storey.Walls.Should().HaveCount(5);
        PlanWall first = mode.Storey.FindWall(5)!;
        PlanCorner split = mode.Storey.FindCorner(first.To)!;
        split.X.Should().BeApproximately(2, 0.01f);
        split.Z.Should().BeApproximately(0, 0.01f);
    }

    [Fact]
    public void TheArcToolBendsAWallByDraggingItsMiddleAndUndoStraightensIt()
    {
        ArchitectMode mode = _builder.Enter();
        mode.Tool = ArchitectToolType.Arc;
        Vector2 from = _builder.See(new Vector3(3, 1.5f, -0.15f));
        Vector2 to = _builder.See(new Vector3(3, 1.5f, -1.15f));

        mode.PointerPressed(from, Width, Height);
        mode.PointerMoved(to, Width, Height);
        mode.PointerReleased();
        float bent = mode.Storey.FindWall(5)!.Bulge;
        mode.History.Undo();

        bent.Should().BeApproximately(-1, 0.01f, "dragged a metre out of the wall's right, the outside");
        mode.Storey.FindWall(5)!.Bulge.Should().Be(0);
        mode.Storey.Corners.Should().HaveCount(4, "an arc moves no corner");
    }

    [Fact]
    public void TheRoomToolDrawsARoomOfFourWallsByDraggingACorner()
    {
        ArchitectMode mode = _builder.Enter();
        mode.Tool = ArchitectToolType.Room;
        Vector2 from = _builder.See(new Vector3(1, 0, 1));
        Vector2 to = _builder.See(new Vector3(3, 0, 3));

        mode.PointerPressed(from, Width, Height);
        mode.PointerMoved(to, Width, Height);
        mode.PointerReleased();

        mode.Storey.Walls.Should().HaveCount(8);
        mode.Storey.Rooms.Should().HaveCount(2);
        PlanRoom? drawn = null;
        for (int i = 0; i < mode.Storey.Rooms.Count; i++)
        {
            if (mode.Storey.Rooms[i].X > 1.5f && mode.Storey.Rooms[i].X < 2.5f && mode.Storey.Rooms[i].Z < 2.5f)
            {
                drawn = mode.Storey.Rooms[i];
            }
        }

        drawn.Should().NotBeNull();
        drawn!.Name.Should().Be("Room 1");
    }

    [Fact]
    public void ARoomDrawnOverAWallLeavesNoTwoWallsOnOneStretch()
    {
        ArchitectMode mode = _builder.Enter();
        mode.Tool = ArchitectToolType.Wall;
        Vector2 stubStart = _builder.See(new Vector3(3, 0, 1));
        Vector2 stubEnd = _builder.See(new Vector3(3, 0, 2));
        mode.PointerPressed(stubStart, Width, Height);
        mode.PointerReleased();
        mode.PointerPressed(stubEnd, Width, Height);
        mode.PointerReleased();
        mode.Tool = ArchitectToolType.Room;
        Vector2 from = _builder.See(new Vector3(1, 0, 1));
        Vector2 to = _builder.See(new Vector3(3, 0, 3));

        mode.PointerPressed(from, Width, Height);
        mode.PointerMoved(to, Width, Height);
        mode.PointerReleased();

        List<Vector2> spans = PlanEditsTestsBuilder.SpansAtX(mode.Storey, 3);
        spans.Should().Equal(new Vector2(1, 2), new Vector2(2, 3));
    }

    [Fact]
    public void ThePillarToolStandsAPillarThatIsMovedAndDeleted()
    {
        ArchitectMode mode = _builder.Enter();
        mode.Tool = ArchitectToolType.Pillar;
        mode.PillarSize = 0.5f;
        mode.PillarRound = true;
        Vector2 at = _builder.See(new Vector3(2, 0, 2));
        Vector2 moved = _builder.See(new Vector3(3, 0, 2));

        mode.PointerPressed(at, Width, Height);
        mode.PointerMoved(moved, Width, Height);
        mode.PointerReleased();
        PlanPillar pillar = mode.Storey.Pillars[0];
        PlanPartType picked = mode.SelectedType;
        float x = pillar.X;
        bool deleted = mode.DeleteSelected();

        picked.Should().Be(PlanPartType.Pillar);
        pillar.Size.Should().Be(0.5f);
        pillar.Round.Should().BeTrue();
        x.Should().BeApproximately(3, 0.01f, "the new pillar follows the drag");
        pillar.Z.Should().BeApproximately(2, 0.01f);
        deleted.Should().BeTrue();
        mode.Storey.Pillars.Should().BeEmpty();
    }

    [Fact]
    public void WithThePillarToolInHandTheToolTabEditsTheNextPillar()
    {
        ArchitectMode mode = _builder.Enter();
        mode.Tool = ArchitectToolType.Pillar;
        Vector2 at = _builder.See(new Vector3(2, 0, 2));
        mode.PointerPressed(at, Width, Height);
        mode.PointerReleased();

        bool editsNext = mode.EditsNewPillar;
        PlanPillar? edited = mode.EditedPillar;
        mode.PillarSize = 0.6f;
        mode.Tool = ArchitectToolType.Select;

        editsNext.Should().BeTrue();
        edited.Should().BeNull("the pillar just stood is not what the Tool tab edits");
        mode.Storey.Pillars[0].Size.Should().Be(PlanPillar.DefaultSize);
        mode.EditsNewPillar.Should().BeFalse();
        mode.EditedPillar.Should().BeSameAs(mode.Storey.Pillars[0], "with Select the picked pillar shows again");
    }
}
