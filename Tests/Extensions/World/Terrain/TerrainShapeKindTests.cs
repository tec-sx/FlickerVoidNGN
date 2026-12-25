using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Terrain.Tests;

/// <summary>Paths and areas drawn over the ground in a scene's file.</summary>
public sealed class TerrainShapeKindTests : IDisposable
{
    private const string Ground = "{ \"id\": \"0000000000000001\", \"name\": \"Ground\", \"terrain\": { \"file\": \"Hill.slterrain\" } }";

    private readonly TerrainTableTestsBuilder _builder = new TerrainTableTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void APathRunsInACurveThroughItsPointsFromTheFirstDrawnFrame()
    {
        Build("\"transform\": { \"position\": [4, 1, 0] }, \"terrainPath\": { \"points\": [[0, 0, 4], [12, 2, 16], [0, 4, 28]], \"widths\": [4, 4, 2], \"bank\": 0 }");

        Height(4, 4).Should().BeApproximately(1, 0.01f);
        Height(16, 16).Should().BeApproximately(3, 0.05f);
        Height(4, 28).Should().BeApproximately(5, 0.05f);
        Height(16.4f, 14.5f).Should().BeInRange(2.5f, 3, "it goes round its middle point, not to a corner there");
        Height(4, 5.8f).Should().BeGreaterThan(1);
        Height(5.5f, 29).Should().Be(0, "it is narrower at its end");
        _builder.Warnings().Should().BeEmpty();
    }

    [Fact]
    public void AnAreaStandsWhereItsEntityDoesAndFollowsIt()
    {
        Build("\"transform\": { \"position\": [16, 1, 16], \"rotation\": [0, 0.38268343, 0, 0.9238795] }, \"terrainArea\": { \"outline\": [[-4, -4], [4, -4], [4, 4], [-4, 4]], \"height\": 2, \"bank\": 0, \"layer\": \"Rock\" }");
        Entity yard = _builder.Game.Names.Find(new EntityId(2));

        Height(16, 21).Should().BeApproximately(3, 1e-4f, "it is turned an eighth round");
        Height(19.5f, 19.5f).Should().Be(0);
        int layer;
        Tag surface;
        _builder.Table.TryGetSurface(16, 16, out layer, out surface).Should().BeTrue();
        layer.Should().Be(1);

        Transform place = _builder.Game.Transforms.GetLocal(yard);
        place.Position = new Vector3(8, 0, 8);
        _builder.Game.Transforms.SetLocal(yard, in place);
        _builder.Run(1);
        Height(16, 16).Should().Be(0);
        Height(8, 8).Should().BeApproximately(2, 1e-4f);

        _builder.Game.Entities.SetActive(yard, false);
        _builder.Run(1);
        Height(8, 8).Should().Be(0, "an inactive entity shapes nothing");
        _builder.Game.Entities.SetActive(yard, true);
        _builder.Run(1);
        Height(8, 8).Should().BeApproximately(2, 1e-4f);

        _builder.Game.Entities.Destroy(yard);
        _builder.Run(2);
        Height(8, 8).Should().Be(0);
    }

    [Fact]
    public void AnAreaMayBeAHole()
    {
        Build("\"transform\": { \"position\": [16, 0, 16] }, \"terrainArea\": { \"outline\": [[-4, -4], [4, -4], [4, 4], [-4, 4]], \"hole\": true }");

        float height;
        _builder.Table.TryGetHeight(16, 16, out height).Should().BeFalse();
        _builder.Table.TryGetHeight(21, 16, out height).Should().BeTrue();
    }

    [Theory]
    [InlineData("\"terrainPath\": { \"points\": [[0, 0, 0]] }", "1 points")]
    [InlineData("\"terrainPath\": { \"points\": [[0, 0, 0], [1, 2]] }", "point 1")]
    [InlineData("\"terrainPath\": { }", "0 points")]
    [InlineData("\"terrainPath\": { \"points\": [[0, 0, 0], [9, 0, 0]], \"widths\": [3] }", "widths")]
    [InlineData("\"terrainPath\": { \"points\": [[0, 0, 0], [9, 0, 0]], \"layer\": \"Asphalt\" }", "Asphalt")]
    [InlineData("\"terrainArea\": { \"outline\": [[0, 0], [8, 8], [8, 0], [0, 8]] }", "crosses itself")]
    [InlineData("\"terrainArea\": { \"outline\": [[0, 0], [8, 8]] }", "2 points")]
    [InlineData("\"terrainArea\": { \"outline\": [[0, 0], [8, 0], [8, 8]], \"mode\": \"dig\" }", "dig")]
    public void AWrongRowIsTold(string row, string told)
    {
        Build(row);

        _builder.Warnings().Should().Contain("Shape").And.Contain(told);
    }

    [Fact]
    public void AFrameInWhichNothingMovedAllocatesNothing()
    {
        Build("\"terrainPath\": { \"points\": [[0, 0, 0], [9, 0, 0]] }");
        _builder.Run(3);
        TerrainModifiers modifiers = _builder.Modifiers;

        _builder.Table.IsSettled.Should().BeTrue();
        modifiers.Has(_builder.Game.Names.Find(new EntityId(2))).Should().BeTrue();
        Allocations.Least(() => _builder.Table.Update()).Should().Be(0);
    }

    private void Build(string row)
    {
        _builder.WithFiles("Hill.slterrain", "{ \"cell\": 0.5, \"tiles\": [1, 1], \"layers\": [ { \"name\": \"Grass\" }, { \"name\": \"Rock\" } ] }");
        _builder.WithScene(Ground + ", { \"id\": \"0000000000000002\", \"name\": \"Shape\", " + row + " }").Build();
        _builder.Run(1);
    }

    private float Height(float x, float z)
    {
        float height;
        _builder.Table.TryGetHeight(x, z, out height).Should().BeTrue();
        return height;
    }
}
