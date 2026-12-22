using System;
using System.Collections.Generic;
using Straylight.Engine.Managers.Graphics.Rendering.Lights;
using Straylight.Engine.Managers.Graphics.Rendering.Shadows;

using AwesomeAssertions;


namespace Straylight.Engine.Managers.Graphics.Tests.Rendering.Shadows;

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

    [Fact]
    public void HandsOutTilesOfThreeSizesThatNeverOverlap()
    {
        ShadowAtlas atlas = _builder.Build();
        List<ShadowTile> tiles = new List<ShadowTile>();
        int[] sizes = new int[] { 512, 128, 256, 128, 512, 256, 128 };
        foreach (int size in sizes)
        {
            ShadowTile tile;
            atlas.TryAllocate(size, out tile).Should().BeTrue();
            tile.Size.Should().Be(size);
            (tile.X % size).Should().Be(0);
            (tile.Y % size).Should().Be(0);
            tiles.Add(tile);
        }

        for (int a = 0; a < tiles.Count; a++)
        {
            ShadowAtlasTestsBuilder.Overlaps(tiles[a], ShadowAtlas.Sun).Should().BeFalse();
            for (int b = a + 1; b < tiles.Count; b++)
            {
                ShadowAtlasTestsBuilder.Overlaps(tiles[a], tiles[b]).Should().BeFalse();
            }
        }

        atlas.FreeCells.Should().Be(768 - 32 - 8 - 3);
    }

    [Fact]
    public void KeepsATileItsTakersUntilItIsFreed()
    {
        ShadowAtlas atlas = _builder.Build();
        ShadowTile first;
        atlas.TryAllocate(256, out first);
        List<ShadowTile> rest = new List<ShadowTile>();
        ShadowTile tile;
        while (atlas.TryAllocate(256, out tile))
        {
            rest.Add(tile);
        }

        bool whileFull = atlas.TryAllocate(128, out tile);
        atlas.Free(first);
        bool afterFreeing = atlas.TryAllocate(256, out tile);

        rest.Should().HaveCount(191, "the room beside the sun holds 192 tiles of 256 texels");
        whileFull.Should().BeFalse();
        afterFreeing.Should().BeTrue();
        tile.SameAs(first).Should().BeTrue("the freed tile is the only room there is");
    }

    [Fact]
    public void PlacesSmallTilesAwayFromTheLargeOnesSoTheLargeKeepTheirRoom()
    {
        ShadowAtlas atlas = _builder.Build();
        ShadowTile small;
        for (int index = 0; index < 16; index++)
        {
            atlas.TryAllocate(128, out small);
        }

        List<ShadowTile> large = ShadowAtlasTestsBuilder.AllocateAll(atlas);

        large.Should().HaveCount(47, "sixteen small tiles fill one large tile's room and leave the other 47 whole");
    }

    [Fact]
    public void RefusesASizeThatIsNoTileSize()
    {
        ShadowAtlas atlas = _builder.Build();
        ShadowTile tile;

        Action allocate = () => atlas.TryAllocate(300, out tile);

        allocate.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData(640, 0, 512)]
    [InlineData(192, 0, 256)]
    [InlineData(96, 0, 128)]
    [InlineData(300, 256, 256)]
    [InlineData(330, 256, 512)]
    [InlineData(110, 256, 256)]
    [InlineData(100, 256, 128)]
    [InlineData(210, 512, 512)]
    [InlineData(200, 512, 256)]
    public void ChoosesATileAsLargeAsTheLampOnScreenAndKeepsTheSizeHeldNearABorder(float diameter, int held, int expected)
    {
        LightGatherPass.ChooseSize(diameter, held).Should().Be(expected);
    }
}
