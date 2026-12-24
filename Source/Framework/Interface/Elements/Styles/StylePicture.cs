namespace Straylight.Framework.Elements.Styles;

/// <summary>A picture that fills a box: stretched over it, or repeated as tiles from its top left.</summary>
public sealed class StylePicture
{
    /// <summary>The file, under the folder the view's file stands in or the content's.</summary>
    public readonly string Path;

    /// <summary>A tile's width and height; 0 stretches the picture over the box.</summary>
    public float TileWidth;
    public float TileHeight;

    public float Opacity = 1;

    public StylePicture(string path)
    {
        Path = path;
    }
}
