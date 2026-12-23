using System.Numerics;
using System.Text.Json;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Architect.Plans;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Architect.Tests;

/// <summary>Buildings of several storeys, on <see cref="ArchitectExtensionTestsBuilder"/>.</summary>
public sealed class BuildingStoreysTests
{
    private const string Straight = "\"stairs\": [ { \"id\": 31, \"kind\": \"straight\", \"x\": 1.7, \"z\": 1, \"heading\": 90, \"width\": 1.2 } ]";
    private const string Walker = "00000000000000d1";

    [Fact]
    public void StoreysOutOfOrderStandOnEachOther()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string plan = ArchitectExtensionTestsBuilder.House(ArchitectExtensionTestsBuilder.Storey(1, "3.2", "2.8", 15, string.Empty) + ", " +
            ArchitectExtensionTestsBuilder.Storey(2, "-2.9", "2.7", 25, string.Empty) + ", " + ArchitectExtensionTestsBuilder.Storey(0, "0", "3", 5, string.Empty), string.Empty);
        builder.WithBuilding(plan, string.Empty).Build();

        BuildingPlan read = builder.Buildings.GetPlan(builder.Building);
        read.Storeys.Select(storey => storey.Id).Should().Equal(2, 0, 1);
        read.GetName(0).Should().Be("Cellar");
        read.GetName(1).Should().Be("Ground");
        read.GetName(2).Should().Be("Storey 1");
        builder.FindPart("wall.5").IsNone.Should().BeFalse("the ground keeps its parts' names");
        builder.FindPart("wall.1.15").IsNone.Should().BeFalse();
        builder.CountWarnings().Should().Be(0, builder.LogText());
    }

    [Fact]
    public void AStoreyWrittenTooHighIsSetOnTheOneUnderItAndTold()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string plan = ArchitectExtensionTestsBuilder.TwoStoreys(string.Empty, string.Empty).Replace("3.2", "3.5");
        builder.WithBuilding(plan, string.Empty).Build();

        builder.Buildings.GetPlan(builder.Building).Storeys[1].Level.Should().BeApproximately(3.2f, 0.0001f);
        builder.LogText().Should().Contain("Storey 1 at 3.5 m, but the storey under it ends at 3.2 m; it is set on it.");
    }

    [Fact]
    public void ASeventeenthStoreyIsToldAndNotMade()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        List<string> storeys = new List<string>();
        for (int i = 0; i < 17; i++)
        {
            string level = (i * 3.2f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            storeys.Add(ArchitectExtensionTestsBuilder.Storey(i, level, "3", 5, string.Empty));
        }

        builder.WithBuilding(ArchitectExtensionTestsBuilder.House(string.Join(", ", storeys), string.Empty), string.Empty).Build();

        builder.Buildings.GetPlan(builder.Building).Storeys.Count.Should().Be(16);
        builder.CountWarnings().Should().Be(1, builder.LogText());
    }

    [Fact]
    public void ACellarAddedUnderAHouseLeavesThePartsAboveAsTheyAre()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        builder.WithBuilding(ArchitectExtensionTestsBuilder.TwoStoreys(string.Empty, string.Empty), string.Empty).Build();
        Entity wall = builder.FindPart("wall.1.15");
        BuildingPlan plan = builder.Buildings.GetPlan(builder.Building);
        PlanStorey cellar = new PlanStorey();
        cellar.Id = 2;
        cellar.Height = 2.7f;
        cellar.Level = -2.9f;
        cellar.Corners.AddRange(plan.Storeys[0].Corners);
        cellar.Walls.AddRange(plan.Storeys[0].Walls);
        plan.Storeys.Insert(0, cellar);

        builder.Buildings.Set(builder.Building, plan, new List<string>());

        builder.FindPart("wall.1.15").Should().Be(wall);
        builder.FindPart("wall.2.5").IsNone.Should().BeFalse();
    }

    [Fact]
    public void EveryPieceIsWrittenAsItWasRead()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string ground = "\"stairs\": [ { \"id\": 31, \"kind\": \"u\", \"turn\": \"right\", \"x\": 5, \"z\": 1, \"heading\": 0, \"width\": 1.1, \"firstRun\": 2.24, \"landing\": 1.3, " +
            "\"gap\": 0.2, \"rise\": 0.19, \"tread\": 0.27, \"below\": \"open\", \"railing\": \"left\", \"margin\": 0.2, \"headroom\": 2, \"holeRailing\": false } ]";
        string upper = "\"name\": \"Attic\", \"holes\": [ { \"id\": 40, \"points\": [[1, 3], [2, 3], [2, 4]], \"railing\": false } ]";
        string plan = ArchitectExtensionTestsBuilder.TwoStoreys(ground, upper);
        plan = plan.Substring(0, plan.Length - 1) + ", \"site\": { \"flatten\": true, \"margin\": 1, \"bank\": 3, \"step\": 0.1, \"layer\": \"Grass\" }, " +
            "\"elevators\": [ { \"id\": 50, \"kind\": \"platform\", \"x\": 1, \"z\": 1, \"heading\": 90, \"width\": 1.5, \"depth\": 1.4, \"from\": 0, \"to\": 1, \"skips\": [3], \"speed\": 2, \"rests\": 1 } ], " +
            "\"roofs\": [ { \"id\": 60, \"storey\": 1, \"kind\": \"gable\", \"over\": \"Hall\", \"pitch\": 40, \"overhang\": 0.5, \"thickness\": 0.3, \"gables\": [16], \"eave\": 15, \"parapet\": 0.5, \"material\": \"A.slmat\" } ] }";
        builder.WithBuilding(plan, string.Empty).Build();

        string first = builder.Write(builder.Building, "building");
        builder.ReadAgain(builder.Building, "building", first);
        string second = builder.Write(builder.Building, "building");

        second.Should().Be(first);
        string[] kept = new string[] { "\"turn\":\"right\"", "\"firstRun\":2.24", "\"below\":\"open\"", "\"railing\":\"left\"", "\"holeRailing\":false", "\"name\":\"Attic\"",
            "\"points\":[[1,3],[2,3],[2,4]]", "\"layer\":\"Grass\"", "\"kind\":\"platform\"", "\"skips\":[3]", "\"rests\":1", "\"gables\":[16]", "\"eave\":15", "\"material\":\"A.slmat\"" };
        for (int i = 0; i < kept.Length; i++)
        {
            first.Should().Contain(kept[i]);
        }
    }

    [Fact]
    public void AHoleIsOpenInTheFloorAndHasARailingRoundIt()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string upper = "\"holes\": [ { \"id\": 40, \"points\": [[2, 2], [4, 2], [4, 4], [2, 4]] }, { \"id\": 41, \"points\": [[3, 3], [5, 3], [5, 5], [3, 5]] } ]";
        builder.WithBuilding(ArchitectExtensionTestsBuilder.TwoStoreys(string.Empty, upper), string.Empty).Build();
        builder.Run();

        builder.CastDown(3, 4, 3.5f, 10).Should().BeApproximately(4, 0.01f, "one falls to the ground storey");
        builder.CastDown(4.5f, 4, 4.5f, 10).Should().BeApproximately(4, 0.01f);
        builder.CastDown(4.5f, 4, 2.5f, 10).Should().BeApproximately(0.8f, 0.01f, "the floor is whole beside them");
        builder.CastAlongZ(3, 3.2f + 0.95f, 1, 20).Should().BeLessThan(1.1f, "a rail stands before the hole");
        builder.FindPart("rail.1").IsNone.Should().BeFalse();
        builder.CountWarnings().Should().Be(0, builder.LogText());
    }

    [Fact]
    public void ACeilingIsMadeOnlyWhereNoStoreyStandsOnIt()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string small = ArchitectExtensionTestsBuilder.Storey(1, "3.2", "2.8", 15, "\"ceiling\": true").Replace("\"x\": 8", "\"x\": 4");
        string plan = ArchitectExtensionTestsBuilder.House(ArchitectExtensionTestsBuilder.Storey(0, "0", "3", 5, "\"ceiling\": true") + ", " + small, string.Empty);
        builder.WithBuilding(plan, string.Empty).Build();

        Bounds covered = builder.Game.Solids.Get(builder.FindPart("ceiling")).GetBounds();
        covered.Min.X.Should().BeApproximately(4.15f, 0.01f);
        covered.Max.X.Should().BeApproximately(8.15f, 0.01f);
        builder.FindPart("ceiling.1").IsNone.Should().BeFalse("the top storey's is whole");

        using ArchitectExtensionTestsBuilder full = new ArchitectExtensionTestsBuilder();
        full.WithBuilding(ArchitectExtensionTestsBuilder.TwoStoreys("\"ceiling\": true", string.Empty), string.Empty).Build();
        full.FindPart("ceiling").IsNone.Should().BeTrue();
    }

    [Theory]
    [InlineData("straight", 1.7f, 1, 90, "")]
    [InlineData("l", 6, 1.6f, 0, "\"turn\": \"right\"")]
    [InlineData("l", 2, 1.6f, 0, "\"turn\": \"left\", \"corner\": \"winders\", \"width\": 1.6")]
    [InlineData("u", 5, 2, 0, "\"turn\": \"right\", \"width\": 1.3")]
    [InlineData("u", 5, 2, 0, "\"turn\": \"right\", \"below\": \"open\"")]
    [InlineData("spiral", 4, 3, 0, "\"turn\": \"right\", \"width\": 1.6")]
    [InlineData("spiral", 4, 3, 0, "\"turn\": \"right\", \"width\": 1.8")]
    [InlineData("spiral", 4, 3, 0, "\"turn\": \"right\", \"width\": 2")]
    public void APersonWalksUpEveryKindOfStair(string kind, float x, float z, float heading, string more)
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string stairs = string.Format(System.Globalization.CultureInfo.InvariantCulture, "\"id\": 31, \"kind\": \"{0}\", \"x\": {1}, \"z\": {2}, \"heading\": {3}", kind, x, z, heading);
        if (more.Length > 0)
        {
            stairs = stairs + ", " + more;
        }

        if (!stairs.Contains("width", StringComparison.Ordinal))
        {
            stairs = stairs + ", \"width\": 1.2";
        }

        string plan = ArchitectExtensionTestsBuilder.TwoStoreys("\"stairs\": [ { " + stairs + " } ]", string.Empty);
        builder.WithBuilding(plan, ArchitectExtensionTestsBuilder.Walker(Walker, 7.2f, 0, 0.8f)).Build();
        builder.RunUntilWalkable();
        Entity walker = builder.Find(Walker);

        Vector3 upstairs = builder.Walk(walker, new Vector3(0.8f, 3.2f, 5.3f), 40);

        upstairs.Y.Should().BeApproximately(3.2f, 0.15f, "they came up: " + upstairs + " " + builder.LogText());
        Vector3 down = builder.Walk(walker, new Vector3(7.2f, 0, 0.8f), 40);
        down.Y.Should().BeApproximately(0, 0.15f);
        builder.CountWarnings().Should().Be(0, builder.LogText());
    }

    [Theory]
    [InlineData("\"stairs\": [ { \"id\": 31, \"x\": 2, \"z\": 0.6, \"width\": 0.7 } ]", "its stairs 31 on Ground are 0.7 m wide: people may not get up them (1.2 m at least there).")]
    [InlineData("\"stairs\": [ { \"id\": 31, \"x\": 2, \"z\": 3 } ]", "its stairs 31 on Ground run through wall 7.")]
    [InlineData("\"stairs\": [ { \"id\": 31, \"x\": 2, \"z\": -3 } ]", "its stairs 31 on Ground start in the open: there is no floor at their foot.")]
    [InlineData("\"stairs\": [ { \"id\": 31, \"kind\": \"u\", \"rise\": 0.3, \"x\": 2, \"z\": 30 } ]", "its stairs 31 on Ground arrive in the open on Storey 1: there is no floor at their top.")]
    public void WhatIsWrongWithAStairIsTold(string stairs, string told)
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        builder.WithBuilding(ArchitectExtensionTestsBuilder.TwoStoreys(stairs, string.Empty), string.Empty).Build();

        builder.LogText().Should().Contain(told);
    }

    [Fact]
    public void AStairOnTheTopStoreyLeadsNowhereAndStaysInTheFile()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        builder.WithBuilding(ArchitectExtensionTestsBuilder.TwoStoreys(string.Empty, Straight), string.Empty).Build();

        builder.LogText().Should().Contain("its stairs 31 on Storey 1 lead nowhere: there is no storey above.");
        builder.FindPart("stairs.1.31").IsNone.Should().BeTrue();
        builder.Write(builder.Building, "building").Should().Contain("\"id\":31");
    }
}
