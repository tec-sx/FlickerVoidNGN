using System;
using System.Numerics;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Extensions.Terrain.Ground;

namespace Straylight.Extensions.Terrain.Tiles;

/// <summary>
/// Writes a tile's mesh: a vertex a sample, in the tile's own space, lit across its edges as its neighbours are, two triangles a
/// cell that is no hole. A vertex's uv is its sample's texel in the first band of the tile's picture (<see cref="TileMapBuilder"/>).
/// </summary>
internal static class TileMeshBuilder
{
    public const int Vertices = TerrainGrid.TileSamples * TerrainGrid.TileSamples;
    public const int MostIndices = TerrainGrid.TileCells * TerrainGrid.TileCells * 6;

    /// <summary>How many indices were written; none for a tile that is one hole.</summary>
    public static int Build(TerrainGrid grid, int tileX, int tileZ, Span<Vector3> positions, Span<VertexAttributes> attributes, Span<uint> indices)
    {
        int firstX = tileX * TerrainGrid.TileCells;
        int firstZ = tileZ * TerrainGrid.TileCells;
        int vertex = 0;
        for (int row = 0; row < TerrainGrid.TileSamples; row++)
        {
            int z = firstZ + row;
            int sample = (z * grid.SamplesX) + firstX;
            float v = (row + 0.5f) / TileMapBuilder.Height;
            for (int column = 0; column < TerrainGrid.TileSamples; column++)
            {
                positions[vertex] = new Vector3(column * grid.Cell, grid.Heights[sample + column], row * grid.Cell);
                Vector3 normal = grid.GetSampleNormal(firstX + column, z);
                Vector2 uv = new Vector2((column + 0.5f) / TileMapBuilder.Width, v);
                attributes[vertex] = new VertexAttributes(normal, uv);
                vertex++;
            }
        }

        int written = 0;
        for (int row = 0; row < TerrainGrid.TileCells; row++)
        {
            int cell = ((firstZ + row) * (grid.SamplesX - 1)) + firstX;
            for (int column = 0; column < TerrainGrid.TileCells; column++)
            {
                if ((grid.Cells[cell + column] & TerrainGrid.Hole) != 0)
                {
                    continue;
                }

                uint a = (uint)((row * TerrainGrid.TileSamples) + column);
                uint b = a + 1;
                uint c = a + TerrainGrid.TileSamples;
                uint d = c + 1;
                indices[written] = a;
                indices[written + 1] = d;
                indices[written + 2] = c;
                indices[written + 3] = a;
                indices[written + 4] = b;
                indices[written + 5] = d;
                written += 6;
            }
        }

        return written;
    }
}
