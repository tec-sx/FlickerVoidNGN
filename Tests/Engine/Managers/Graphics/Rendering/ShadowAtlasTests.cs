using System.Collections.Generic;

using AwesomeAssertions;

using Straylight.Engine.Managers.Graphics.Rendering;

namespace Straylight.Engine.Managers.Graphics.Tests.Rendering;

public sealed class ShadowAtlasTests
{
    private readonly ShadowAtlasTestsBuilder _builder = new ShadowAtlasTestsBuilder();

    [Fact]
    public void KeepsTheTopLeftQuarterForTheSun()
    {
        ShadowTile sun = ShadowAtlas.Sun;

        sun.X.Should().Be(0);
        sun.Y.Should().Be(0);
        sun.Size.Should().Be(ShadowAtlas.SunTileSize);
    }

    [Fact]
    public void HandsOutEveryOtherTileOnce()
    {
        ShadowAtlas atlas = _builder.Build();

        List<ShadowTile> tiles = ShadowAtlasTestsBuilder.AllocateAll(atlas);

        int whole = ShadowAtlas.Size * ShadowAtlas.Size;
        int sun = ShadowAtlas.SunTileSize * ShadowAtlas.SunTileSize;
        int expected = (whole - sun) / (ShadowAtlas.TileSize * ShadowAtlas.TileSize);
        tiles.Should().HaveCount(expected).And.OnlyHaveUniqueItems();
        atlas.FreeTiles.Should().Be(0);
        foreach (ShadowTile tile in tiles)
        {
            ShadowAtlasTestsBuilder.Overlaps(tile, ShadowAtlas.Sun).Should().BeFalse();
            (tile.X + tile.Size).Should().BeLessThanOrEqualTo(ShadowAtlas.Size);
            (tile.Y + tile.Size).Should().BeLessThanOrEqualTo(ShadowAtlas.Size);
        }
    }

    [Fact]
    public void HandsTilesOutAgainAfterAReset()
    {
        ShadowAtlas atlas = _builder.Build();
        ShadowAtlasTestsBuilder.AllocateAll(atlas);

        atlas.Reset();

        ShadowTile tile;
        atlas.FreeTiles.Should().BeGreaterThan(0);
        atlas.TryAllocate(out tile).Should().BeTrue();
    }
}
