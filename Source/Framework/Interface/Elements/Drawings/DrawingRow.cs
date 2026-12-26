using System.Numerics;

namespace Straylight.Framework.Elements.Drawings;

/// <summary>What an icon, a shape, a picture or a stage shows.</summary>
internal struct DrawingRow
{
    public int Node;

    /// <summary>The <see cref="Icon"/>, the <see cref="ShapePath"/>, or the picture's path or object; null for nothing.</summary>
    public object? Source;

    /// <summary>How large it is by itself.</summary>
    public Vector2 Size;
}
