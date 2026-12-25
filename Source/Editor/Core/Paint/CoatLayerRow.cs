namespace Straylight.Editor.Core.Paint;

/// <summary>A layer painted on a thing, as a row of its list: its number, over which every higher one lies, and its material's tile.</summary>
public sealed class CoatLayerRow
{
    public CoatLayerRow(int number, PaintTile tile)
    {
        Number = number;
        Tile = tile;
    }

    public int Number { get; }

    public PaintTile Tile { get; }
}
