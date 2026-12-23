using System.Collections.Generic;
using System.Numerics;
using AwesomeAssertions;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Architect.Making;
using Straylight.Extensions.Architect.Plans;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Solids;
using Xunit;

namespace Straylight.Extensions.Architect.Tests;

/// <summary>Roofs over the house of 8 by 6 m, on <see cref="ArchitectExtensionTestsBuilder"/>.</summary>
public sealed class BuildingRoofsTests
{
    // Half the short side with the walls' half thickness, up a slope of 35 degrees.
    private static readonly float Ridge = 3.15f * MathF.Tan(35 * MathF.PI / 180);

    [Theory]
    [InlineData("hip", 0f)]
    [InlineData("gable", 0f)]
    [InlineData("shed", 0f)]
    [InlineData("flat", 0.6f)]
    public void ARoofOfEachKindStandsOnTheTopStoreyAndIsNotDrawnFromAWarning(string kind, float height)
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string plan = ArchitectExtensionTestsBuilder.House(ArchitectExtensionTestsBuilder.Storey(0, "0", "3", 5, string.Empty),
            "\"roofs\": [ { \"id\": 60, \"storey\": 0, \"kind\": \"" + kind + "\" } ]");
        builder.WithBuilding(plan, string.Empty).Build();

        builder.CountWarnings().Should().Be(0, builder.LogText());
        Entity roof = builder.FindPart("roof.60");
        roof.IsNone.Should().BeFalse();
        Vector3 min;
        Vector3 max;
        GetBounds(builder, roof, out min, out max);
        min.X.Should().BeApproximately(-0.45f, 0.01f);
        max.X.Should().BeApproximately(8.45f, 0.01f);
        if (kind == "hip" || kind == "gable")
        {
            height = Ridge;
        }
        else if (kind == "shed")
        {
            height = 6.6f * MathF.Tan(35 * MathF.PI / 180);
        }

        max.Y.Should().BeApproximately(3.01f + height, 0.01f);
        builder.FindPart("gable.60").IsNone.Should().Be(kind == "hip" || kind == "flat");
    }

    [Fact]
    public void AGablesLinesAreTwoSidesAndARidgeWithNoHip()
    {
        BuildingPlan plan = new BuildingPlan();
        PlanStorey storey = new PlanStorey();
        plan.Storeys.Add(storey);
        PlanRoof roof = new PlanRoof(60, 0);
        roof.Kind = RoofKindType.Gable;
        List<Vector2[]> outlines = new List<Vector2[]>();
        outlines.Add(new Vector2[] { new Vector2(0, 0), new Vector2(8, 0), new Vector2(8, 6), new Vector2(0, 6) });
        RoofMaker maker = new RoofMaker();

        maker.Make(plan, storey, roof, outlines, new List<Vector2[]>(), "roof", new List<string>());

        maker.Lines.Count.Should().Be(16, "two sides of four edges");
        maker.Eaves.Count.Should().Be(8);
        maker.GabledWalls.Count.Should().Be(2);
        for (int i = 0; i < maker.Lines.Count; i++)
        {
            bool atEnd = MathF.Abs(maker.Lines[i].X + 0.3f) < 0.01f || MathF.Abs(maker.Lines[i].X - 8.3f) < 0.01f;
            atEnd.Should().BeTrue("a hip's ridge would end inside the house");
        }
    }

    [Fact]
    public void AGableClosesTheWallUpToTheRidge()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string plan = ArchitectExtensionTestsBuilder.House(ArchitectExtensionTestsBuilder.Storey(0, "0", "3", 5, string.Empty), "\"roofs\": [ { \"id\": 60, \"kind\": \"gable\" } ]");
        builder.WithBuilding(plan, string.Empty).Build();

        Vector3 min;
        Vector3 max;
        GetBounds(builder, builder.FindPart("gable.60"), out min, out max);
        min.Y.Should().BeApproximately(3, 0.02f);
        max.Y.Should().BeInRange(3 + Ridge - 0.35f, 3 + Ridge);
        min.X.Should().BeApproximately(-0.15f, 0.01f, "it stands flush with the wall's face");
    }

    [Fact]
    public void ARoofOverAStoreyAHigherOneCoversWhollyIsTold()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string plan = ArchitectExtensionTestsBuilder.TwoStoreys(string.Empty, string.Empty).TrimEnd('}') + ", \"roofs\": [ { \"id\": 60, \"storey\": 0 } ] }";
        builder.WithBuilding(plan, string.Empty).Build();

        builder.FindPart("roof.60").IsNone.Should().BeTrue();
        builder.LogText().Should().Contain("its roof 60 covers nothing: the storey above stands on all of it.");
    }

    private static void GetBounds(ArchitectExtensionTestsBuilder builder, Entity part, out Vector3 min, out Vector3 max)
    {
        SolidDescription description = builder.Game.Solids.GetDescription(part);
        Bounds bounds = description.Shape.GetBounds();
        min = bounds.Min;
        max = bounds.Max;
    }
}
