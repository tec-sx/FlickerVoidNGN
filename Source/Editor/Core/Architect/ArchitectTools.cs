using System.Collections.Generic;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Tools;

namespace Straylight.Editor.Core.Architect;

/// <summary>
/// The Architect's tools in the editor's one list: Greybox's Building entry (drawn, then raised), buildings as shapes edited live,
/// and the keys of the tools inside a building, in their own section.
/// </summary>
public static class ArchitectTools
{
    public const string Section = "Architect";

    public const string Select = "Architect.Select";
    public const string PushWall = "Architect.PushWall";
    public const string MoveCorner = "Architect.MoveCorner";
    public const string Wall = "Architect.Wall";
    public const string Opening = "Architect.Opening";
    public const string Fitting = "Architect.Fitting";

    public static void Register(EditorTools tools)
    {
        tools.AddShapeKind(ArchitectMode.BuildingKind);
        tools.AddLiveKind(ArchitectMode.BuildingKind);
        KeyBindings bindings = tools.Bindings;
        bindings.Add(Section, "Select", "Select", new KeyChord(ViewportKey.Q));
        bindings.Add(Section, "PushWall", "Push wall", new KeyChord(ViewportKey.P));
        bindings.Add(Section, "MoveCorner", "Move corner", new KeyChord(ViewportKey.C));
        bindings.Add(Section, "Wall", "Wall", new KeyChord(ViewportKey.L));
        bindings.Add(Section, "Opening", "Opening", new KeyChord(ViewportKey.O));
        bindings.Add(Section, "Fitting", "Door or window", new KeyChord(ViewportKey.D));
        List<string> components = new List<string>();
        components.Add("transform");
        EntityPreset preset = new EntityPreset("Building", components, GreyboxTools.Heading) { Icon = "Building" };
        AddEntry entry = new AddEntry(preset, GreyboxTools.Heading, null, true);
        entry.Draws = ArchitectMode.BuildingKind;
        tools.Add(entry, Section);
    }

    /// <summary>The tool a binding chooses, or false for a binding of another section.</summary>
    public static bool TryGetTool(string binding, out ArchitectToolType tool)
    {
        tool = ArchitectToolType.Select;
        switch (binding)
        {
            case Select:
                tool = ArchitectToolType.Select;
                return true;
            case PushWall:
                tool = ArchitectToolType.PushWall;
                return true;
            case MoveCorner:
                tool = ArchitectToolType.MoveCorner;
                return true;
            case Wall:
                tool = ArchitectToolType.Wall;
                return true;
            case Opening:
                tool = ArchitectToolType.Opening;
                return true;
            case Fitting:
                tool = ArchitectToolType.Fitting;
                return true;
        }

        return false;
    }
}
