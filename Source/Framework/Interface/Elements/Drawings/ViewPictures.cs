using System.Numerics;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Elements.Drawings;

/// <summary>Where the pictures views show come from: files by their paths, and what models give as objects.</summary>
public abstract class ViewPictures
{
    /// <summary>The picture of a file or an object and its size in the interface's units; false while there is none to show.</summary>
    public abstract bool Find(object source, out PaintPicture picture, out Vector2 size);
}
