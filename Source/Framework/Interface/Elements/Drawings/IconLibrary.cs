using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Straylight.Framework.Elements.Markup;
using Straylight.Framework.Painting.Outlines;

namespace Straylight.Framework.Elements.Drawings;

/// <summary>
/// The icons views name, from files such as <c>&lt;Icons name="Line" box="24" line="2" ends="round" joins="round"&gt;&lt;Icon name="Lock"
/// path="M 5 11 ..."/&gt;&lt;/Icons&gt;</c>, whose lock is <c>Line.Lock</c>. One is worked out when it is first shown.
/// </summary>
internal sealed class IconLibrary
{
    // As fine as a path of a 24 box has to be where an icon fills a screen.
    private const float Fineness = 1f / 2000;

    private readonly Dictionary<string, Icon> _icons = new Dictionary<string, Icon>(StringComparer.Ordinal);
    private readonly OutlineTable _outlines;
    private readonly ViewProblems _problems;
    private readonly Outline _drawn = new Outline();
    private readonly Outline _line = new Outline();
    private readonly Stroker _stroker = new Stroker();

    public IconLibrary(OutlineTable outlines, ViewProblems problems)
    {
        _outlines = outlines;
        _problems = problems;
    }

    /// <summary>Counts the files read, as icons may be others after it.</summary>
    public int Version { get; private set; }

    public Icon? Find(string name)
    {
        Icon? icon;
        _icons.TryGetValue(name, out icon);
        return icon;
    }

    /// <summary>Adds the icons of a file, in place of those that had their names.</summary>
    public void Add(string text, string path)
    {
        MarkupElement root = MarkupReader.Read(text, path);
        if (root.Name != "Icons")
        {
            throw new MarkupException(root, "a file of icons begins with Icons.");
        }

        string? set = null;
        float box = 24;
        Stroke line = default;
        for (int i = 0; i < root.Attributes.Count; i++)
        {
            MarkupAttribute attribute = root.Attributes[i];
            switch (attribute.Name)
            {
                case "name":
                    set = attribute.Value;
                    break;
                case "box":
                    box = ReadNumber(attribute);
                    break;
                case "line":
                    line.Width = ReadNumber(attribute);
                    break;
                case "ends":
                    line.Ends = ReadEnds(attribute);
                    break;
                case "joins":
                    line.Joins = ReadJoins(attribute);
                    break;
                default:
                    throw new MarkupException(attribute, "Icons has no '" + attribute.Name + "'.");
            }
        }

        for (int i = 0; i < root.Children.Count; i++)
        {
            AddIcon(root.Children[i], set, box, line);
        }

        Version++;
    }

    /// <summary>An icon's number in the table of outlines; none for one that draws nothing.</summary>
    public int GetOutline(Icon icon)
    {
        if (icon.IsDrawn)
        {
            return icon.Outline;
        }

        icon.IsDrawn = true;
        icon.Outline = OutlineTable.None;
        _drawn.Clear();
        try
        {
            OutlineReader.Read(icon.Path, _drawn, icon.Box * Fineness);
        }
        catch (InvalidDataException wrong)
        {
            _problems.Add("The icon '" + icon.Name + "': " + wrong.Message);
            return OutlineTable.None;
        }

        if (icon.Line.Width > 0)
        {
            _line.Clear();
            _stroker.Add(_drawn, icon.Line, _line);
            icon.Outline = _outlines.Add(_line);
        }
        else
        {
            icon.Outline = _outlines.Add(_drawn);
        }

        return icon.Outline;
    }

    private void AddIcon(MarkupElement element, string? set, float box, in Stroke line)
    {
        MarkupAttribute? name = element.Find("name");
        MarkupAttribute? path = element.Find("path");
        if (element.Name != "Icon" || name == null || path == null || element.Attributes.Count != 2)
        {
            throw new MarkupException(element, "an icon is written <Icon name=\"Lock\" path=\"M 5 11 ...\"/>.");
        }

        string whole = name.Value;
        if (set != null)
        {
            whole = set + "." + whole;
        }

        _icons[whole] = new Icon(whole, path.Value, box, line);
    }

    private static float ReadNumber(MarkupAttribute attribute)
    {
        float number;
        if (!float.TryParse(attribute.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out number) || !(number > 0))
        {
            throw new MarkupException(attribute, "'" + attribute.Value + "' is no length.");
        }

        return number;
    }

    private static LineEndType ReadEnds(MarkupAttribute attribute)
    {
        switch (attribute.Value)
        {
            case "flat":
                return LineEndType.Flat;
            case "round":
                return LineEndType.Round;
            case "square":
                return LineEndType.Square;
            default:
                throw new MarkupException(attribute, "it takes flat, round or square.");
        }
    }

    private static LineJoinType ReadJoins(MarkupAttribute attribute)
    {
        switch (attribute.Value)
        {
            case "sharp":
                return LineJoinType.Sharp;
            case "round":
                return LineJoinType.Round;
            case "cut":
                return LineJoinType.Cut;
            default:
                throw new MarkupException(attribute, "it takes sharp, round or cut.");
        }
    }
}
