using System;

using Straylight.Extensions.Terrain;
using Straylight.Extensions.Terrain.Ground;

namespace Straylight.Editor.Core.Landscape;

/// <summary>One kind of data of one tile of the ground, copied before an edit and after it.</summary>
public sealed class TerrainTileEdit
{
    public readonly int TileX;
    public readonly int TileZ;
    public readonly TerrainDataType Data;
    public readonly byte[] Before;

    public TerrainTileEdit(TerrainTable table, int tileX, int tileZ, TerrainDataType data)
    {
        TileX = tileX;
        TileZ = tileZ;
        Data = data;
        Before = Copy(table);
        After = Array.Empty<byte>();
    }

    public byte[] After { get; private set; }

    /// <summary>Copies the tile as it is now; false when it is as it was.</summary>
    public bool End(TerrainTable table)
    {
        After = Copy(table);
        return !After.AsSpan().SequenceEqual(Before);
    }

    // 65 by 65 samples of 4 bytes, or 64 by 64 cells of one.
    private byte[] Copy(TerrainTable table)
    {
        int side = TerrainDocument.TileCells + 1;
        byte[] bytes = new byte[side * side * sizeof(float)];
        if (Data == TerrainDataType.Cells)
        {
            bytes = new byte[TerrainDocument.TileCells * TerrainDocument.TileCells];
        }

        table.CopyTile(TileX, TileZ, Data, bytes);
        return bytes;
    }
}
