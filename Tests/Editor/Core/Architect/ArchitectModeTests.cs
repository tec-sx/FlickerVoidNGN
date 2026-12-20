using System.Numerics;

using Straylight.Editor.Core.Architect;
using Straylight.Extensions.Gameplay.Architect.Plans;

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

        mode.EditsDraft.Should().BeFalse("the placed door is picked");
        PlanOpening placed = mode.Storey.Openings.Should().ContainSingle().Subject;
        placed.Width.Should().Be(1.4f);
        placed.Door.Should().NotBeNull();
        placed.Door!.Hinge.Should().Be(DoorHingeType.Top);
        placed.Door.Should().NotBeSameAs(draft.Door, "the placed door keeps a look of its own");
        placed.Frame.Should().BeGreaterThan(0);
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
}
