using System;

namespace Straylight.Framework.Elements.Markup;

/// <summary>What is wrong in a view's or a style's file, and where.</summary>
public sealed class MarkupException : Exception
{
    public readonly string Path;
    public readonly int Line;
    public readonly int Column;

    /// <summary>What is wrong, without the place.</summary>
    public readonly string Problem;

    public MarkupException(string path, int line, int column, string problem)
        : base(path + "(" + line + "," + column + "): " + problem)
    {
        Path = path;
        Line = line;
        Column = column;
        Problem = problem;
    }

    public MarkupException(MarkupElement element, string problem)
        : this(element.Path, element.Line, element.Column, problem)
    {
    }

    public MarkupException(MarkupAttribute attribute, string problem)
        : this(attribute.Path, attribute.Line, attribute.Column, problem)
    {
    }
}
