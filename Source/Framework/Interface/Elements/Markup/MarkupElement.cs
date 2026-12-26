using System.Collections.Generic;

namespace Straylight.Framework.Elements.Markup;

/// <summary>A tag of a view's file, with what it says and what lies inside it.</summary>
public sealed class MarkupElement
{
    public readonly string Path;
    public readonly string Name;
    public readonly int Line;
    public readonly int Column;
    public readonly List<MarkupAttribute> Attributes = new List<MarkupAttribute>();
    public readonly List<MarkupElement> Children = new List<MarkupElement>();

    public MarkupElement(string path, string name, int line, int column)
    {
        Path = path;
        Name = name;
        Line = line;
        Column = column;
    }

    /// <summary>The attribute of a name, or null.</summary>
    public MarkupAttribute? Find(string name)
    {
        for (int i = 0; i < Attributes.Count; i++)
        {
            if (Attributes[i].Name == name)
            {
                return Attributes[i];
            }
        }

        return null;
    }
}
