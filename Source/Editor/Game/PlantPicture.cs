namespace Straylight.Editor.Game;

/// <summary>A drawn picture of a plant: its pixels, four bytes each in the order red, green, blue, alpha, row after row.</summary>
public sealed class PlantPicture
{
    public PlantPicture(byte[] pixels, int width, int height)
    {
        Pixels = pixels;
        Width = width;
        Height = height;
    }

    public byte[] Pixels { get; }

    public int Width { get; }

    public int Height { get; }
}
