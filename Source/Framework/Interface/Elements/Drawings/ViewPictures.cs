using System.IO;
using System.Numerics;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Elements.Drawings;

/// <summary>Where the pictures views show come from: files by their paths, and what models give as objects.</summary>
public abstract class ViewPictures
{
    /// <summary>
    /// The picture of a file or an object and its size in the interface's units, one that is tiled to be sampled round its edges; false
    /// while there is none to show. What is wrong with one is thrown the first time, as an <see cref="InvalidDataException"/>.
    /// </summary>
    public abstract bool Find(object source, bool isTiled, out PaintPicture picture, out Vector2 size);

    /// <summary>A file was saved, so its picture is read again when it is next asked for.</summary>
    public abstract void Forget(string path);
}
