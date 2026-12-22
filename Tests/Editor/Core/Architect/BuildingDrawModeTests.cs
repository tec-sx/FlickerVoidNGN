using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Architect;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Presentation.Architect.Plans;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Tests.Architect;

[Collection(Straylight.Editor.Tests.GameCollection.Name)]
public sealed class BuildingDrawModeTests : System.IDisposable
{
    private readonly BuildingDrawModeTestsBuilder _builder = new BuildingDrawModeTestsBuilder();
    private bool _cancelled;

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ClosesTheCornersOnTheFirstAndRaisesTheWalls()
    {
        BuildingDrawMode mode = _builder.Build();

        _builder.Click(mode, 0, 0);
        _builder.Click(mode, 4, 0);
        _builder.Click(mode, 4, 3);
        _builder.Click(mode, 0, 3);
        _builder.Click(mode, 0, 0);

        mode.IsRaising.Should().BeTrue();
        mode.Corners.Should().HaveCount(4);
    }

    [Fact]
    public void ClosesWhenAClickSnapsOntoTheFirstCorner()
    {
        BuildingDrawMode mode = _builder.Build();

        _builder.Click(mode, 0, 0);
        _builder.Click(mode, 4, 0);
        _builder.Click(mode, 4, 3);
        _builder.Click(mode, 0, 3);
        _builder.Click(mode, 0.2f, -0.2f);

        mode.IsRaising.Should().BeTrue();
        mode.Corners.Should().HaveCount(4);
    }

    [Fact]
    public void KeepsTheRaisedWallsAsABuildingAtTheFirstCorner()
    {
        BuildingDrawMode mode = _builder.Build();
        _builder.Click(mode, 1, 1);
        _builder.Click(mode, 5, 1);
        _builder.Click(mode, 5, 4);
        mode.Apply();
        mode.RaisedHeight = 2.5f;

        Entity? finished = mode.Finish();

        finished.Should().NotBeNull();
        JsonObject transform = finished!.Entry["transform"]!.AsObject();
        transform["position"]!.ToJsonString().Should().Be("[1,0,1]");
        BuildingPlan? plan = ReadPlan(finished);
        plan!.Storeys[0].Height.Should().Be(2.5f);
        plan.Storeys[0].Corners.Should().HaveCount(3);
        plan.Storeys[0].Walls.Should().HaveCount(3);
        plan.Storeys[0].Rooms.Should().HaveCount(1);
    }

    [Fact]
    public void SnapsACornerSquareToTheLastWall()
    {
        BuildingDrawMode mode = _builder.Build();
        _builder.Click(mode, 0, 0);
        _builder.Click(mode, 4, 0);

        _builder.Click(mode, 4.4f, 4.5f);

        mode.Corners[2].X.Should().BeApproximately(4, 1e-3f);
        mode.Corners[2].Y.Should().BeApproximately(4.5f, 1e-3f);
    }

    [Fact]
    public void DrawsFourCornersInOneDragAsARectangle()
    {
        BuildingDrawMode mode = _builder.Build();
        mode.DrawType = BuildingDrawType.Rectangle;
        Vector2 from = _builder.See(0, 0);
        Vector2 to = _builder.See(3, 2);

        mode.PointerPressed(from, BuildingDrawModeTestsBuilder.Width, BuildingDrawModeTestsBuilder.Height);
        mode.PointerMoved(to, BuildingDrawModeTestsBuilder.Width, BuildingDrawModeTestsBuilder.Height);
        mode.PointerReleased();

        mode.IsRaising.Should().BeTrue();
        mode.Corners.Should().HaveCount(4);
        mode.Corners[2].Should().Be(new Vector2(3, 2));
    }

    [Fact]
    public void EscapeTakesTheLastCornerBackThenGivesUp()
    {
        BuildingDrawMode mode = _builder.Build();
        _builder.Click(mode, 0, 0);
        mode.Cancelled += HandleCancelled;

        mode.Cancel();
        mode.Cancel();

        mode.Corners.Should().BeEmpty();
        _cancelled.Should().BeTrue();
    }

    [Fact]
    public void FindsHowHighARayPassesOverAFoot()
    {
        Ray ray = new Ray(new Vector3(-10, 3, 0), Vector3.UnitX);

        float rise = BuildingDrawMode.GetRise(in ray, new Vector3(0, 0, 0));

        rise.Should().BeApproximately(3, 1e-4f);
    }

    private void HandleCancelled()
    {
        _cancelled = true;
    }

    private static BuildingPlan? ReadPlan(Entity building)
    {
        string text = building.Entry[ArchitectMode.BuildingKind]!.ToJsonString();
        string problem;
        return ArchitectMode.ReadPlan(text, out problem);
    }
}
