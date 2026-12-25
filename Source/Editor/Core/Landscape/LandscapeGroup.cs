using System.Collections.Generic;

namespace Straylight.Editor.Core.Landscape;

/// <summary>A group of the Landscape mode's tools: one button in the rail, its tools in the strip over the view.</summary>
public sealed class LandscapeGroup
{
    public readonly string Name;
    public readonly string Icon;

    /// <summary>Its place in the rail, least first.</summary>
    public readonly int Order;

    private readonly LandscapeTool[] _tools;

    public LandscapeGroup(string name, string icon, int order, LandscapeTool[] tools)
    {
        Name = name;
        Icon = icon;
        Order = order;
        _tools = tools;
        LastTool = tools[0];
    }

    public IReadOnlyList<LandscapeTool> Tools
    {
        get { return _tools; }
    }

    /// <summary>The tool taken from it last, which its button takes again.</summary>
    public LandscapeTool LastTool { get; set; }
}
