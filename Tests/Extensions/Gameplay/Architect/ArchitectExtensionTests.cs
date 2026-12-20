using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using Straylight.Engine.Services.SLMath;
using Straylight.Extensions.Gameplay.Architect.Making;
using Straylight.Extensions.Gameplay.Architect.Plans;
using Straylight.Framework.Entities;
using Straylight.Framework.Scenes;

namespace Straylight.Extensions.Gameplay.Architect.Tests;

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
            builder.Buildings.FindBuilding(part).Should().Be(builder.Building);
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
        builder.Buildings.FindFitting(builder.Building, 11).Should().Be(gate);
        float through = builder.CastAlongZ(2.2f, 1, -2, 20);
        through.Should().BeApproximately(5.85f, 0.02f, "the hole is as wide as the plan's opening, which an edit changes at once");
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
        builder.Extension.FittingRows.Has(root).Should().BeTrue();
        builder.Buildings.FindFitting(builder.Building, 11).Should().Be(root);
        Vector3 position = builder.Game.Transforms.GetWorldPosition(root);
        position.Y.Should().BeApproximately(0.9f, 0.001f);
        builder.CountWarnings().Should().Be(0, builder.LogText());
    }
}
