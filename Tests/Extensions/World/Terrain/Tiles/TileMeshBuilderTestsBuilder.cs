using System.Numerics;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Extensions.Terrain.Ground;
using Straylight.Extensions.Terrain.Tiles;

namespace Straylight.Extensions.Terrain.Tests.Tiles;

/// <summary>A grid of half-metre cells whose final heights a test shapes, and what is written of its tiles.</summary>
internal sealed class TileMeshBuilderTestsBuilder
{
    public Vector3[] Positions { get; } = new Vector3[TileMeshBuilder.Vertices];

    public VertexAttributes[] Attributes { get; } = new VertexAttributes[TileMeshBuilder.Vertices];

    public uint[] Indices { get; } = new uint[TileMeshBuilder.MostIndices];

    public uint[] Texels { get; } = new uint[TileMapBuilder.Width * TileMapBuilder.Height];

    public TerrainGrid Build(int tilesX, int tilesZ, Func<float, float, float> height)
    {
        TerrainHead head = new TerrainHead();
        head.TilesX = tilesX;
        head.TilesZ = tilesZ;
        TerrainGrid grid = new TerrainGrid(head);
        for (int z = 0; z < grid.SamplesZ; z++)
        {
            for (int x = 0; x < grid.SamplesX; x++)
            {
                grid.Heights[(z * grid.SamplesX) + x] = height(x * grid.Cell, z * grid.Cell);
            }
        }

        return grid;
    }

    /// <summary>Writes the tile's mesh and picture; how many indices it has.</summary>
    public int Write(TerrainGrid grid, int tileX, int tileZ)
    {
        TileMapBuilder.Build(grid, tileX, tileZ, Texels);
        return TileMeshBuilder.Build(grid, tileX, tileZ, Positions, Attributes, Indices);
    }
}
