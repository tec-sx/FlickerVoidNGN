using System.Numerics;
using Straylight.Extensions.Architect.Plans;
using Straylight.Extensions.Terrain;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Architect.Tests;

/// <summary>What a house does to the terrain under it: a level pad, a layer on it, a hole over its cellar.</summary>
public sealed class BuildingGroundTests : IDisposable
{
    private readonly ArchitectExtensionTestsBuilder _builder = new ArchitectExtensionTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void TheGroundIsLevelUnderAHouseAndAsItWasBeyondItsBank()
    {
        TerrainTable table = Stand("\"site\": { \"flatten\": true, \"margin\": 0.5, \"bank\": 2, \"step\": 0.2, \"layer\": \"Yard\" }", string.Empty);

        Height(table, 4, 3).Should().BeApproximately(-0.2f, 1e-4f, "the pad lies a step under the floor");
        Height(table, 8.5f, 3).Should().BeApproximately(-0.2f, 1e-4f, "it goes on beyond the wall by the margin");
        Height(table, 11.5f, 3).Should().BeApproximately(2.15f, 1e-4f, "beyond the bank nothing changes");
        Span<float> weights = stackalloc float[2];
        table.GetLayerWeights(4, 3, weights);
        weights[1].Should().Be(1);
    }

    [Fact]
    public void AHouseThatIsMovedTakesItsPadAlongAndOneTakenAwayLeavesNone()
    {
        TerrainTable table = Stand("\"site\": { \"flatten\": true }", string.Empty);

        _builder.Game.Transforms.SetWorld(_builder.Building, new Vector3(4, 1, 0), Quaternion.Identity);
        _builder.Run();
        table.SettleNow();

        Height(table, 0.5f, 3).Should().BeApproximately(1.05f, 1e-4f, "the ground it left is as it was");
        Height(table, 8, 3).Should().BeApproximately(0.8f, 1e-4f);

        _builder.Game.Entities.Destroy(_builder.Building);
        _builder.Run(0.1f);
        table.SettleNow();

        Height(table, 8, 3).Should().BeApproximately(1.8f, 1e-4f);
    }

    [Fact]
    public void ACellarOpensTheGroundWithinTheWallsUntilItIsTakenOut()
    {
        TerrainTable table = Stand(string.Empty, ArchitectExtensionTestsBuilder.Storey(9, "-2.6", "2.4", 25, string.Empty) + ", ");

        float height;
        table.TryGetHeight(4, 3, out height).Should().BeFalse("the cellar is there");
        table.TryGetHeight(8.5f, 3, out height).Should().BeTrue();
        height.Should().BeApproximately(1.85f, 1e-4f, "a house that is not set level leaves the ground's height alone");

        BuildingPlan plan = _builder.Buildings.GetPlan(_builder.Building);
        plan.Storeys.RemoveAt(0);
        _builder.Buildings.Set(_builder.Building, plan, new List<string>());
        _builder.Run();
        table.SettleNow();

        table.TryGetHeight(4, 3, out height).Should().BeTrue();
    }

    [Fact]
    public void AHouseMadeAgainOnTheSameGroundLeavesItAlone()
    {
        TerrainTable table = Stand("\"site\": { \"flatten\": true }", string.Empty);
        int before = table.Generation;

        BuildingPlan plan = _builder.Buildings.GetPlan(_builder.Building);
        plan.InsideMaterial = "Engine/Rendering/Materials/Stone.slmat";
        _builder.Buildings.Set(_builder.Building, plan, new List<string>());
        _builder.Run();

        table.IsSettled.Should().BeTrue();
        table.Generation.Should().Be(before);
    }

    private TerrainTable Stand(string site, string cellar)
    {
        string storeys = cellar + ArchitectExtensionTestsBuilder.Storey(0, "0", "3", 5, string.Empty);
        _builder.WithTerrain().WithBuilding(ArchitectExtensionTestsBuilder.House(storeys, site), string.Empty).Build();
        TerrainTable table = _builder.ShapeGround();
        _builder.Run();
        table.SettleNow();
        return table;
    }

    private static float Height(TerrainTable table, float x, float z)
    {
        float height;
        table.TryGetHeight(x, z, out height).Should().BeTrue();
        return height;
    }
}
