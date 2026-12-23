using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Tools;

namespace Straylight.Editor.Core.Landscape;

/// <summary>What the Foliage extension adds to Landscape: the group Foliage, and its rows whose edits show at once.</summary>
public static class FoliageTools
{
    public const string Group = "Foliage";

    public static void Register(EditorTools tools)
    {
        tools.AddLiveKind(FoliageDocument.FieldKind);
        tools.AddLiveKind(FoliageDocument.AreaKind);
        FoliageToolSettings settings = new FoliageToolSettings();
        LandscapeTool[] own = new LandscapeTool[]
        {
            Make(settings, FoliageToolType.Paint, nameof(LucideIcons.Sprout), ViewportKey.B, "Drag to plant what is chosen, closer the stronger the brush; Ctrl takes it out."),
            Make(settings, FoliageToolType.Erase, nameof(LucideIcons.Eraser), ViewportKey.E, "Drag to take the chosen plants out; Ctrl takes every plant."),
            Make(settings, FoliageToolType.Thin, nameof(LucideIcons.Thin), ViewportKey.T, "Drag to thin the chosen plants evenly, more the stronger the brush; Ctrl thins every plant."),
            new FoliageSingleTool(settings),
            new FoliageSelectTool(settings),
            new FoliageAreaTool(settings),
        };
        tools.Landscape.AddGroup(Group, 50, own, nameof(LucideIcons.Sprout));
    }

    /// <summary>Why no plant can be laid in the scene, or null.</summary>
    public static string? FindProblem(LandscapeMode mode)
    {
        if (mode.Plants.Extension is null)
        {
            return "The game has no Foliage extension: add it to its modules, then compile.";
        }

        if (mode.Scene.ScenePath is null)
        {
            return "Open a scene before planting: double-click one in the content browser.";
        }

        return null;
    }

    private static FoliageBrushTool Make(FoliageToolSettings settings, FoliageToolType type, string icon, ViewportKey key, string hint)
    {
        return new FoliageBrushTool(settings, type, icon, new KeyChord(key), hint);
    }
}
