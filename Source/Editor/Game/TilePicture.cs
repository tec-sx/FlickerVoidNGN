namespace Straylight.Editor.Game;

/// <summary>A small picture the editor drew, such as a tile of a palette: its pixels, four bytes each in the order red, green, blue, alpha, row after row.</summary>
public sealed class TilePicture
{
    public TilePicture(byte[] pixels, int width, int height)
    {
        Pixels = pixels;
        Width = width;
        Height = height;
    }

    public byte[] Pixels { get; }

    public int Width { get; }

    public int Height { get; }
}
