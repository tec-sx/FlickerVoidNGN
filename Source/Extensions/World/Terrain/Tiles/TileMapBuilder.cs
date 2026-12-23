using System;
using System.Numerics;
using Straylight.Extensions.Terrain.Ground;

namespace Straylight.Extensions.Terrain.Tiles;

/// <summary>
/// Writes a tile's picture, a texel a sample, in three bands one under the other: the ground's colour, linear, which a ray's hit
/// reads at the vertices' uv; the tone with the damp beside it; and the layers (the base's number, the overlay's, how much it covers),
/// which the ground's master blends.
/// </summary>
internal static class TileMapBuilder
{
    public const int Width = TerrainGrid.TileSamples;
    public const int Height = TerrainGrid.TileSamples * 3;

    private const int ToneBand = Width * TerrainGrid.TileSamples;
    private const int LayerBand = ToneBand * 2;

    public static void Build(TerrainGrid grid, int tileX, int tileZ, Span<uint> texels)
    {
        ReadOnlySpan<TerrainLayer> layers = grid.Head.Layers;
        int first = ((tileZ * grid.SamplesX) + tileX) * TerrainGrid.TileCells;
        for (int row = 0; row < TerrainGrid.TileSamples; row++)
        {
            int sample = first + (row * grid.SamplesX);
            int texel = row * Width;
            for (int column = 0; column < Width; column++)
            {
                Vector3 color = grid.GetSampleColor(sample + column, layers);
                texels[texel + column] = Pack(color);
                texels[texel + ToneBand + column] = grid.Tone[sample + column];
                texels[texel + LayerBand + column] = grid.Control[sample + column];
            }
        }
    }

    private static uint Pack(Vector3 color)
    {
        Vector3 held = Vector3.Clamp(color, Vector3.Zero, Vector3.One);
        Vector3 bytes = (held * 255) + new Vector3(0.5f);
        return (uint)bytes.X | ((uint)bytes.Y << 8) | ((uint)bytes.Z << 16) | 0xFF000000;
    }
}
