using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Physics;
using Straylight.Framework.Gameplay.Physics.Bodies;
using Straylight.Framework.Gameplay.Physics.Shapes;

namespace Straylight.Framework.Presentation.Solids.Tests;

public sealed class SolidTableTests : IDisposable
{
    private const string Couch = """{ "id": "0000000000000001", "name": "Couch", "transform": { "position": [1, 0, 0] }, "solid": { "box": [2, 0.8, 1] } }""";

    private const string Tetra = """
        { "id": "0000000000000002", "name": "Tetra", "transform": { "position": [-3, 0, 0] },
          "solid": { "points": [[0, 0, 0], [1, 0, 0], [0, 0, -1], [0, 1, 0]], "faces": [[0, 2, 1], [0, 1, 3], [1, 2, 3], [0, 3, 2]], "body": "none" } }
        """;

    private const string Ottoman = """{ "id": "0000000000000003", "name": "Ottoman", "transform": { "position": [4, 0, 0] }, "solid": { "file": "Solids/Ottoman.slsolid", "material": "Engine/Rendering/Materials/Wood.slmat" } }""";

    private const string OttomanFile = """
        { "points": [[-0.5, 0, -0.5], [0.5, 0, -0.5], [-0.5, 0.4, -0.5], [0.5, 0.4, -0.5], [-0.5, 0, 0.5], [0.5, 0, 0.5], [-0.5, 0.4, 0.5], [0.5, 0.4, 0.5]],
          "faces": [[5, 1, 3, 7], [0, 4, 6, 2], [6, 7, 3, 2], [0, 1, 5, 4], [4, 5, 7, 6], [1, 0, 2, 3]] }
        """;

    private readonly SolidTableTestsBuilder _builder = new SolidTableTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ASolidRowGivesItsEntityTheShapeAndAStaticBodyPathsGoRound()
    {
        _builder.WithScene(Couch).Build();
        Entity couch = _builder.Find(1);

        SolidDescription description = _builder.Solids.GetDescription(couch);
        description.Box.Should().Be(new Vector3(2, 0.8f, 1));
        description.Shape.FaceCount.Should().Be(6);
        description.Body.Should().Be(SolidBodyType.Static);
        PhysicsManager physics = _builder.Game.Physics;
        physics.HasBody(couch).Should().BeTrue();
        physics.GetKind(couch).Should().Be(BodyKindType.Static);
        physics.IsObstacle(couch).Should().BeTrue();
        physics.IsOwned(couch).Should().BeTrue();
        _builder.Solids.GetMesh(couch).Should().BeNull("a headless game draws nothing");
    }

    [Fact]
    public void TheBodyIsTheShapeWhereItsEntityStands()
    {
        _builder.WithScene(Couch).Build();

        bool onTop = _builder.CastDown(1.8f, 0.4f, out RayHit hit);
        bool beside = _builder.CastDown(2.2f, 0, out RayHit _);

        onTop.Should().BeTrue();
        hit.Entity.Should().Be(_builder.Find(1));
        hit.Point.Y.Should().BeApproximately(0.8f, 0.01f);
        beside.Should().BeFalse();
    }

    [Fact]
    public void WritesItsRowAloneAndLeavesItsBodyToNoOtherKind()
    {
        _builder.WithScene(Couch, Tetra).Build();
        Entity couch = _builder.Find(1);
        Entity tetra = _builder.Find(2);

        string box = _builder.WriteRow("solid", couch);
        string points = _builder.WriteRow("solid", tetra);

        box.Should().Be("{\"box\":[2,0.8,1]}");
        points.Should().StartWith("{\"points\":[[0,0,0],").And.EndWith("\"body\":\"none\"}");
        _builder.Game.Components.Find("rigidBody")!.Has(couch).Should().BeFalse();
        _builder.Game.Physics.HasBody(tetra).Should().BeFalse();
    }

    [Fact]
    public void SetPutsAnotherShapeInPlaceAndItsBodyFollows()
    {
        _builder.WithScene(Couch).Build();
        Entity couch = _builder.Find(1);
        Solid taller = Solid.Box(new Vector3(2, 1.5f, 1));

        _builder.Solids.Set(couch, taller);

        bool hits = _builder.CastDown(1, 0, out RayHit hit);
        hits.Should().BeTrue();
        hit.Point.Y.Should().BeApproximately(1.5f, 0.01f);
        _builder.Solids.Get(couch).Should().BeSameAs(taller);
        string row = _builder.WriteRow("solid", couch);
        row.Should().StartWith("{\"points\":");
    }

    [Fact]
    public void AnotherShapeOfTheSameTrianglesTakesTheMemoryOfTheOneItReplaces()
    {
        Solid low = Solid.Cylinder(0.5f, 1, 500);
        Solid high = Solid.Cylinder(0.5f, 2, 500);
        _builder.WithScene(Couch).Build();
        Entity pillar = _builder.Find(1);
        long least = long.MaxValue;
        for (int round = 0; round < 5; round++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            _builder.Solids.Set(pillar, low);
            _builder.Solids.Set(pillar, high);
            long made = GC.GetAllocatedBytesForCurrentThread() - before;
            least = Math.Min(least, made);
        }

        least.Should().BeLessThan(4096, "a dragged corner sets a solid every frame, and its 1,996 triangles are 24 KB of indices alone");
        _builder.Solids.Get(pillar).Should().BeSameAs(high);
    }

    [Fact]
    public void ADynamicSolidFallsAsAHullOfItsPoints()
    {
        _builder.WithScene("""{ "id": "0000000000000004", "transform": { "position": [0, 3, 0] }, "solid": { "box": [0.5, 0.5, 0.5], "body": "dynamic", "mass": 10 } }""").Build();
        Entity crate = _builder.Find(4);
        _builder.Game.Play();

        _builder.Run(30);

        _builder.Game.Physics.GetKind(crate).Should().Be(BodyKindType.Dynamic);
        _builder.Game.Physics.IsObstacle(crate).Should().BeFalse();
        _builder.Game.Transforms.GetWorldPosition(crate).Y.Should().BeLessThan(3);
        _builder.WriteRow("solid", crate).Should().Be("{\"box\":[0.5,0.5,0.5],\"body\":\"dynamic\",\"mass\":10}");
    }

    [Fact]
    public void ASolidReadFromAFileFollowsTheFile()
    {
        _builder.WithFile("Solids/Ottoman.slsolid", OttomanFile).WithScene(Ottoman).Build();
        Entity ottoman = _builder.Find(3);
        _builder.CastDown(4, 0, out RayHit before);

        string higher = OttomanFile.Replace("0.4", "0.9");
        _builder.Files.Change("Solids/Ottoman.slsolid", higher);
        _builder.Run(1);

        before.Point.Y.Should().BeApproximately(0.4f, 0.01f);
        _builder.CastDown(4, 0, out RayHit after).Should().BeTrue();
        after.Point.Y.Should().BeApproximately(0.9f, 0.01f);
        string row = _builder.WriteRow("solid", ottoman);
        row.Should().Be("{\"file\":\"Solids/Ottoman.slsolid\",\"material\":\"Engine/Rendering/Materials/Wood.slmat\"}");
    }

    [Fact]
    public void RemovingTakesTheBodyAway()
    {
        _builder.WithScene(Couch).Build();
        Entity couch = _builder.Find(1);

        _builder.Solids.Remove(couch);

        _builder.Solids.Has(couch).Should().BeFalse();
        _builder.Game.Physics.HasBody(couch).Should().BeFalse();
        _builder.CastDown(1, 0, out RayHit _).Should().BeFalse();
    }

    [Fact]
    public void ADestroyedEntityLeavesTheTable()
    {
        _builder.WithScene(Couch, Tetra).Build();
        Entity couch = _builder.Find(1);

        _builder.Game.Entities.Destroy(couch);
        _builder.Run(1);

        _builder.Solids.Count.Should().Be(1);
        _builder.Solids.Has(_builder.Find(2)).Should().BeTrue();
    }

    [Theory]
    [InlineData("""{ "box": [1, 0, 1] }""", "box is not three sizes above zero")]
    [InlineData("""{ "file": "Solids/None.slsolid" }""", "file Solids/None.slsolid can't be read")]
    [InlineData("""{ "points": [[0, 0, 0]], "faces": [] }""", "can't be read")]
    public void TellsWhatIsWrongWithARowItCannotRead(string row, string told)
    {
        _builder.WithScene("{ \"id\": \"0000000000000005\", \"transform\": {}, \"solid\": " + row + " }").Build();

        _builder.Solids.Count.Should().Be(0);
        _builder.Warnings().Should().Contain(told);
    }

    [Fact]
    public void ABodyThatIsNoneItKnowsIsToldAndStatic()
    {
        _builder.WithScene("{ \"id\": \"0000000000000005\", \"transform\": {}, \"solid\": { \"box\": [1, 1, 1], \"body\": \"floating\" } }").Build();

        _builder.Solids.GetDescription(_builder.Find(5)).Body.Should().Be(SolidBodyType.Static);
        _builder.Warnings().Should().Contain("body 'floating' is none of");
    }

    [Fact]
    public void RefusesASecondSolidOrOneOnAnEntityWithABody()
    {
        Game game = _builder.Build();
        Entity entity = _builder.AddEntity(Vector3.Zero);
        SolidDescription box = SolidDescription.OfBox(Vector3.One);
        game.Solids.Add(entity, in box);
        Entity other = _builder.AddEntity(Vector3.Zero);
        ShapeHandle shape = game.Physics.Shapes.AddBox(Vector3.One);
        BodyDescription body = BodyDescription.Of(BodyKindType.Static, shape);
        game.Physics.AddBody(other, in body);

        Action second = () => game.Solids.Add(entity, in box);
        Action withBody = () => game.Solids.Add(other, in box);

        second.Should().Throw<InvalidOperationException>();
        withBody.Should().Throw<InvalidOperationException>();
    }
}
