using System.Numerics;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Extensions.Terrain.Ground;
using Straylight.Extensions.Terrain.Tiles;

namespace Straylight.Extensions.Terrain.Tests.Tiles;

/// <summary>A tile's mesh and picture as they are written from the grid, without a GPU.</summary>
public sealed class TileMeshBuilderTests
{
    private readonly TileMeshBuilderTestsBuilder _builder = new TileMeshBuilderTestsBuilder();

    [Fact]
    public void ATileIsATriangleOnEitherSideOfEachCellsDiagonal()
    {
        TerrainGrid grid = _builder.Build(1, 1, (x, z) => 0);

        int indices = _builder.Write(grid, 0, 0);

        indices.Should().Be(8192 * 3);
        _builder.Positions.Length.Should().Be(4225);
        _builder.Positions[^1].Should().Be(new Vector3(32, 0, 32));
        for (int i = 0; i < indices; i += 3)
        {
            Vector3 first = _builder.Positions[_builder.Indices[i]];
            Vector3 second = _builder.Positions[_builder.Indices[i + 1]];
            Vector3 third = _builder.Positions[_builder.Indices[i + 2]];
            // A front is clockwise, so its cross product points into the ground.
            Vector3.Cross(second - first, third - first).Y.Should().BeNegative();
        }
    }

    [Fact]
    public void AHoleHasNoTriangles()
    {
        TerrainGrid grid = _builder.Build(1, 1, (x, z) => 0);
        grid.Cells[65] = TerrainGrid.Hole;

        _builder.Write(grid, 0, 0).Should().Be(8190 * 3);
        Array.Fill(grid.Cells, TerrainGrid.Hole);
        _builder.Write(grid, 0, 0).Should().Be(0);
    }

    [Fact]
    public void NeighboursMeetWithoutASeam()
    {
        TerrainGrid grid = _builder.Build(2, 1, (x, z) => MathF.Sin(x * 0.7f) + (z * z * 0.01f));
        _builder.Write(grid, 0, 0);
        VertexAttributes[] west = (VertexAttributes[])_builder.Attributes.Clone();
        Vector3[] westPlaces = (Vector3[])_builder.Positions.Clone();

        _builder.Write(grid, 1, 0);

        for (int row = 0; row < 65; row++)
        {
            int edge = row * 65;
            _builder.Attributes[edge].Normal.Should().Be(west[edge + 64].Normal);
            _builder.Positions[edge].Y.Should().Be(westPlaces[edge + 64].Y);
        }
    }

    [Fact]
    public void AVertexReadsItsSamplesTexelOfThePicture()
    {
        TerrainGrid grid = _builder.Build(2, 2, (x, z) => 0);
        int sample = (70 * grid.SamplesX) + 80;
        grid.Control[sample] = 0x00400201;
        grid.Tone[sample] = 0x20FF4080;

        _builder.Write(grid, 1, 1);

        int vertex = (6 * 65) + 16;
        Vector2 uv = _builder.Attributes[vertex].Uv;
        int x = (int)(uv.X * TileMapBuilder.Width);
        int y = (int)(uv.Y * TileMapBuilder.Height);
        x.Should().Be(16);
        y.Should().Be(6);
        _builder.Texels[((y + 65) * 65) + x].Should().Be(0x20FF4080);
        _builder.Texels[((y + 130) * 65) + x].Should().Be(0x00400201);
        uint color = _builder.Texels[(y * 65) + x];
        Vector3 expected = grid.GetSampleColor(sample, grid.Season.Colors) * 255;
        (color & 255).Should().BeCloseTo((uint)MathF.Round(expected.X), 1);
        ((color >> 8) & 255).Should().BeCloseTo((uint)MathF.Round(expected.Y), 1);
        ((color >> 16) & 255).Should().BeCloseTo((uint)MathF.Round(MathF.Min(expected.Z, 255)), 1);
        (color >> 24).Should().Be(255);
    }
}
