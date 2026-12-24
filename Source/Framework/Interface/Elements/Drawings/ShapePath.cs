using System;
using System.Numerics;

namespace Straylight.Framework.Elements.Drawings;

/// <summary>An outline a view's file draws by its path, once however many elements show it.</summary>
internal sealed class ShapePath
{
    public readonly string Path;

    /// <summary>How far it reaches from its own origin, which is as large as its element wants to be.</summary>
    public Vector2 Reach;

    /// <summary>Its number in the table of outlines, for its fill.</summary>
    public int Outline;

    /// <summary>The lines along it, one for each width and form it was drawn with.</summary>
    public ShapeLine[] Lines = Array.Empty<ShapeLine>();

    public ShapePath(string path)
    {
        Path = path;
    }
}
