using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Architect.Tests;

/// <summary>What the ear knows of a building.</summary>
public sealed class BuildingSoundTests : IDisposable
{
    private const string Door = "{ \"id\": 9, \"wall\": 5, \"along\": 3, \"width\": 1, \"height\": 2, \"door\": { \"leaves\": 1 } }";

    private readonly ArchitectExtensionTestsBuilder _builder = new ArchitectExtensionTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void WhoGoesUpstairsIsInAnotherRoomToTheEar()
    {
        string stairs = "\"rooms\": [ { \"name\": \"Hall\", \"x\": 4, \"z\": 3 } ], \"stairs\": [ { \"id\": 60, \"x\": 2, \"z\": 1.3, \"heading\": 90, \"width\": 1.2 } ]";
        string plan = ArchitectExtensionTestsBuilder.TwoStoreys(stairs, "\"rooms\": [ { \"name\": \"Loft\", \"x\": 4, \"z\": 3 } ]");
        _builder.WithBuilding(plan, string.Empty).Build();
        _builder.Run();
        Tag room = _builder.Game.Tags.Declare("Room");

        Entity below = _builder.Game.Physics.Triggers.FindAt(new Vector3(6, 1, 4), room);
        Entity above = _builder.Game.Physics.Triggers.FindAt(new Vector3(6, 4.2f, 4), room);

        below.Should().Be(_builder.FindPart("room.Hall"));
        above.Should().Be(_builder.FindPart("room.1.Loft"));
        _builder.Game.Physics.Triggers.FindAt(new Vector3(20, 1, 4), room).IsNone.Should().BeTrue();
    }

    [Fact]
    public void SoundPassesAStairsHoleBetweenTheStoreysAndNoOther()
    {
        string stairs = "\"stairs\": [ { \"id\": 60, \"x\": 2, \"z\": 1.3, \"heading\": 90, \"width\": 1.2 } ]";
        _builder.WithBuilding(ArchitectExtensionTestsBuilder.TwoStoreys(stairs, string.Empty), string.Empty).Build();

        IReadOnlyList<BuildingPortal> portals = _builder.Buildings.Portals;

        portals.Should().ContainSingle();
        portals[0].ClosedLoss.Should().Be(0);
        portals[0].Portal.Should().Be(_builder.FindPart("portal.1.floor"));
        Vector3 place = _builder.Game.Transforms.GetWorldPosition(portals[0].Portal);
        place.Y.Should().BeApproximately(3.1f, 0.001f, "the middle of the floor's thickness");
        Vector3 way = Vector3.Transform(Vector3.UnitZ, _builder.Game.Transforms.GetWorldRotation(portals[0].Portal));
        way.Y.Should().BeApproximately(1, 0.001f);
    }

    [Fact]
    public void ADoorsWayIsShutByItsLeafAndGoesWithTheOpening()
    {
        _builder.WithBuilding(ArchitectExtensionTestsBuilder.Room(Door), string.Empty).Build();
        BuildingPortal portal = _builder.Buildings.Portals.Should().ContainSingle().Subject;
        long changes = _builder.Buildings.PortalChanges;

        portal.Leaf.Should().Be(_builder.FindPart("door.9.leaf"));
        portal.ClosedLoss.Should().Be(8);
        portal.Size.Should().Be(new Vector2(1, 2));
        Vector3 place = _builder.Game.Transforms.GetWorldPosition(portal.Portal);
        Vector3.Distance(place, new Vector3(3, 1, 0)).Should().BeLessThan(0.001f);

        _builder.ReadAgain(_builder.Building, "building", ArchitectExtensionTestsBuilder.Room(string.Empty));
        _builder.Run();

        _builder.Buildings.Portals.Should().BeEmpty();
        _builder.Buildings.PortalChanges.Should().BeGreaterThan(changes);
        _builder.Game.Entities.IsAlive(portal.Portal).Should().BeFalse();
    }
}
