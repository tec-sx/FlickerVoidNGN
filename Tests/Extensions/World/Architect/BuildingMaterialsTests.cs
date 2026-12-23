using AwesomeAssertions;
using Straylight.Extensions.Architect.Plans;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Solids;
using Xunit;

namespace Straylight.Extensions.Architect.Tests;

public sealed class BuildingMaterialsTests : IDisposable
{
    private readonly ArchitectExtensionTestsBuilder _builder = new ArchitectExtensionTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void AnOutsideWallHasPaperOnItsRoomSideOpenWhereTheWallIs()
    {
        string window = "{ \"id\": 9, \"wall\": 5, \"along\": 3, \"width\": 1, \"height\": 1, \"anchor\": \"free\", \"lift\": 1, \"window\": true }";
        Game game = Build(ArchitectExtensionTestsBuilder.Room(window));

        Entity paper = _builder.FindPart("lining.5");
        Solid look = game.Solids.Get(paper);
        float area = 0;
        for (int face = 0; face < look.FaceCount; face++)
        {
            look.GetNormal(face).Z.Should().BeApproximately(1, 0.001f, "the room lies towards +Z of the front wall");
            ReadOnlySpan<int> corners = look.GetFace(face);
            System.Numerics.Vector3 across = look.GetPoint(corners[1]) - look.GetPoint(corners[0]);
            System.Numerics.Vector3 up = look.GetPoint(corners[2]) - look.GetPoint(corners[1]);
            area += System.Numerics.Vector3.Cross(across, up).Length();
        }

        area.Should().BeApproximately((5.7f * 3) - 1, 0.01f, "the wall between its corners less the window");
        game.Solids.GetDescription(paper).Material.Should().Be("Inside.slmat");
        game.Solids.GetDescription(paper).Body.Should().Be(SolidBodyType.None);
    }

    [Fact]
    public void FloorsHaveTheirMaterialAndTheirEdgeInTheOutsideWallKeepsTheWalls()
    {
        Game game = Build(ArchitectExtensionTestsBuilder.Room(string.Empty));

        game.Solids.GetDescription(_builder.FindPart("floor")).Material.Should().Be("Boards.slmat");
        Entity edge = _builder.FindPart("edge.floor");
        game.Solids.GetDescription(edge).Material.Should().Be("Outside.slmat");
        game.Solids.Get(edge).FaceCount.Should().Be(4);
        game.Solids.GetDescription(_builder.FindPart("wall.5")).Material.Should().Be("Outside.slmat");
    }

    [Fact]
    public void ABuildingOfOneMaterialHasNoSkins()
    {
        _builder.WithBuilding(ArchitectExtensionTestsBuilder.Room(string.Empty), string.Empty);
        Game game = _builder.Build();

        foreach (Entity part in _builder.Buildings.GetParts(_builder.Building))
        {
            string name = game.Names.GetName(part);
            name.Should().NotStartWith("lining").And.NotStartWith("edge");
        }
    }

    [Fact]
    public void TheMaterialsAreWrittenAsTheyWereRead()
    {
        Build(ArchitectExtensionTestsBuilder.Room(string.Empty));

        BuildingPlan plan = _builder.Buildings.GetPlan(_builder.Building);
        plan.InsideMaterial.Should().Be("Inside.slmat");
        string written = _builder.Write(_builder.Building, "building");

        written.Should().Contain("\"insideMaterial\"").And.Contain("Inside.slmat");
        written.Should().Contain("\"floorMaterial\"").And.Contain("Boards.slmat");
        written.Should().Contain("\"trimMaterial\"").And.Contain("Trim.slmat");
    }

    private Game Build(string plan)
    {
        string materials = "{ \"material\": \"Outside.slmat\", \"insideMaterial\": \"Inside.slmat\", \"floorMaterial\": \"Boards.slmat\", \"trimMaterial\": \"Trim.slmat\", ";
        _builder.WithBuilding(materials + plan.Substring(1), string.Empty);
        return _builder.Build();
    }
}
