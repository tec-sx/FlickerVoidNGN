using System.Collections.Generic;

namespace Straylight.Framework.Elements.Inspection;

/// <summary>A rule that can speak of an element: what it is for, as its file writes it, and whether it holds now.</summary>
public sealed class ReportRule
{
    public readonly string Name;
    public readonly string Path;
    public readonly int Line;
    public readonly bool Holds;
    public readonly List<ReportLine> Lines = new List<ReportLine>();

    internal ReportRule(string name, string path, int line, bool holds)
    {
        Name = name;
        Path = path;
        Line = line;
        Holds = holds;
    }
}
