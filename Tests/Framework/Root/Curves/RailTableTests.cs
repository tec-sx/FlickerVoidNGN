using System.Numerics;
using System.Text;
using System.Text.Json;
using Straylight.Framework.Curves;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Tests.Curves;

public sealed class RailTableTests
{
    private const string Yard = """
        {
          "entities": [
            { "id": "00000000000000b1", "name": "Tram Line", "transform": { "position": [0, 0, 5] },
              "rail": { "points": [[0, 0, 0], [10, 0, 0], [10, 0, 10]], "closed": true } },
            { "id": "00000000000000b2", "name": "Broken", "rail": { "points": [] } },
            { "id": "00000000000000b3", "name": "Patrol", "rail": { "points": [[1, 0, 0], [2, 0, 0]] } }
          ]
        }
        """;

    [Fact]
    public void ARailIsLaidInItsEntitysSpace()
    {
        using RailTableTestsBuilder builder = new RailTableTestsBuilder();
        RailTable rails = builder.Build();
        Quaternion quarter = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2);
        Entity entity = builder.Place(new Vector3(10, 0, 0), quarter);

        rails.Add(entity, new Rail(new Vector3[] { new Vector3(0, 0, 0), new Vector3(4, 0, 0) }, false));

        rails.Has(entity).Should().BeTrue();
        rails.Count.Should().Be(1);
        Vector3 end = rails.GetWorldPoint(entity, 4);
        Vector3.Distance(end, new Vector3(10, 0, -4)).Should().BeLessThan(1e-3f, "a quarter turn about up takes x to -z");
        Vector3 way = rails.GetWorldDirection(entity, 2);
        Vector3.Distance(way, new Vector3(0, 0, -1)).Should().BeLessThan(1e-3f);
        rails.FindNearest(entity, new Vector3(12, 5, -3)).Should().BeApproximately(3, 1e-3f);
    }

    [Fact]
    public void ARailFollowsItsEntityWhenTheEntityMoves()
    {
        using RailTableTestsBuilder builder = new RailTableTestsBuilder();
        RailTable rails = builder.Build();
        Entity entity = builder.Place(Vector3.Zero, Quaternion.Identity);
        rails.Add(entity, new Rail(new Vector3[] { new Vector3(0, 0, 0), new Vector3(4, 0, 0) }, false));

        Transform moved = Transform.Identity;
        moved.Position = new Vector3(0, 3, 0);
        builder.Transforms.SetLocal(entity, in moved);

        rails.GetWorldPoint(entity, 0).Should().Be(new Vector3(0, 3, 0));
    }

    [Fact]
    public void ScenesGiveRailsAndAreToldOfOneWithNoPoints()
    {
        using RailTableTestsBuilder builder = new RailTableTestsBuilder().WithFile("Scenes/Yard.slscene", Yard);
        RailTable rails = builder.Build();

        builder.Scenes.Load("Scenes/Yard.slscene");

        Entity line = builder.Find(0xb1);
        rails.Get(line)!.PointCount.Should().Be(3);
        rails.Get(line)!.IsClosed.Should().BeTrue();
        rails.GetWorldPoint(line, 0).Should().Be(new Vector3(0, 0, 5));
        rails.Has(builder.Find(0xb2)).Should().BeFalse();
        rails.Get(builder.Find(0xb3))!.IsClosed.Should().BeFalse();
        builder.LogText().Should().Contain("Broken").And.Contain("rail");
    }

    [Fact]
    public void ARailIsWrittenBackAsItWasRead()
    {
        using RailTableTestsBuilder builder = new RailTableTestsBuilder().WithFile("Scenes/Yard.slscene", Yard);
        RailTable rails = builder.Build();
        builder.Scenes.Load("Scenes/Yard.slscene");
        ComponentKind kind = builder.Kinds.Find("rail")!;

        string line = Write(kind, builder.Find(0xb1));
        string patrol = Write(kind, builder.Find(0xb3));

        line.Should().Be("{\"points\":[[0,0,0],[10,0,0],[10,0,10]],\"closed\":true}");
        patrol.Should().Be("{\"points\":[[1,0,0],[2,0,0]]}");
    }

    [Fact]
    public void DestroyedEntitiesLeaveTheirRails()
    {
        using RailTableTestsBuilder builder = new RailTableTestsBuilder();
        RailTable rails = builder.Build();
        Entity first = builder.Place(Vector3.Zero, Quaternion.Identity);
        Entity second = builder.Place(Vector3.One, Quaternion.Identity);
        rails.Add(first, new Rail(new Vector3[] { Vector3.Zero }, false));
        rails.Add(second, new Rail(new Vector3[] { Vector3.One }, false));

        rails.RemoveDestroyed(new Entity[] { first });
        rails.Remove(second);

        rails.Count.Should().Be(0);
        rails.Get(first).Should().BeNull();
    }

    private static string Write(ComponentKind kind, Entity entity)
    {
        using MemoryStream stream = new MemoryStream();
        using (Utf8JsonWriter writer = new Utf8JsonWriter(stream))
        {
            kind.Write(entity, writer);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
