using System.Collections.Generic;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Tools;

namespace Straylight.Editor.Core.Architect;

/// <summary>
/// The Architect's tools in the editor's one list: Greybox's Building entry (drawn, then raised), buildings as shapes edited live,
/// and the keys of the tools inside a building, in their own section (Select Q, Push wall P, Move corner C, Split wall K, Arc V, Wall L,
/// Room R, Pillar I, Opening N, Door or window D, Stairs S, Elevator T, Hole H, Roof O), and of its storeys (Page Up and Down, with Ctrl to add one).
/// </summary>
public static class ArchitectTools
{
    public const string Section = "Architect";

    public const string Select = "Architect.Select";
    public const string PushWall = "Architect.PushWall";
    public const string MoveCorner = "Architect.MoveCorner";
    public const string SplitWall = "Architect.SplitWall";
    public const string Arc = "Architect.Arc";
    public const string Wall = "Architect.Wall";
    public const string Room = "Architect.Room";
    public const string Pillar = "Architect.Pillar";
    public const string Opening = "Architect.Opening";
    public const string Fitting = "Architect.Fitting";
    public const string Stairs = "Architect.Stairs";
    public const string Elevator = "Architect.Elevator";
    public const string Hole = "Architect.Hole";
    public const string Roof = "Architect.Roof";
    public const string StoreyUp = "Architect.StoreyUp";
    public const string StoreyDown = "Architect.StoreyDown";
    public const string AddStorey = "Architect.AddStorey";
    public const string AddCellar = "Architect.AddCellar";
    public const string CopyStorey = "Architect.CopyStorey";

    public static void Register(EditorTools tools)
    {
        tools.AddShapeKind(ArchitectMode.BuildingKind);
        tools.AddLiveKind(ArchitectMode.BuildingKind);
        KeyBindings bindings = tools.Bindings;
        bindings.Add(Section, "Select", "Select", new KeyChord(ViewportKey.Q));
        bindings.Add(Section, "PushWall", "Push wall", new KeyChord(ViewportKey.P));
        bindings.Add(Section, "MoveCorner", "Move corner", new KeyChord(ViewportKey.C));
        bindings.Add(Section, "SplitWall", "Split wall", new KeyChord(ViewportKey.K));
        bindings.Add(Section, "Arc", "Arc", new KeyChord(ViewportKey.V));
        bindings.Add(Section, "Wall", "Wall", new KeyChord(ViewportKey.L));
        bindings.Add(Section, "Room", "Room", new KeyChord(ViewportKey.R));
        bindings.Add(Section, "Pillar", "Pillar", new KeyChord(ViewportKey.I));
        bindings.Add(Section, "Opening", "Opening", new KeyChord(ViewportKey.N));
        bindings.Add(Section, "Fitting", "Door or window", new KeyChord(ViewportKey.D));
        bindings.Add(Section, "Stairs", "Stairs", new KeyChord(ViewportKey.S));
        bindings.Add(Section, "Elevator", "Elevator", new KeyChord(ViewportKey.T));
        bindings.Add(Section, "Hole", "Hole in the floor", new KeyChord(ViewportKey.H));
        bindings.Add(Section, "Roof", "Roof", new KeyChord(ViewportKey.O));
        bindings.Add(Section, "StoreyUp", "Storey up", new KeyChord(ViewportKey.PageUp));
        bindings.Add(Section, "StoreyDown", "Storey down", new KeyChord(ViewportKey.PageDown));
        bindings.Add(Section, "AddStorey", "Add a storey above", new KeyChord(ViewportKey.PageUp, ChordModifiers.Ctrl));
        bindings.Add(Section, "AddCellar", "Add a cellar", new KeyChord(ViewportKey.PageDown, ChordModifiers.Ctrl));
        bindings.Add(Section, "CopyStorey", "Copy the storey up", new KeyChord(ViewportKey.PageUp, ChordModifiers.Ctrl | ChordModifiers.Shift));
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
            case SplitWall:
                tool = ArchitectToolType.SplitWall;
                return true;
            case Arc:
                tool = ArchitectToolType.Arc;
                return true;
            case Wall:
                tool = ArchitectToolType.Wall;
                return true;
            case Room:
                tool = ArchitectToolType.Room;
                return true;
            case Pillar:
                tool = ArchitectToolType.Pillar;
                return true;
            case Opening:
                tool = ArchitectToolType.Opening;
                return true;
            case Fitting:
                tool = ArchitectToolType.Fitting;
                return true;
            case Stairs:
                tool = ArchitectToolType.Stairs;
                return true;
            case Elevator:
                tool = ArchitectToolType.Elevator;
                return true;
            case Hole:
                tool = ArchitectToolType.Hole;
                return true;
            case Roof:
                tool = ArchitectToolType.Roof;
                return true;
        }

        return false;
    }

    /// <summary>What to do with the tool in hand, for the status line.</summary>
    public static string GetHint(ArchitectToolType tool)
    {
        switch (tool)
        {
            case ArchitectToolType.PushWall:
                return "Push wall: drag a wall; its corners go along.";
            case ArchitectToolType.MoveCorner:
                return "Move corner: drag a corner.";
            case ArchitectToolType.SplitWall:
                return "Split wall: click a wall where it should be split.";
            case ArchitectToolType.Arc:
                return "Arc: click a wall, then drag its middle sideways.";
            case ArchitectToolType.Wall:
                return "Wall: click where it starts and where it ends; Escape stops.";
            case ArchitectToolType.Room:
                return "Room: drag from one corner to the other.";
            case ArchitectToolType.Pillar:
                return "Pillar: click where it should stand.";
            case ArchitectToolType.Opening:
                return "Opening: click a wall to cut it through.";
            case ArchitectToolType.Fitting:
                return "Door or window: click a wall; the Tool tab has the others.";
            case ArchitectToolType.Stairs:
                return "Stairs: drag the way one climbs. Tab changes the form, F the turn.";
            case ArchitectToolType.Elevator:
                return "Elevator: drag to where one steps in from. Tab changes its form, F turns its door round.";
            case ArchitectToolType.Hole:
                return "Hole: drag from one corner to the other.";
            case ArchitectToolType.Roof:
                return "Roof: click to put one on the building. Tab changes its form.";
            default:
                return "Drag a wall to push it, a corner to move it.";
        }
    }

    /// <summary>Does what a binding of the storeys tells the mode; false for any other.</summary>
    public static bool RunStorey(ArchitectMode mode, string binding)
    {
        switch (binding)
        {
            case StoreyUp:
                mode.StepStorey(1);
                return true;
            case StoreyDown:
                mode.StepStorey(-1);
                return true;
            case AddStorey:
                mode.AddStorey();
                return true;
            case AddCellar:
                mode.AddCellar();
                return true;
            case CopyStorey:
                mode.CopyStorey();
                return true;
            default:
                return false;
        }
    }
}
