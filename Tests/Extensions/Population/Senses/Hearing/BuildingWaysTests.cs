using System.Numerics;
using Straylight.Extensions.Architect;
using Straylight.Framework.Audio;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Senses.Tests.Hearing;

/// <summary>Sound in a house: its rooms, its doors and the holes in its floors.</summary>
public sealed class BuildingWaysTests : IDisposable
{
    private const string Walls = "\"corners\": [ { \"id\": 1, \"x\": 0, \"z\": 0 }, { \"id\": 2, \"x\": 8, \"z\": 0 }, { \"id\": 3, \"x\": 8, \"z\": 6 }, { \"id\": 4, \"x\": 0, \"z\": 6 } ], " +
        "\"walls\": [ { \"id\": W1, \"from\": 1, \"to\": 2, \"outside\": true }, { \"id\": W2, \"from\": 2, \"to\": 3, \"outside\": true }, " +
        "{ \"id\": W3, \"from\": 3, \"to\": 4, \"outside\": true }, { \"id\": W4, \"from\": 4, \"to\": 1, \"outside\": true } ]";

    private const string Door = "\"openings\": [ { \"id\": 9, \"wall\": 11, \"along\": 4, \"width\": 1, \"height\": 2, \"door\": { \"leaves\": 1 } } ]";

    private readonly SensesExtensionTestsBuilder _builder = new SensesExtensionTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void FromUpstairsItComesDownTheStairsHole()
    {
        BuildHouse("{ \"id\": 40, \"points\": [ [5, 2], [7, 2], [7, 4], [5, 4] ] }");
        Vector3 loft = new Vector3(6, 4.5f, 5);
        Vector3 hall = new Vector3(6, 1.5f, 5);
        Vector3 hole = new Vector3(6, 3.1f, 3);

        float way = _builder.Senses.Sounds.GetPath(loft, hall);

        way.Should().BeApproximately(Vector3.Distance(loft, hole) + Vector3.Distance(hole, hall), 0.001f);
    }

    [Fact]
    public void AShutDoorIsEightMetresLongerAndARoomRingsByItsSize()
    {
        BuildHouse(string.Empty);
        Vector3 outside = new Vector3(4, 1, -3);
        Vector3 hall = new Vector3(4, 1, 3);

        _builder.Senses.Sounds.GetPath(outside, hall).Should().BeApproximately(6 + 8, 0.001f);
        BuildingTable buildings = _builder.Architect!.Buildings;
        Entity room = _builder.Game.Physics.Triggers.FindAt(hall, _builder.Tag("Room"));
        buildings.FindBuilding(room).IsNone.Should().BeFalse();
        AudioRoom rings = new AudioRoom();
        _builder.Game.Audio!.Rooms.TryGet(room, ref rings).Should().BeTrue();
        rings.Wet.Should().Be(0.3f);
        rings.Size.Should().BeInRange(0.1f, 0.5f);
    }

    private void BuildHouse(string hole)
    {
        string holes = string.Empty;
        if (hole.Length > 0)
        {
            holes = ", \"holes\": [ " + hole + " ]";
        }

        string ground = "{ \"id\": 0, \"level\": 0, \"height\": 3, " + Number(Walls, 1) + ", " + Door + ", \"rooms\": [ { \"name\": \"Hall\", \"x\": 4, \"z\": 3 } ] }";
        string upper = "{ \"id\": 1, \"level\": 3.2, \"height\": 3, " + Number(Walls, 2) + holes + ", \"rooms\": [ { \"name\": \"Loft\", \"x\": 4, \"z\": 5 } ] }";
        string plan = "{ \"wall\": 0.3, \"floor\": 0.2, \"storeys\": [ " + ground + ", " + upper + " ] }";
        _builder.WithSound().WithArchitect().WithScene("{ \"entities\": [ { \"id\": \"00000000000000b1\", \"name\": \"House\", \"building\": " + plan + " } ] }").Build();
        _builder.Frame();
        _builder.Frame();
        _builder.Frame();
    }

    // Walls 11 to 14 on the ground and 21 to 24 upstairs.
    private static string Number(string walls, int storey)
    {
        return walls.Replace("W", storey.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }
}
