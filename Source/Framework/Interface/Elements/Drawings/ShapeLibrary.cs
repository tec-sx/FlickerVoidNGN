using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Straylight.Framework.Elements.Markup;
using Straylight.Framework.Painting.Outlines;

namespace Straylight.Framework.Elements.Drawings;

/// <summary>The outlines views draw by their paths, worked out once for each path and each line along it.</summary>
internal sealed class ShapeLibrary
{
    // How far a curve may be from the true one, in the interface's units.
    private const float Fineness = 0.02f;

    private readonly Dictionary<string, ShapePath> _shapes = new Dictionary<string, ShapePath>(StringComparer.Ordinal);
    private readonly OutlineTable _outlines;
    private readonly ViewProblems _problems;
    private readonly Outline _drawn = new Outline();
    private readonly Outline _line = new Outline();
    private readonly Stroker _stroker = new Stroker();

    public ShapeLibrary(OutlineTable outlines, ViewProblems problems)
    {
        _outlines = outlines;
        _problems = problems;
    }

    /// <summary>The outline of a path, told where it is written should it be wrong.</summary>
    public ShapePath Get(string path, MarkupAttribute place)
    {
        ShapePath? shape;
        if (_shapes.TryGetValue(path, out shape))
        {
            return shape;
        }

        shape = new ShapePath(path);
        shape.Outline = OutlineTable.None;
        _shapes.Add(path, shape);
        try
        {
            Draw(path);
        }
        catch (InvalidDataException wrong)
        {
            _problems.Add(place, wrong.Message);
            _drawn.Clear();
        }

        if (_drawn.Contours.Length == 0)
        {
            return shape;
        }

        Vector2 least;
        _drawn.GetBounds(out least, out shape.Reach);
        shape.Reach = Vector2.Max(shape.Reach, Vector2.Zero);
        shape.Outline = _outlines.Add(_drawn);
        return shape;
    }

    /// <summary>The outline of a line along a path.</summary>
    public int GetLine(ShapePath shape, in Stroke stroke)
    {
        for (int i = 0; i < shape.Lines.Length; i++)
        {
            Stroke known = shape.Lines[i].Stroke;
            if (known.Width == stroke.Width && known.Ends == stroke.Ends && known.Joins == stroke.Joins)
            {
                return shape.Lines[i].Outline;
            }
        }

        ShapeLine line;
        line.Stroke = stroke;
        line.Outline = OutlineTable.None;
        if (shape.Reach != Vector2.Zero || shape.Outline != OutlineTable.None)
        {
            Draw(shape.Path);
            _line.Clear();
            _stroker.Add(_drawn, stroke, _line);
            line.Outline = _outlines.Add(_line);
        }

        Array.Resize(ref shape.Lines, shape.Lines.Length + 1);
        shape.Lines[shape.Lines.Length - 1] = line;
        return line.Outline;
    }

    private void Draw(string path)
    {
        _drawn.Clear();
        OutlineReader.Read(path, _drawn, Fineness);
    }
}
