using System;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Tools;
using Straylight.Editor.Core.Viewports;

namespace Straylight.Editor.Core.Landscape;

/// <summary>What the Terrain extension adds to Landscape: the groups Sculpt, Paint and Shape, and its rows whose edits show at once.</summary>
public static class TerrainTools
{
    public const string Sculpt = "Sculpt";
    public const string Paint = "Paint";
    public const string Shape = "Shape";

    public static void Register(EditorTools tools)
    {
        tools.AddLiveKind(TerrainDocument.PathKind);
        tools.AddLiveKind(TerrainDocument.AreaKind);
        TerrainToolSettings settings = new TerrainToolSettings();
        LandscapeTool[] sculpt = new LandscapeTool[]
        {
            Make(settings, TerrainToolType.Raise, "Raise", nameof(LucideIcons.GroundRaise), ViewportKey.U, "Drag to raise the ground; Ctrl lowers, Shift smooths."),
            Make(settings, TerrainToolType.Smooth, "Smooth", nameof(LucideIcons.GroundSmooth), ViewportKey.S, "Drag to even the ground out."),
            Make(settings, TerrainToolType.Level, "Level", nameof(LucideIcons.GroundLevel), ViewportKey.V, "Drag to bring the ground to one height; Ctrl+click picks it, Shift smooths."),
            new TerrainRampTool(settings),
            Make(settings, TerrainToolType.Noise, "Noise", nameof(LucideIcons.GroundNoise), ViewportKey.N, "Drag to roughen the ground; Ctrl turns it over, Shift smooths."),
            Make(settings, TerrainToolType.Terrace, "Terrace", nameof(LucideIcons.GroundTerrace), ViewportKey.Y, "Drag to cut the slope into steps; Shift smooths."),
            Make(settings, TerrainToolType.Erode, "Erode", nameof(LucideIcons.GroundErode), ViewportKey.O, "Hold to wear the ground down with rain; Shift smooths."),
            Make(settings, TerrainToolType.Hole, "Hole", nameof(LucideIcons.GroundHole), ViewportKey.X, "Drag to cut a hole for a cave or a cellar; Ctrl mends it."),
        };
        tools.Landscape.AddGroup(Sculpt, 10, sculpt, nameof(LucideIcons.Mountain));
        LandscapeTool[] paint = new LandscapeTool[]
        {
            Make(settings, TerrainToolType.Paint, "Paint", nameof(LucideIcons.Brush), ViewportKey.P, "Drag to paint the chosen layer; Ctrl takes it away, 1 to 9 choose a layer."),
            Make(settings, TerrainToolType.Tone, "Tone", nameof(LucideIcons.Materials), ViewportKey.C, "Drag to tint what is painted; Ctrl clears the tint."),
            Make(settings, TerrainToolType.Damp, "Damp", nameof(LucideIcons.Droplet), ViewportKey.W, "Drag to make the ground damp, darker and smoother; Ctrl dries it."),
        };
        tools.Landscape.AddGroup(Paint, 20, paint, nameof(LucideIcons.Brush));
        LandscapeTool[] shape = new LandscapeTool[]
        {
            new TerrainRoadTool(),
            new TerrainAreaTool(),
            new TerrainStampTool(settings),
        };
        tools.Landscape.AddGroup(Shape, 30, shape, nameof(LucideIcons.Road));
    }

    /// <summary>What a scene without a ground says to any tool that needs one.</summary>
    public static string? FindProblem(LandscapeMode mode)
    {
        if (mode.Ground.Table is not null)
        {
            return null;
        }

        return "The scene has no ground yet: press Create ground in the Tool panel.";
    }

    /// <summary>What the ground's tools are set to, or null where there are none.</summary>
    public static TerrainToolSettings? FindSettings(ModeTools tools)
    {
        for (int i = 0; i < tools.Groups.Count; i++)
        {
            TerrainBrushTool? brush = tools.Groups[i].Tools[0] as TerrainBrushTool;
            if (brush is not null)
            {
                return brush.Settings;
            }
        }

        return null;
    }

    private static TerrainBrushTool Make(TerrainToolSettings settings, TerrainToolType type, string name, string icon, ViewportKey key, string hint)
    {
        return new TerrainBrushTool(settings, type, name, icon, new KeyChord(key), hint);
    }
}
