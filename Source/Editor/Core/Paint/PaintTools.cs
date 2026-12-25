using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Tools;
using Straylight.Editor.Core.Viewports;

namespace Straylight.Editor.Core.Paint;

/// <summary>What the Paint mode has: the brushes of the painted layers, the decals, and the rows whose edits show at once.</summary>
public static class PaintTools
{
    public const string DecalKind = "decal";

    public const string LayersGroup = "Layers";

    public const string DecalGroup = "Decal";

    public static void Register(EditorTools tools)
    {
        tools.AddLiveKind(CoatDocument.Kind);
        tools.AddLiveKind(DecalKind);
        PaintToolSettings settings = new PaintToolSettings();
        ModeTool[] brushes = new ModeTool[]
        {
            new CoatTool(settings, tools.Bindings, CoatToolType.Paint, nameof(LucideIcons.Brush), new KeyChord(ViewportKey.P)),
            new CoatTool(settings, tools.Bindings, CoatToolType.Erase, nameof(LucideIcons.Eraser), new KeyChord(ViewportKey.E)),
            new CoatTool(settings, tools.Bindings, CoatToolType.Smooth, nameof(LucideIcons.GroundSmooth), new KeyChord(ViewportKey.S)),
        };
        tools.Paint.AddGroup(LayersGroup, 10, brushes, nameof(LucideIcons.Brush));
        DecalToolSettings decals = new DecalToolSettings();
        ModeTool[] lays = new ModeTool[] { new DecalTool(decals, tools.Bindings) };
        tools.Paint.AddGroup(DecalGroup, 20, lays);
    }

    /// <summary>What the brushes of the layers have in hand, which is one for all of them.</summary>
    public static PaintToolSettings FindSettings(ModeTools tools)
    {
        CoatTool brush = (CoatTool)tools.Groups[0].Tools[0];
        return brush.Settings;
    }

    /// <summary>The tool that lays decals.</summary>
    public static ModeTool FindDecalTool(ModeTools tools)
    {
        return tools.Groups[1].Tools[0];
    }

    /// <summary>Why nothing can be painted in the scene, or null.</summary>
    public static string? FindProblem(ToolMode mode)
    {
        return mode.Scene.ScenePath is null ? "Open a scene before painting: double-click one in the content browser." : null;
    }
}
