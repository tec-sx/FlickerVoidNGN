using System;

using Straylight.Editor.Core.Landscape;
using Straylight.Editor.Core.Tools;

namespace Straylight.Editor.Core.Water;

/// <summary>What the Water extension adds to Landscape: the group Water with River, Lake and Sea, and its rows whose edits show at once.</summary>
public static class WaterTools
{
    public const string Group = "Water";

    private const int Order = 40;

    public static void Register(EditorTools tools)
    {
        tools.AddLiveKind(WaterTool.RowKind);
        LandscapeTool[] water = new LandscapeTool[] { new RiverTool(), new LakeTool(), new SeaTool() };
        tools.Landscape.AddGroup(Group, Order, water, nameof(LucideIcons.Waves));
    }
}
