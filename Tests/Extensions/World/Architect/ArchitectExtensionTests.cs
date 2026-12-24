using System.Numerics;
using System.Text.Json;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Architect.Making;
using Straylight.Extensions.Architect.Plans;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Solids;
using Straylight.Framework.Scenes;

namespace Straylight.Extensions.Architect.Tests;

public sealed class ArchitectExtensionTests
{
    private const string Doorway = "{ \"id\": 11, \"wall\": 5, \"along\": 3, \"width\": 1, \"height\": 2.1, \"anchor\": \"bottom\" }";

    [Fact]
    public void ARoomOfFourWallsMakesItsFloorWallsAndRoomUnderTheBuilding()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string plan = ArchitectExtensionTestsBuilder.Room(string.Empty);
        builder.WithBuilding(plan, string.Empty).Build();

        IReadOnlyList<Entity> parts = builder.Buildings.GetParts(builder.Building);
        parts.Count.Should().Be(6, builder.LogText());
        string[] names = new string[] { "floor", "wall.5", "wall.6", "wall.7", "wall.8", "room.Room" };
        for (int i = 0; i < names.Length; i++)
        {
            Entity part = builder.FindPart(names[i]);
            part.IsNone.Should().BeFalse(names[i] + " is made");
            builder.Game.Transforms.GetParent(part).Should().Be(builder.Building);
        }

        Entity floor = builder.FindPart("floor");
        Bounds bounds = builder.Game.Solids.Get(floor).GetBounds();
        bounds.Min.X.Should().BeApproximately(-0.15f, 0.01f);
        bounds.Max.X.Should().BeApproximately(6.15f, 0.01f);
        bounds.Min.Y.Should().BeApproximately(-0.2f, 0.01f);
        bounds.Max.Y.Should().BeApproximately(0, 0.01f);
        builder.CountWarnings().Should().Be(0, builder.LogText());
    }

    [Fact]
    public void APlanWithCornersOnTopOfEachOtherIsAProblemNotAFailure()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string room = ArchitectExtensionTestsBuilder.Room(string.Empty);
        string plan = room.Replace("{ \"id\": 3, \"x\": 6, \"z\": 4 }", "{ \"id\": 3, \"x\": 6, \"z\": 0 }");
        builder.WithBuilding(plan, string.Empty).Build();
        builder.Run();

        builder.CountWarnings().Should().BeGreaterThan(0, builder.LogText());
    }

    [Fact]
    public void ADoorwayLeavesItsWallOpenWhereItIs()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string plan = ArchitectExtensionTestsBuilder.Room(Doorway);
        builder.WithBuilding(plan, string.Empty).Build();
        builder.Run();

        float through = builder.CastAlongZ(3, 1, -2, 20);
        float beside = builder.CastAlongZ(1, 1, -2, 20);
        float over = builder.CastAlongZ(3, 2.5f, -2, 20);

        through.Should().BeApproximately(5.85f, 0.02f, "the ray passes the doorway and meets the far wall");
        beside.Should().BeApproximately(1.85f, 0.02f);
        over.Should().BeApproximately(1.85f, 0.02f, "the wall goes on over the doorway");
        builder.CountWarnings().Should().Be(0, builder.LogText());
    }

    [Fact]
    public void AnArchedWindowKeepsTheWallInItsRoundTopCorners()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string window = "{ \"id\": 11, \"wall\": 5, \"along\": 3, \"width\": 1, \"height\": 1.2, \"anchor\": \"free\", \"lift\": 0.9, \"corners\": [1, 1, 0, 0] }";
        string plan = ArchitectExtensionTestsBuilder.Room(window);
        builder.WithBuilding(plan, string.Empty).Build();
        builder.Run();

        float middle = builder.CastAlongZ(3, 1.5f, -2, 20);
        float topLeft = builder.CastAlongZ(2.55f, 2.05f, -2, 20);
        float topRight = builder.CastAlongZ(3.45f, 2.05f, -2, 20);
        float bottomLeft = builder.CastAlongZ(2.55f, 0.95f, -2, 20);
        float under = builder.CastAlongZ(3, 0.5f, -2, 20);

        middle.Should().BeApproximately(5.85f, 0.02f);
        topLeft.Should().BeApproximately(1.85f, 0.02f, "the arch's corner is wall");
        topRight.Should().BeApproximately(1.85f, 0.02f);
        bottomLeft.Should().BeApproximately(5.85f, 0.02f, "the bottom corners are square");
        under.Should().BeApproximately(1.85f, 0.02f, "the wall stands under the window");
    }

    [Theory]
    [InlineData(CornerProfileType.Round, 0)]
    [InlineData(CornerProfileType.Pointed, 1)]
    [InlineData(CornerProfileType.Straight, 0)]
    [InlineData(CornerProfileType.Scooped, 0)]
    public void EveryCornerProfileRunsFromTheSideToTheTopInsideItsBox(CornerProfileType profile, float amount)
    {
        Span<Vector2> points = stackalloc Vector2[CornerOutline.Segments + 1];

        int count = CornerOutline.Write(profile, amount, points);

        points[0].Should().Be(new Vector2(0, 1));
        points[count - 1].Should().Be(new Vector2(1, 0));
        for (int i = 0; i < count; i++)
        {
            points[i].X.Should().BeInRange(-0.0001f, 1.0001f);
            points[i].Y.Should().BeInRange(-0.0001f, 1.0001f);
        }
    }

    [Fact]
    public void AFittingStandsInItsOpeningWhichKeepsItsOwnSize()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string opening = "{ \"id\": 11, \"wall\": 5, \"along\": 3, \"width\": 2, \"height\": 2.1, \"anchor\": \"bottom\", \"fitting\": \"00000000000000c1\" }";
        string fitting = "{ \"id\": \"00000000000000c1\", \"name\": \"Gate\", \"fitting\": { \"width\": 1.4, \"height\": 2.2, \"anchor\": \"bottom\" } }";
        string plan = ArchitectExtensionTestsBuilder.Room(opening);
        builder.WithBuilding(plan, fitting).Build();
        builder.Run();

        Entity gate = builder.Find("00000000000000c1");
        builder.Game.Transforms.GetParent(gate).Should().Be(builder.Building);
        Vector3 position = builder.Game.Transforms.GetWorldPosition(gate);
        position.X.Should().BeApproximately(3, 0.001f);
        position.Y.Should().BeApproximately(0, 0.001f);
        position.Z.Should().BeApproximately(0, 0.001f);
        float through = builder.CastAlongZ(2.2f, 1, -2, 20);
        through.Should().BeApproximately(5.85f, 0.02f, "the hole is as wide as the plan's opening, which an edit changes at once");
        builder.CountWarnings().Should().Be(0, builder.LogText());
    }

    [Fact]
    public void AFittingsFrameStandsUnderItAndTheFittingKindPlacesItsEntities()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string opening = "{ \"id\": 11, \"wall\": 5, \"along\": 3, \"width\": 1, \"height\": 2.1, \"anchor\": \"bottom\", \"frame\": 0.06, \"glass\": false, " +
            "\"fitting\": \"00000000000000c1\" }";
        string fitting = "{ \"id\": \"00000000000000c1\", \"name\": \"Gate\", \"fitting\": { \"width\": 1, \"height\": 2.1, \"anchor\": \"bottom\" } }";
        string plan = ArchitectExtensionTestsBuilder.Room(opening);
        builder.WithBuilding(plan, fitting).Build();
        builder.Run();

        Entity gate = builder.Find("00000000000000c1");
        Entity frame = builder.FindPart("frame.11");
        frame.IsNone.Should().BeFalse(builder.LogText());
        builder.Game.Transforms.GetParent(frame).Should().Be(gate, "a click on the frame picks the fitting");
        Vector3 position = builder.Game.Transforms.GetWorldPosition(frame);
        position.X.Should().BeApproximately(3, 0.001f);
        builder.Game.Components.Find(FittingKind.Key)!.PlacesEntity.Should().BeTrue("the building stands its fittings in their openings");
        builder.CountWarnings().Should().Be(0, builder.LogText());
    }

    [Fact]
    public void AnOpeningsOwnDoorMakesItsLeafOnAHingeAndItsFrame()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string opening = "{ \"id\": 11, \"wall\": 5, \"along\": 3, \"width\": 1.2, \"height\": 2.1, \"anchor\": \"bottom\", \"frame\": 0.06, \"glass\": false, " +
            "\"door\": { \"leaves\": 1, \"motion\": \"swing\", \"hinge\": \"right\", \"opens\": \"out\", \"angle\": 90 } }";
        string plan = ArchitectExtensionTestsBuilder.Room(opening);
        builder.WithBuilding(plan, string.Empty).Build();
        builder.Run();

        List<Entity> leaves = new List<Entity>();
        builder.Buildings.GetLeaves(builder.Building, 11, leaves).Should().Be(1, builder.LogText());
        builder.Game.Transforms.GetParent(leaves[0]).Should().Be(builder.Building);
        builder.FindPart("frame.11").IsNone.Should().BeFalse();
        builder.FindPart("door.11.leaf").Should().Be(leaves[0]);
        float shut = builder.CastAlongZ(3, 1, -2, 20);
        shut.Should().BeLessThan(2.1f, "the shut leaf fills the doorway");

        builder.Buildings.OpenDoor(builder.Building, 11, true);
        builder.Run(2);

        float open = builder.CastAlongZ(3, 1, -2, 20);
        open.Should().BeApproximately(5.85f, 0.02f, "the leaf has swung out of the doorway");
        builder.CountWarnings().Should().Be(0, builder.LogText());
    }

    [Fact]
    public void ADoorLeftOpenIsOpenInTheLoadedGame()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string door = "\"wall\": 5, \"width\": 1, \"height\": 2.1, \"anchor\": \"bottom\", \"door\": { \"motion\": \"swing\", \"hinge\": \"right\", \"opens\": \"out\", \"angle\": 90 } }";
        string plan = ArchitectExtensionTestsBuilder.Room("{ \"id\": 11, \"along\": 1.5, " + door + ", { \"id\": 12, \"along\": 4.5, " + door);
        builder.WithBuilding(plan, string.Empty).Build();
        builder.Run();
        builder.Buildings.OpenDoor(builder.Building, 11, true);
        builder.Run(2);

        builder.SaveAndLoad();
        builder.Run(0.1f);

        builder.CastAlongZ(1.5f, 1, -2, 20).Should().BeApproximately(5.85f, 0.02f, "that one was left open");
        builder.CastAlongZ(4.5f, 1, -2, 20).Should().BeLessThan(2.1f, "the other was shut");
        builder.CountWarnings().Should().Be(0, builder.LogText());
    }

    [Fact]
    public void ASlidingDoorSlidesItsLeafAsideWhenOpened()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string opening = "{ \"id\": 11, \"wall\": 5, \"along\": 3, \"width\": 1.2, \"height\": 2.1, \"anchor\": \"bottom\", \"frame\": 0, \"glass\": false, " +
            "\"door\": { \"motion\": \"slide\", \"slide\": \"left\", \"opens\": \"out\" } }";
        string plan = ArchitectExtensionTestsBuilder.Room(opening);
        builder.WithBuilding(plan, string.Empty).Build();
        builder.Run();

        float shut = builder.CastAlongZ(3, 1, -2, 20);
        shut.Should().BeLessThan(1.85f, "the leaf lies over the wall's outer face");

        builder.Buildings.OpenDoor(builder.Building, 11, true);
        builder.Run(2.5f);

        float open = builder.CastAlongZ(3, 1, -2, 20);
        open.Should().BeApproximately(5.85f, 0.02f, "the leaf has slid off the doorway");
        builder.CountWarnings().Should().Be(0, builder.LogText());
    }

    [Fact]
    public void ADoubleDoorMakesTwoLeavesInTheFittingItStandsIn()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string opening = "{ \"id\": 11, \"wall\": 5, \"along\": 3, \"width\": 1.6, \"height\": 2.2, \"anchor\": \"bottom\", \"fitting\": \"00000000000000c1\" }";
        string placed = "{ \"id\": \"00000000000000c1\", \"name\": \"Gate\", \"template\": \"" + ArchitectExtension.Fittings + "DoubleDoor.slentity\" }";
        string plan = ArchitectExtensionTestsBuilder.Room(opening);
        builder.WithBuilding(plan, placed).Build();
        builder.Run();

        Entity gate = builder.Find("00000000000000c1");
        List<Entity> leaves = new List<Entity>();
        builder.Buildings.GetLeaves(builder.Building, 11, leaves).Should().Be(2, "an opening with no look of its own takes its fitting's");
        builder.Game.Transforms.GetParent(leaves[0]).Should().Be(gate);
        builder.Game.Transforms.GetParent(leaves[1]).Should().Be(gate);
        builder.Buildings.OpenDoor(gate, true).Should().BeTrue();
        builder.CountWarnings().Should().Be(0, builder.LogText());
    }

    [Fact]
    public void AWindowWithoutGlassStaysAWindowAndAnOldPlansGlassReadsAsOne()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string bare = "{ \"id\": 11, \"wall\": 5, \"along\": 2, \"width\": 1, \"height\": 1.2, \"anchor\": \"free\", \"lift\": 0.9, \"frame\": 0, \"window\": true, \"glass\": false }";
        string old = "{ \"id\": 12, \"wall\": 5, \"along\": 4.5, \"width\": 1, \"height\": 1.2, \"anchor\": \"free\", \"lift\": 0.9, \"frame\": 0, \"glass\": true }";
        string plan = ArchitectExtensionTestsBuilder.Room(bare + ", " + old);
        builder.WithBuilding(plan, string.Empty).Build();

        string written = builder.Write(builder.Building, BuildingKind.Key);
        BuildingPlan read;
        string problem;
        using JsonDocument document = JsonDocument.Parse(written);
        PlanJson.TryRead(document.RootElement, out read, out problem).Should().BeTrue(problem);

        PlanOpening open = read.Storeys[0].Openings[0];
        PlanOpening glazed = read.Storeys[0].Openings[1];
        open.Window.Should().BeTrue();
        open.Glass.Should().BeFalse();
        glazed.Window.Should().BeTrue("a plan written before the key reads a glazed opening as a window");
        builder.FindPart("glass.11").IsNone.Should().BeTrue("a window without glass is an open hole");
        builder.FindPart("glass.12").IsNone.Should().BeFalse();
    }

    [Fact]
    public void ThePlanIsWrittenAsItWasRead()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string arch = "{ \"id\": 11, \"wall\": 5, \"along\": 3, \"width\": 1, \"height\": 2.1, \"anchor\": \"bottom\", " +
            "\"corners\": [ { \"size\": [1, 0.5], \"profile\": \"pointed\", \"amount\": 0.5 }, 1, 0, 0 ] }";
        string plan = ArchitectExtensionTestsBuilder.Room(arch);
        builder.WithBuilding(plan, string.Empty).Build();

        string written = builder.Write(builder.Building, BuildingKind.Key);
        BuildingPlan read;
        string problem;
        using JsonDocument document = JsonDocument.Parse(written);
        PlanJson.TryRead(document.RootElement, out read, out problem).Should().BeTrue(problem);

        read.Storeys.Should().HaveCount(1);
        PlanStorey storey = read.Storeys[0];
        storey.Corners.Should().HaveCount(4);
        storey.Walls.Should().HaveCount(4);
        storey.Rooms.Should().HaveCount(1);
        PlanOpening opening = storey.Openings[0];
        opening.Along.Should().BeApproximately(3, 0.0001f);
        opening.Corners[0].Profile.Should().Be(CornerProfileType.Pointed);
        opening.Corners[0].Amount.Should().BeApproximately(0.5f, 0.0001f);
        opening.Corners[0].Up.Should().BeApproximately(0.5f, 0.0001f);
        opening.Corners[1].Across.Should().BeApproximately(1, 0.0001f);
        opening.Corners[2].IsSquare.Should().BeTrue();
    }

    [Fact]
    public void APlanReadAgainKeepsThePartsStillMadeAndDropsTheRest()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string plan = ArchitectExtensionTestsBuilder.Room(string.Empty);
        builder.WithBuilding(plan, string.Empty).Build();
        Entity floor = builder.FindPart("floor");
        Entity wall = builder.FindPart("wall.5");
        Entity dropped = builder.FindPart("wall.7");

        // Wall 7 goes: the room is open to the north, so its floor and room are not made either.
        string changed = plan.Replace("{ \"id\": 7, \"from\": 3, \"to\": 4, \"outside\": true }, ", string.Empty);
        builder.ReadAgain(builder.Building, BuildingKind.Key, changed);
        builder.Run();

        builder.FindPart("wall.5").Should().Be(wall);
        builder.FindPart("wall.7").IsNone.Should().BeTrue();
        builder.Game.Entities.IsAlive(dropped).Should().BeFalse();
        builder.Game.Entities.IsAlive(wall).Should().BeTrue();
        builder.Game.Entities.IsAlive(floor).Should().BeFalse("an open outline makes no floor");

        builder.ReadAgain(builder.Building, BuildingKind.Key, plan);
        builder.Run();
        builder.FindPart("wall.7").IsNone.Should().BeFalse();
        builder.FindPart("wall.5").Should().Be(wall);
    }

    [Fact]
    public void AnEditLeavesThePartsItDoesNotTouchAsTheyAre()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        builder.WithBuilding(ArchitectExtensionTestsBuilder.TwoRooms(true), string.Empty).Build();
        SolidTable solids = builder.Game.Solids;
        Entity moved = builder.FindPart("wall.6");
        Entity left = builder.FindPart("wall.8");
        Solid movedBefore = solids.Get(moved);
        Solid leftBefore = solids.Get(left);

        BuildingPlan plan = builder.Buildings.GetPlan(builder.Building);
        plan.Storeys[0].Corners[1].X = 7;
        plan.Storeys[0].Corners[2].X = 7;
        builder.Buildings.Set(builder.Building, plan, new List<string>());

        solids.Get(left).Should().BeSameAs(leftBefore, "the far wall comes out as it was");
        solids.Get(moved).Should().NotBeSameAs(movedBefore);
        solids.Get(moved).GetBounds().Max.X.Should().BeGreaterThan(7);
        builder.FindPart("wall.6").Should().Be(moved);
    }

    [Fact]
    public void AnEditElsewhereLeavesADoorOpenAndOneOfItsOwnHangsItAgain()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string opening = "{ \"id\": 11, \"wall\": 5, \"along\": 3, \"width\": 1.2, \"height\": 2.1, \"anchor\": \"bottom\", " +
            "\"door\": { \"leaves\": 1, \"motion\": \"swing\", \"hinge\": \"right\", \"opens\": \"out\", \"angle\": 90 } }";
        builder.WithBuilding(ArchitectExtensionTestsBuilder.Room(opening), string.Empty).Build();
        builder.Run();
        builder.Buildings.OpenDoor(builder.Building, 11, true);
        builder.Run(2);

        BuildingPlan plan = builder.Buildings.GetPlan(builder.Building);
        plan.Storeys[0].Corners[2].Z = 5;
        plan.Storeys[0].Corners[3].Z = 5;
        builder.Buildings.Set(builder.Building, plan, new List<string>());
        builder.Run();
        float open = builder.CastAlongZ(3, 1, -2, 20);
        builder.Buildings.OpenDoor(builder.Building, 11, false);
        builder.Run(2);
        float shut = builder.CastAlongZ(3, 1, -2, 20);
        builder.Buildings.OpenDoor(builder.Building, 11, true);
        builder.Run(2);
        plan.Storeys[0].Openings[0].Along = 4;
        builder.Buildings.Set(builder.Building, plan, new List<string>());
        builder.Run();
        float moved = builder.CastAlongZ(4, 1, -2, 20);

        open.Should().BeApproximately(6.85f, 0.02f, "the back wall went a metre back and the leaf stayed open");
        shut.Should().BeLessThan(2.1f, "its joint still turns it");
        moved.Should().BeLessThan(2.1f, "a door moved along its wall is hung anew, shut");
        builder.CountWarnings().Should().Be(0, builder.LogText());
    }

    [Fact]
    public void APartTakenAwayAndBroughtBackInOneFrameIsMadeAgain()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        builder.WithBuilding(ArchitectExtensionTestsBuilder.TwoRooms(true), string.Empty).Build();
        BuildingPlan plan = builder.Buildings.GetPlan(builder.Building);
        PlanWall wall = plan.Storeys[0].Walls[6];

        plan.Storeys[0].Walls.RemoveAt(6);
        builder.Buildings.Set(builder.Building, plan, new List<string>());
        plan.Storeys[0].Walls.Add(wall);
        builder.Buildings.Set(builder.Building, plan, new List<string>());
        builder.Run();

        builder.FindPart("wall.13").IsNone.Should().BeFalse("several edits of a drag come in one frame");
        builder.CountWarnings().Should().Be(0, builder.LogText());
    }

    [Fact]
    public void AnotherMaterialOfThePlanIsPutOnItsWalls()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        builder.WithBuilding(ArchitectExtensionTestsBuilder.Room(string.Empty), string.Empty).Build();
        BuildingPlan plan = builder.Buildings.GetPlan(builder.Building);

        plan.Material = "Materials/Brick.slmat";
        builder.Buildings.Set(builder.Building, plan, new List<string>());

        Entity wall = builder.FindPart("wall.5");
        builder.Game.Solids.GetDescription(wall).Material.Should().Be("Materials/Brick.slmat");
    }

    [Fact]
    public void DestroyingTheBuildingDestroysItsParts()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string plan = ArchitectExtensionTestsBuilder.Room(Doorway);
        builder.WithBuilding(plan, string.Empty).Build();
        Entity building = builder.Building;
        Entity wall = builder.FindPart("wall.5");

        builder.Game.Entities.Destroy(building);
        builder.Run();

        builder.Game.Entities.IsAlive(wall).Should().BeFalse();
        builder.Buildings.Count.Should().Be(0);
        builder.Game.Solids.Count.Should().Be(0);
    }

    [Fact]
    public void ASceneUnloadedAndLoadedAgainAtOnceMakesTheBuildingAgain()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string plan = ArchitectExtensionTestsBuilder.Room(Doorway);
        builder.WithBuilding(plan, string.Empty).Build();
        Scene first = builder.Game.Scenes.Main!;

        builder.Game.Scenes.Unload(first);
        Scene? again;
        string problem;
        bool loaded = builder.Game.Scenes.TryLoad("Start.slscene", out again, out problem);
        builder.Run();

        loaded.Should().BeTrue(problem);
        builder.Buildings.Count.Should().Be(1);
        builder.Game.Entities.IsAlive(builder.FindPart("wall.5")).Should().BeTrue();
    }

    [Fact]
    public void ThePlainPacksDoorCutsThePlansOpeningAndHangsItsLeafOnAHinge()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string opening = "{ \"id\": 11, \"wall\": 5, \"along\": 3, \"width\": 2, \"height\": 2.5, \"anchor\": \"bottom\", \"fitting\": \"00000000000000c1\" }";
        string door = "{ \"id\": \"00000000000000c1\", \"name\": \"Front Door\", \"template\": \"" + ArchitectExtension.Fittings + "Door.slentity\" }";
        string plan = ArchitectExtensionTestsBuilder.Room(opening);
        builder.WithBuilding(plan, door).Build();
        builder.Run();

        Entity root = builder.Find("00000000000000c1");
        List<Entity> leaves = new List<Entity>();
        builder.Buildings.GetLeaves(builder.Building, 11, leaves).Should().Be(1, builder.LogText());
        builder.Game.Transforms.GetParent(leaves[0]).Should().Be(root);
        Vector3 position = builder.Game.Transforms.GetWorldPosition(root);
        position.X.Should().BeApproximately(3, 0.001f);
        float beside = builder.CastAlongZ(1.8f, 1, -2, 20);
        beside.Should().BeApproximately(1.85f, 0.02f);
        float leafHit = builder.CastAlongZ(2.2f, 1, -2, 20);
        leafHit.Should().BeLessThan(2.1f, "the shut leaf fills the plan's two metres");
        builder.CountWarnings().Should().Be(0, builder.LogText());
    }

    [Theory]
    [InlineData("DoubleDoor.slentity")]
    [InlineData("SlidingDoor.slentity")]
    [InlineData("Window.slentity")]
    public void EveryFittingOfThePlainPackStandsInAnOpening(string file)
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string opening = "{ \"id\": 11, \"wall\": 5, \"along\": 3, \"width\": 1, \"height\": 1, \"anchor\": \"free\", \"lift\": 0.9, \"fitting\": \"00000000000000c1\" }";
        string placed = "{ \"id\": \"00000000000000c1\", \"name\": \"Fitting\", \"template\": \"" + ArchitectExtension.Fittings + file + "\" }";
        string plan = ArchitectExtensionTestsBuilder.Room(opening);
        builder.WithBuilding(plan, placed).Build();
        builder.Run(0.5f);

        Entity root = builder.Find("00000000000000c1");
        builder.Game.Transforms.GetParent(root).Should().Be(builder.Building);
        Vector3 position = builder.Game.Transforms.GetWorldPosition(root);
        position.Y.Should().BeApproximately(0.9f, 0.001f);
        builder.CountWarnings().Should().Be(0, builder.LogText());
    }

    private const string StraightFront = "{ \"id\": 5, \"from\": 1, \"to\": 2, \"outside\": true }";

    private const string ArcedFront = "{ \"id\": 5, \"from\": 1, \"to\": 2, \"outside\": true, \"bulge\": -1, \"segments\": 12 }";

    [Fact]
    public void EachAreaTheWallsCloseHasItsOwnFloorAndOpeningOneTakesOnlyItsFloor()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string plan = ArchitectExtensionTestsBuilder.TwoRooms(true);
        builder.WithBuilding(plan, string.Empty).Build();
        builder.Run();

        Entity left = builder.FindPart("floor");
        Entity right = builder.FindPart("floor.1");
        left.IsNone.Should().BeFalse(builder.LogText());
        right.IsNone.Should().BeFalse("the inner wall splits the storey into two areas");
        Bounds first = builder.Game.Solids.Get(left).GetBounds();
        Bounds second = builder.Game.Solids.Get(right).GetBounds();
        float across = (first.Max.X - first.Min.X) + (second.Max.X - second.Min.X);
        across.Should().BeApproximately(6.3f, 0.01f, "the slabs meet on the inner wall's centre line and reach the outer walls' outer faces");

        string open = ArchitectExtensionTestsBuilder.TwoRooms(false);
        builder.ReadAgain(builder.Building, BuildingKind.Key, open);
        builder.Run();
        Entity kept = builder.FindPart("floor");
        Bounds shown = builder.Game.Solids.Get(kept).GetBounds();
        builder.FindPart("floor.1").IsNone.Should().BeTrue("the area opened by the missing wall has no floor");
        shown.Min.X.Should().BeApproximately(2.85f, 0.01f, "the closed area on the right keeps its floor, now under the whole inner wall, which has the open side beyond");
        shown.Max.X.Should().BeApproximately(6.15f, 0.01f);

        builder.ReadAgain(builder.Building, BuildingKind.Key, plan);
        builder.Run();
        builder.FindPart("floor.1").IsNone.Should().BeFalse("closing the area again makes its floor again");
    }

    [Fact]
    public void AWallWithALooseEndInsideAnAreaLeavesItsFloorWhole()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string room = ArchitectExtensionTestsBuilder.Room(string.Empty);
        string plan = room.Replace("{ \"id\": 4, \"x\": 0, \"z\": 4 }", "{ \"id\": 4, \"x\": 0, \"z\": 4 }, { \"id\": 20, \"x\": 3, \"z\": 2 }")
            .Replace("{ \"id\": 8, \"from\": 4, \"to\": 1, \"outside\": true }", "{ \"id\": 8, \"from\": 4, \"to\": 1, \"outside\": true }, { \"id\": 21, \"from\": 1, \"to\": 20 }");
        builder.WithBuilding(plan, string.Empty).Build();
        builder.Run();

        Entity floor = builder.FindPart("floor");
        floor.IsNone.Should().BeFalse(builder.LogText());
        Bounds bounds = builder.Game.Solids.Get(floor).GetBounds();
        bounds.Min.X.Should().BeApproximately(-0.15f, 0.01f);
        bounds.Max.X.Should().BeApproximately(6.15f, 0.01f);
        builder.FindPart("floor.1").IsNone.Should().BeTrue();
        builder.CountWarnings().Should().Be(0, builder.LogText());
    }

    [Fact]
    public void AnArcedWallBendsOutToItsBulgeAndTheFloorFollowsIt()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string room = ArchitectExtensionTestsBuilder.Room(string.Empty);
        string plan = room.Replace(StraightFront, ArcedFront);
        builder.WithBuilding(plan, string.Empty).Build();
        builder.Run();

        Bounds wall = builder.Game.Solids.Get(builder.FindPart("wall.5")).GetBounds();
        Bounds floor = builder.Game.Solids.Get(builder.FindPart("floor")).GetBounds();
        float middle = builder.CastAlongZ(3, 1, -3, 20);
        float end = builder.CastAlongZ(0.5f, 1, -3, 20);

        wall.Min.Z.Should().BeApproximately(-1.15f, 0.03f, "the arc's middle stands a metre out, and its outer side half the wall more");
        floor.Min.Z.Should().BeApproximately(-1.15f, 0.03f, "the floor reaches the arc's outer side");
        middle.Should().BeApproximately(1.85f, 0.03f);
        end.Should().BeGreaterThan(2.3f, "near its corner the arc is close to the straight line");
        builder.CountWarnings().Should().Be(0, builder.LogText());
    }

    [Fact]
    public void ADoorwayInAnArcedWallLeavesItOpenAlongTheCurve()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string room = ArchitectExtensionTestsBuilder.Room(Doorway);
        string plan = room.Replace(StraightFront, ArcedFront);
        builder.WithBuilding(plan, string.Empty).Build();
        builder.Run();

        float through = builder.CastAlongZ(3, 1, -3, 20);
        float over = builder.CastAlongZ(3, 2.5f, -3, 20);

        through.Should().BeApproximately(6.85f, 0.03f, "the ray passes the doorway and meets the far wall");
        over.Should().BeApproximately(1.85f, 0.03f, "the arc goes on over the doorway");
        builder.CountWarnings().Should().Be(0, builder.LogText());
    }

    [Fact]
    public void PillarsStandOnTheFloorAndCornerPillarsAtEachOutsideCorner()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string room = ArchitectExtensionTestsBuilder.Room(string.Empty);
        string pillars = "\"pillars\": [ { \"id\": 20, \"x\": 3, \"z\": 2, \"size\": 0.4, \"round\": true } ], \"cornerPillars\": true, \"rooms\": [";
        string plan = room.Replace("\"rooms\": [", pillars);
        builder.WithBuilding(plan, string.Empty).Build();
        builder.Run();

        Entity pillar = builder.FindPart("pillar.20");
        float toPillar = builder.CastAlongZ(3, 1, 0.5f, 10);
        Bounds corner = builder.Game.Solids.Get(builder.FindPart("corner.1")).GetBounds();

        pillar.IsNone.Should().BeFalse(builder.LogText());
        toPillar.Should().BeApproximately(1.3f, 0.02f, "the round pillar stands 0.2 m round its middle");
        builder.FindPart("corner.2").IsNone.Should().BeFalse();
        builder.FindPart("corner.3").IsNone.Should().BeFalse();
        builder.FindPart("corner.4").IsNone.Should().BeFalse();
        corner.Min.X.Should().BeApproximately(-0.25f, 0.01f);
        corner.Max.Y.Should().BeApproximately(3, 0.01f, "a pillar stands up to the storey's height");
        builder.CountWarnings().Should().Be(0, builder.LogText());
    }

    [Fact]
    public void AnArcAndPillarsAreWrittenAsTheyWereRead()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string room = ArchitectExtensionTestsBuilder.Room(string.Empty);
        string pillars = "\"pillars\": [ { \"id\": 20, \"x\": 3, \"z\": 2, \"size\": 0.6, \"round\": true } ], \"cornerPillars\": true, \"cornerPillarSize\": 0.7, \"rooms\": [";
        string arced = room.Replace(StraightFront, ArcedFront);
        string plan = arced.Replace("\"rooms\": [", pillars);
        builder.WithBuilding(plan, string.Empty).Build();

        string written = builder.Write(builder.Building, BuildingKind.Key);
        BuildingPlan read;
        string problem;
        using JsonDocument document = JsonDocument.Parse(written);
        PlanJson.TryRead(document.RootElement, out read, out problem).Should().BeTrue(problem);

        PlanStorey storey = read.Storeys[0];
        storey.Walls[0].Bulge.Should().BeApproximately(-1, 0.0001f);
        storey.Walls[0].Segments.Should().Be(12);
        storey.Walls[1].Segments.Should().Be(PlanWall.DefaultSegments);
        storey.Pillars.Should().HaveCount(1);
        storey.Pillars[0].Size.Should().BeApproximately(0.6f, 0.0001f);
        storey.Pillars[0].Round.Should().BeTrue();
        storey.CornerPillars.Should().BeTrue();
        storey.CornerPillarSize.Should().BeApproximately(0.7f, 0.0001f);
    }

    [Theory]
    [InlineData("\"width\": 1", "\"width\": 1000000", "width")]
    [InlineData("\"width\": 1", "\"width\": -1", "width")]
    [InlineData("\"along\": 3", "\"along\": \"x\"", "along")]
    [InlineData("\"wall\": 5", "\"wall\": 50", "in no wall")]
    [InlineData("\"anchor\": \"bottom\"", "\"anchor\": \"sideways\"", "anchor")]
    [InlineData("\"anchor\": \"bottom\"", "\"anchor\": \"bottom\", \"corners\": [ { \"size\": [\"x\", 1] }, 0, 0, 0 ]", "size")]
    public void AWrongOpeningIsToldAndTheRestOfTheBuildingStands(string right, string wrong, string told)
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string plan = ArchitectExtensionTestsBuilder.Room(Doorway.Replace(right, wrong));
        builder.WithBuilding(plan, string.Empty).Build();
        builder.Run();

        builder.LogText().Should().Contain(told);
        builder.FindPart("wall.6").IsNone.Should().BeFalse();
        builder.FindPart("floor").IsNone.Should().BeFalse();
    }

    [Fact]
    public void ToolsReadAPlanOnlyWhole()
    {
        string plan = ArchitectExtensionTestsBuilder.Room(Doorway.Replace("\"width\": 1", "\"width\": -1"));
        using JsonDocument document = JsonDocument.Parse(plan);
        BuildingPlan read;
        string problem;

        PlanJson.TryRead(document.RootElement, out read, out problem).Should().BeFalse();

        problem.Should().Contain("width");
    }
}
