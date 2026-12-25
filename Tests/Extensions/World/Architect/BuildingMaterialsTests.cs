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
    public void AFloorIsOfTheOutsidesMaterialSoItsEdgeInTheFacadeShowsNoOther()
    {
        Game game = Build(ArchitectExtensionTestsBuilder.Room(string.Empty));

        game.Solids.GetDescription(_builder.FindPart("floor")).Material.Should().Be("Outside.slmat");
        game.Solids.GetDescription(_builder.FindPart("wall.5")).Material.Should().Be("Outside.slmat");
        Entity boards = _builder.FindPart("boards.floor");
        game.Solids.GetDescription(boards).Material.Should().Be("Boards.slmat");
        game.Solids.GetDescription(boards).Body.Should().Be(SolidBodyType.None);
        Solid look = game.Solids.Get(boards);
        look.FaceCount.Should().Be(1);
        look.GetNormal(0).Y.Should().BeApproximately(1, 0.001f);
    }

    [Fact]
    public void AFacadesTextureRunsOnFromTheGroundToTheEaveAndPastItsWindows()
    {
        string window = "\"openings\": [ { \"id\": 9, \"wall\": 11, \"along\": 3, \"width\": 1, \"height\": 1, \"anchor\": \"free\", \"lift\": 1, \"window\": true } ]";
        string storeys = ArchitectExtensionTestsBuilder.Storey(0, "0", "3", 11, window) + ", " + ArchitectExtensionTestsBuilder.Storey(1, "3.2", "3", 21, string.Empty);
        Game game = Build(ArchitectExtensionTestsBuilder.House(storeys, string.Empty));
        string[] parts = new string[] { "floor", "wall.11", "floor.1", "wall.1.21" };
        SolidTriangles triangles = new SolidTriangles();
        int seen = 0;
        for (int i = 0; i < parts.Length; i++)
        {
            SolidDescription description = game.Solids.GetDescription(_builder.FindPart(parts[i]));
            triangles.Write(description.Shape, description.SharesTexture, description.Bends);
            for (int v = 0; v < triangles.VertexCount; v++)
            {
                if (triangles.Attributes[v].Normal.Z < -0.99f)
                {
                    System.Numerics.Vector3 point = triangles.Positions[v];
                    System.Numerics.Vector2 uv = triangles.Attributes[v].Uv;
                    uv.X.Should().BeApproximately(-point.X, 0.001f, parts[i]);
                    uv.Y.Should().BeApproximately(-point.Y, 0.001f, parts[i]);
                    seen++;
                }
            }
        }

        seen.Should().BeGreaterThan(20);
    }

    [Fact]
    public void ARoundWallsTextureRunsOnOverItsPiecesPastItsWindowAndOverTheFloorsInIt()
    {
        string window = "\"openings\": [ { \"id\": 9, \"wall\": 12, \"along\": 4, \"width\": 1.5, \"height\": 1, \"anchor\": \"free\", \"lift\": 1, \"window\": true } ]";
        string round = "\"to\": 3, \"bulge\": -3, \"segments\": 12, \"outside\"";
        string storeys = ArchitectExtensionTestsBuilder.Storey(0, "0", "3", 11, window) + ", " + ArchitectExtensionTestsBuilder.Storey(1, "3.2", "3", 21, string.Empty);
        storeys = storeys.Replace("\"to\": 3, \"outside\"", round);
        Game game = Build(ArchitectExtensionTestsBuilder.House(storeys, string.Empty));
        string[] parts = new string[] { "wall.12", "floor", "floor.1", "wall.1.22" };
        SolidTriangles triangles = new SolidTriangles();
        SortedDictionary<float, List<float>> alongs = new SortedDictionary<float, List<float>>();
        for (int i = 0; i < parts.Length; i++)
        {
            SolidDescription description = game.Solids.GetDescription(_builder.FindPart(parts[i]));
            triangles.Write(description.Shape, description.SharesTexture, description.Bends);
            for (int v = 0; v < triangles.VertexCount; v++)
            {
                // The outer side of the half circle of three metres round x 8, z 3, its wall half as thick on either side.
                System.Numerics.Vector3 point = triangles.Positions[v];
                System.Numerics.Vector2 out2 = new System.Numerics.Vector2(point.X - 8, point.Z - 3);
                System.Numerics.Vector3 normal = triangles.Attributes[v].Normal;
                if (point.X < 8.3f || out2.Length() < 3.05f || ((normal.X * out2.X) + (normal.Z * out2.Y)) < 2.9f)
                {
                    continue;
                }

                float place = MathF.Round(MathF.Atan2(out2.Y, out2.X), 3);
                if (!alongs.TryGetValue(place, out List<float>? found))
                {
                    found = new List<float>();
                    alongs[place] = found;
                }

                found.Add(triangles.Attributes[v].Uv.X);
            }
        }

        alongs.Should().HaveCountGreaterThan(10);
        float last = float.NaN;
        float lastPlace = 0;
        foreach (KeyValuePair<float, List<float>> pair in alongs)
        {
            float along = pair.Value[0];
            pair.Value.Should().OnlyContain(other => MathF.Abs(other - along) < 0.02f, "one place of the wall is one place of the texture, on each of its pieces and storeys");
            if (!float.IsNaN(last))
            {
                MathF.Abs(along - last).Should().BeApproximately(3.12f * (pair.Key - lastPlace), 0.02f);
            }

            last = along;
            lastPlace = pair.Key;
        }
    }

    [Fact]
    public void AFloorOverAnotherStoreyIsPaintedUnderneathAndTheLowestIsNot()
    {
        string storeys = ArchitectExtensionTestsBuilder.Storey(0, "0", "3", 11, string.Empty) + ", " + ArchitectExtensionTestsBuilder.Storey(1, "3.2", "3", 21, string.Empty);
        Game game = Build(ArchitectExtensionTestsBuilder.House(storeys, string.Empty));

        Entity paint = _builder.FindPart("paint.1.floor");
        game.Solids.GetDescription(paint).Material.Should().Be("Inside.slmat");
        game.Solids.Get(paint).GetNormal(0).Y.Should().BeApproximately(-1, 0.001f);
        PartNames(game).Should().NotContain("paint.floor");
    }

    [Fact]
    public void ASkirtingRunsAlongTheFootOfAWallButNotThroughItsDoor()
    {
        string door = "{ \"id\": 9, \"wall\": 5, \"along\": 3, \"width\": 1, \"height\": 2, \"door\": { \"leaves\": 1 } }";
        Game game = Build(ArchitectExtensionTestsBuilder.Room(door));

        Solid beside = game.Solids.Get(_builder.FindPart("skirting.5"));
        beside.PointCount.Should().Be(16, "one board on each side of the door");
        for (int i = 0; i < beside.PointCount; i++)
        {
            System.Numerics.Vector3 point = beside.GetPoint(i);
            point.Y.Should().BeInRange(0, 0.1f);
            MathF.Abs(point.X - 3).Should().BeGreaterThan(0.499f);
            point.Z.Should().BeGreaterThan(0.149f, "it stands on the room's side");
        }

        game.Solids.GetDescription(_builder.FindPart("skirting.5")).Material.Should().Be("Trim.slmat");
    }

    [Fact]
    public void ABuildingOfOneMaterialHasNoSkins()
    {
        _builder.WithBuilding(ArchitectExtensionTestsBuilder.Room(string.Empty), string.Empty);
        Game game = _builder.Build();

        foreach (string name in PartNames(game))
        {
            name.Should().NotStartWith("lining").And.NotStartWith("boards").And.NotStartWith("paint").And.NotStartWith("skirting");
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

    private List<string> PartNames(Game game)
    {
        List<string> names = new List<string>();
        foreach (Entity part in _builder.Buildings.GetParts(_builder.Building))
        {
            names.Add(game.Names.GetName(part));
        }

        return names;
    }

    private Game Build(string plan)
    {
        string materials = "{ \"material\": \"Outside.slmat\", \"insideMaterial\": \"Inside.slmat\", \"floorMaterial\": \"Boards.slmat\", \"trimMaterial\": \"Trim.slmat\", ";
        _builder.WithBuilding(materials + plan.Substring(1), string.Empty);
        return _builder.Build();
    }
}
