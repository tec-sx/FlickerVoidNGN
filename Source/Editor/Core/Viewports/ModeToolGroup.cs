using System.Collections.Generic;

namespace Straylight.Editor.Core.Viewports;

/// <summary>A group of a mode's tools: one button in the rail, its tools in the strip over the view.</summary>
public sealed class ModeToolGroup
{
    public readonly string Name;
    public readonly string Icon;

    /// <summary>Its place in the rail, least first.</summary>
    public readonly int Order;

    private readonly ModeTool[] _tools;

    public ModeToolGroup(string name, string icon, int order, ModeTool[] tools)
    {
        Name = name;
        Icon = icon;
        Order = order;
        _tools = tools;
        LastTool = tools[0];
    }

    public IReadOnlyList<ModeTool> Tools
    {
        get { return _tools; }
    }

    /// <summary>The tool taken from it last, which its button takes again.</summary>
    public ModeTool LastTool { get; set; }
}
