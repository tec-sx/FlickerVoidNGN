namespace Straylight.Framework.Gameplay.Navigation;

/// <summary>
/// How the walkable ground is built: the size of its cells and tiles, the walker it is built for, and how soon and how much of it is
/// built again after the ground changed. Plain fields, set before the Navigation Manager is made.
/// </summary>
public sealed class NavigationOptions
{
    /// <summary>Metres across a cell of the ground's grid; heights are kept at half of it.</summary>
    public float CellSize = 0.2f;

    /// <summary>Cells along a side of a tile.</summary>
    public int TileCells = 24;

    /// <summary>The walker the ground is built for: how far from walls it keeps.</summary>
    public float WalkerRadius = 0.3f;

    /// <summary>The room above the ground a walker needs.</summary>
    public float WalkerHeight = 1.8f;

    /// <summary>The highest step a walker takes.</summary>
    public float StepHeight = 0.35f;

    /// <summary>The steepest ground a walker stands on, in degrees.</summary>
    public float MaxSlope = 45;

    /// <summary>Seconds the ground of a tile must stay still before the tile is built again.</summary>
    public float SettleSeconds = 0.5f;

    /// <summary>Tiles built again in one update at most, of those that settled; tiles never built are built at once.</summary>
    public int RebuildsPerFrame = 2;

    /// <summary>Ways found for movers in one update at most; the rest of a crowd told to go at once take their turns in the next ones.</summary>
    public int WaysPerFrame = 100;

    /// <summary>How far from a point the ground is looked for, across and up or down, when a path starts or ends there.</summary>
    public float SearchRange = 2;

    /// <summary>Polygons a path search looks at before it settles for the nearest it reached.</summary>
    public int MaxSearchNodes = 4096;

    public float TileSize
    {
        get
        {
            return CellSize * TileCells;
        }
    }
}
