using System;

namespace Straylight.Engine.Managers.Graphics.Rendering.Shadows;

/// <summary>
/// Hands out squares of the one depth texture every shadow is drawn into: the top-left quarter for the sun, and the rest in
/// tiles of 512, 256 or 128 texels for spot lights (one each) and point lights (one per cube face). A tile stays its holder's until
/// it is freed, so a shadow drawn into it can be kept from frame to frame. Large tiles are placed from the top and small ones from
/// the bottom, so the small do not break up the room the large need.
/// </summary>
public sealed class ShadowAtlas
{
    public const int Size = 4096;
    public const int SunTileSize = 2048;

    /// <summary>The largest tile a lamp's shadow gets, and the size <see cref="TryAllocate(out ShadowTile)"/> hands out.</summary>
    public const int TileSize = 512;

    /// <summary>The smallest tile, which the atlas is counted in: a cell.</summary>
    public const int SmallestTileSize = 128;

    private const int CellsPerRow = Size / SmallestTileSize;
    private const int SunCells = SunTileSize / SmallestTileSize;

    private readonly bool[] _taken = new bool[CellsPerRow * CellsPerRow];
    private int _freeCells;

    public ShadowAtlas()
    {
        Reset();
    }

    public static ShadowTile Sun
    {
        get { return new ShadowTile(0, 0, SunTileSize); }
    }

    /// <summary>How many tiles of the largest size the free room amounts to.</summary>
    public int FreeTiles
    {
        get { return _freeCells / CellsOf(TileSize); }
    }

    /// <summary>The free room in cells, of which the atlas has 768 beside the sun's quarter.</summary>
    public int FreeCells
    {
        get { return _freeCells; }
    }

    /// <summary>The cells a tile of the size covers: 1, 4 or 16.</summary>
    public static int CellsOf(int size)
    {
        int side = size / SmallestTileSize;
        return side * side;
    }

    /// <summary>Frees every tile but the sun's.</summary>
    public void Reset()
    {
        Array.Clear(_taken);
        for (int row = 0; row < SunCells; row++)
        {
            Array.Fill(_taken, true, row * CellsPerRow, SunCells);
        }

        _freeCells = (CellsPerRow * CellsPerRow) - (SunCells * SunCells);
    }

    /// <summary>A free tile of the largest size, which is its taker's until freed.</summary>
    public bool TryAllocate(out ShadowTile tile)
    {
        return TryAllocate(TileSize, out tile);
    }

    /// <summary>A free tile of 512, 256 or 128 texels, which is its taker's until freed; false when no room of that size is left.</summary>
    public bool TryAllocate(int size, out ShadowTile tile)
    {
        if (size != TileSize && size != TileSize / 2 && size != SmallestTileSize)
        {
            throw new ArgumentOutOfRangeException(nameof(size), "A shadow tile is 512, 256 or 128 texels wide.");
        }

        // The room is walked one largest tile's worth at a time, the large from the first and the small from the last, and a small
        // tile takes the first free place inside it, so small tiles fill one large tile's room before they open the next.
        int side = size / SmallestTileSize;
        int blockSide = TileSize / SmallestTileSize;
        int blocksPerRow = CellsPerRow / blockSide;
        int blocks = blocksPerRow * blocksPerRow;
        int inBlock = blockSide / side;
        for (int step = 0; step < blocks; step++)
        {
            int block = step;
            if (size != TileSize)
            {
                block = blocks - 1 - step;
            }

            int blockColumn = (block % blocksPerRow) * blockSide;
            int blockRow = (block / blocksPerRow) * blockSide;
            for (int place = 0; place < inBlock * inBlock; place++)
            {
                int column = blockColumn + ((place % inBlock) * side);
                int row = blockRow + ((place / inBlock) * side);
                if (!IsFree(column, row, side))
                {
                    continue;
                }

                Mark(column, row, side, true);
                _freeCells -= side * side;
                tile = new ShadowTile(column * SmallestTileSize, row * SmallestTileSize, size);
                return true;
            }
        }

        tile = new ShadowTile();
        return false;
    }

    /// <summary>Gives a tile back; the sun's is never freed.</summary>
    public void Free(in ShadowTile tile)
    {
        int side = tile.Size / SmallestTileSize;
        int column = tile.X / SmallestTileSize;
        int row = tile.Y / SmallestTileSize;
        if (side == 0 || side * SmallestTileSize > TileSize || !_taken[(row * CellsPerRow) + column])
        {
            return;
        }

        Mark(column, row, side, false);
        _freeCells += side * side;
    }

    private bool IsFree(int column, int row, int side)
    {
        for (int y = row; y < row + side; y++)
        {
            for (int x = column; x < column + side; x++)
            {
                if (_taken[(y * CellsPerRow) + x])
                {
                    return false;
                }
            }
        }

        return true;
    }

    private void Mark(int column, int row, int side, bool taken)
    {
        for (int y = row; y < row + side; y++)
        {
            Array.Fill(_taken, taken, (y * CellsPerRow) + column, side);
        }
    }
}
