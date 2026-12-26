using Straylight.Framework.Painting.Outlines;

namespace Straylight.Framework.Elements.Drawings;

/// <summary>A sign of an icon file: its path in a square box, filled or drawn as a line.</summary>
internal sealed class Icon
{
    public readonly string Name;
    public readonly string Path;

    /// <summary>How wide and high the box its path is drawn in is.</summary>
    public readonly float Box;

    /// <summary>The line it is drawn with; no width for one that is filled.</summary>
    public readonly Stroke Line;

    /// <summary>Its number in the table of outlines, once it was first shown.</summary>
    public int Outline;
    public bool IsDrawn;

    public Icon(string name, string path, float box, in Stroke line)
    {
        Name = name;
        Path = path;
        Box = box;
        Line = line;
    }
}
