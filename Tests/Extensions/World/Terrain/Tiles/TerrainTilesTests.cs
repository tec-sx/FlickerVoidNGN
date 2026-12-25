using System.Numerics;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Terrain.Ground;
using Straylight.Extensions.Terrain.Tiles;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Views;
using Straylight.Framework.Physics.Layers;
using Straylight.Framework.Physics;

namespace Straylight.Extensions.Terrain.Tests.Tiles;

/// <summary>The ground's tiles in a running game: their bodies, their looks, and what a change makes anew.</summary>
public sealed class TerrainTilesTests : IDisposable
{
    private readonly TerrainTableTestsBuilder _builder = new TerrainTableTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void TheBodiesStandWhereTheGroundDoes()
    {
        TerrainTable table = _builder.WithTiles(2, 2).At(new Vector3(-7, 3, 5)).Build();
        _builder.Shape((x, z) => (2 * MathF.Sin(x * 0.8f)) + (MathF.Cos(z * 1.3f) * 1.5f));

        Random random = new Random(4);
        for (int i = 0; i < 300; i++)
        {
            float x = (random.NextSingle() * 63.8f) - 6.9f;
            float z = (random.NextSingle() * 63.8f) + 5.1f;
            RayHit hit;
            CastDown(x, z, out hit).Should().BeTrue();
            float height;
            table.TryGetHeight(x, z, out height).Should().BeTrue();
            hit.Point.Y.Should().BeApproximately(height, 0.01f);
            table.IsTile(hit.Entity).Should().BeTrue();
        }

        table.IsTile(table.Ground).Should().BeFalse();
    }

    [Fact]
    public void ThereIsNoBodyInAHole()
    {
        TerrainTable table = _builder.Build();
        for (int z = 10; z < 14; z++)
        {
            for (int x = 10; x < 14; x++)
            {
                _builder.CutCell(x, z);
            }
        }

        RayHit hit;
        CastDown(6, 6, out hit).Should().BeFalse();
        CastDown(4.9f, 6, out hit).Should().BeTrue("a body's hole is never larger than the drawn one");
        table.IsSettled.Should().BeTrue();
    }

    [Fact]
    public void OnlyTheTilesAChangeTouchesAreMadeAnew()
    {
        TerrainTable table = _builder.WithTiles(4, 4).Build();
        table.SettleNow();
        table.HoldsBodies = true;

        Write(20, 20);
        CountWaiting(TileFlags.Ground).Should().Be(1);
        table.Update();
        CountWaiting(TileFlags.Body).Should().Be(1);
        CountWaiting(TileFlags.Mesh).Should().Be(0);
        table.HoldsBodies = false;
        table.Update();
        table.IsSettled.Should().BeTrue();

        table.HoldsBodies = true;
        Write(64, 128);
        CountWaiting(TileFlags.Ground).Should().Be(4);
        table.Update();
        CountWaiting(TileFlags.Body).Should().Be(4);

        table.HoldsBodies = false;
        table.Update();
        Write(65, 100);
        table.HoldsBodies = true;
        table.Update();
        CountWaiting(TileFlags.Body).Should().Be(2, "the sample on the neighbour's edge leans by it");
    }

    [Fact]
    public void AFewTilesAreMadeAFrameFromTheFocusOutwards()
    {
        TerrainTable table = _builder.WithTiles(5, 5).Build();
        table.SettleNow();
        table.Focus = new Vector3(150, 0, 150);
        table.BaseHeights.Fill(2);
        table.MarkChanged(0, 0, table.SamplesX - 1, table.SamplesZ - 1, TerrainDataType.Heights);

        table.Update();

        CountWaiting(TileFlags.Body).Should().Be(25 - TerrainTiles.PerFrame);
        RayHit hit;
        CastDown(150, 150, out hit);
        hit.Point.Y.Should().BeApproximately(2, 0.01f);
        CastDown(10, 10, out hit);
        hit.Point.Y.Should().BeApproximately(0, 0.01f);
        float height;
        table.TryGetHeight(10, 10, out height);
        height.Should().Be(2, "the final ground is always whole");
        for (int i = 0; i < 3; i++)
        {
            table.Update();
        }

        table.IsSettled.Should().BeTrue();
    }

    [Fact]
    public void AGroundFromASceneIsWholeInItsFirstFrame()
    {
        const string Land = "{ \"id\": \"0000000000000007\", \"terrain\": { \"file\": \"Land.slterrain\" } }";
        TerrainTable table = _builder.WithScene(Land).WithFiles("Land.slterrain", "{ \"tiles\": [6, 6] }").Build();

        _builder.Run(1);
        table.IsSettled.Should().BeTrue();

        _builder.Files.Add("Other.slscene", "{ \"entities\": [ " + Land + " ] }");
        int generation = table.Generation;
        _builder.Game.Scenes.Travel("Other.slscene", default);
        while (table.Generation == generation)
        {
            _builder.Run(1);
        }

        table.IsSettled.Should().BeTrue("the frame that brought the ground also draws it");
        table.HasGround.Should().BeTrue();
        table.IsTile(_builder.Game.Names.Find(new EntityId(7).Combine(new EntityId(1)))).Should().BeTrue();
    }

    [Fact]
    public void AnUnloadedGroundLeavesNothing()
    {
        TerrainTable table = _builder.WithTiles(2, 2).WithView(64, 64).Build();
        _builder.Run(1);
        int entities = _builder.Game.Entities.Count;
        int meshes = _builder.Game.Engine.Graphics!.Meshes.Count;
        int textures = _builder.Game.Engine.Graphics.Textures.Count;
        int bodies = _builder.Game.Physics.BodyCount;

        table.Unload();
        _builder.Run(1);

        _builder.Game.Entities.Count.Should().Be(entities - 4);
        _builder.Game.Engine.Graphics.Meshes.Count.Should().Be(meshes - 4);
        _builder.Game.Engine.Graphics.Textures.Count.Should().Be(textures - 5, "each tile had a picture and the ground one of its colour from above");
        _builder.Game.Physics.BodyCount.Should().Be(bodies - 4);
        _builder.Game.Graphics!.Meshes.Count.Should().Be(0);
    }

    [Fact]
    public void ATileThatIsOneHoleIsNotDrawnAndComesBack()
    {
        TerrainTable table = _builder.WithView(64, 64).Build();
        table.SettleNow();
        Entity tile = _builder.Game.Transforms.GetFirstChild(table.Ground);
        _builder.Game.Graphics!.Meshes.IsVisible(tile).Should().BeTrue();
        _builder.Game.Names.GetName(tile).Should().Be("tile.x00z00");

        table.BaseCells.Fill(1);
        table.MarkChanged(0, 0, 63, 63, TerrainDataType.Cells);
        table.SettleNow();
        _builder.Game.Graphics.Meshes.IsVisible(tile).Should().BeFalse();
        _builder.Game.Physics.HasBody(tile).Should().BeFalse();

        table.BaseCells.Clear();
        table.MarkChanged(0, 0, 63, 63, TerrainDataType.Cells);
        table.SettleNow();
        _builder.Game.Graphics.Meshes.IsVisible(tile).Should().BeTrue();
        _builder.Game.Physics.HasBody(tile).Should().BeTrue();
    }

    [Fact]
    public void TheSceneShowsTheGroundsColourFromAbove()
    {
        TerrainTable table = _builder.WithTiles(2, 1).At(new Vector3(-8, 2, 4)).WithView(64, 64).Build();
        for (int z = 0; z < 2; z++)
        {
            _builder.CutCell(2, z);
            _builder.CutCell(3, z);
        }

        RenderScene scene = _builder.Game.Graphics!.GetScene(RenderLayers.World);
        GroundPicture colors = table.Colors!;
        scene.GroundColor.IsNone.Should().BeFalse();
        scene.GroundColorRect.Should().Be(new Vector4(-8, 4, 1f / 64, 1f / 32));
        colors.Texels.Length.Should().Be(64 * 32);
        colors.Texels[0].Should().Be(Srgb.Pack(TerrainTableTestsBuilder.GrassColor));
        (colors.Texels[1] >> 24).Should().Be(0, "there is no ground there");
        (colors.Texels[2] >> 24).Should().Be(255);

        table.BaseControl.Slice(65, 64).Fill(1);
        table.BaseControl.Slice(129 + 65, 64).Fill(1);
        table.MarkChanged(65, 0, 128, 1, TerrainDataType.Control);
        _builder.Run(2);
        colors.Texels[40].Should().Be(Srgb.Pack(TerrainTableTestsBuilder.DirtColor));
        colors.IsStale.Should().BeTrue("a picture was sent a moment ago");
        _builder.Run(20);
        colors.IsStale.Should().BeFalse();

        table.Unload();
        scene.GroundColor.IsNone.Should().BeTrue();
        scene.GroundColorRect.Should().Be(Vector4.Zero);
    }

    [Fact]
    public void PathsCrossTheGroundAndGoRoundAHole()
    {
        TerrainTable table = _builder.WithCell(0.25f).Build();
        _builder.Shape((x, z) => 0.1f * MathF.Sin(x));
        FindPath().Should().BeLessThan(12.5f);

        // A trench across the whole ground but its south end.
        for (int z = 0; z < 52; z++)
        {
            table.BaseCells.Slice((z * 64) + 30, 6).Fill(1);
        }

        table.MarkChanged(30, 0, 35, 51, TerrainDataType.Cells);
        table.SettleNow();

        FindPath().Should().BeGreaterThan(16);
    }

    // The way's length from the west to the east, or more than anything when there is none.
    private float FindPath()
    {
        _builder.Run(4);
        while (_builder.Game.Navigation.Paths.IsBuilding)
        {
            _builder.Run(1);
        }

        Vector3[] points = new Vector3[64];
        int count = _builder.Game.Navigation.Paths.FindPath(new Vector3(2, 0, 3), new Vector3(14, 0, 3), points);
        count.Should().BeGreaterThan(1);
        float length = 0;
        for (int i = 1; i < count; i++)
        {
            length += Vector3.Distance(points[i - 1], points[i]);
        }

        return length;
    }

    private bool CastDown(float x, float z, out RayHit hit)
    {
        Ray ray = new Ray(new Vector3(x, 50, z), -Vector3.UnitY);
        return _builder.Game.Physics.Raycast(in ray, 100, LayerMask.All, out hit);
    }

    private void Write(int x, int z)
    {
        TerrainTable table = _builder.Table;
        table.BaseHeights[(z * table.SamplesX) + x] += 1;
        table.MarkChanged(x, z, x, z, TerrainDataType.Heights);
    }

    private int CountWaiting(TileFlags flags)
    {
        int count = 0;
        foreach (TileFlags tile in _builder.Table.Waiting)
        {
            if ((tile & flags) != 0)
            {
                count++;
            }
        }

        return count;
    }
}
