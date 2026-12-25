using System;
using System.Collections.Generic;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Menus;
using Straylight.Editor.Core.Viewports;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Viewports;

public sealed partial class ViewportViewModel
{
    private ModeTool? _shownTool;
    private ModeToolGroup? _shownGroup;

    /// <summary>The scene's mode when it is one with tools in hand, Landscape or Paint; null in the others.</summary>
    public ToolMode? ToolMode
    {
        get
        {
            if (IsLandscape)
            {
                return Landscape;
            }

            return IsPaint ? Paint : null;
        }
    }

    /// <summary>The chosen group's tools, for the strip.</summary>
    public IReadOnlyList<ToolItem> ToolChips
    {
        get
        {
            List<ToolItem> chips = new List<ToolItem>();
            ToolMode? mode = ToolMode;
            if (mode is null || mode.Group is null)
            {
                return chips;
            }

            for (int i = 0; i < mode.Group.Tools.Count; i++)
            {
                ModeTool tool = mode.Group.Tools[i];
                ToolChoice choice = new ToolChoice(this, _modeType, tool);
                Action run = choice.Take;
                string? key = mode.Tools.FindGesture(tool);
                ToolItem chip = new ToolItem(tool.Name, key, tool.Icon, run, mode.Tool == tool);
                chip.Detail = tool.Hint;
                chips.Add(chip);
            }

            return chips;
        }
    }

    /// <summary>A group with one tool has its button on the rail alone.</summary>
    public bool ShowsToolStrip
    {
        get
        {
            ToolMode? mode = ToolMode;
            return mode is not null && !IsCreating && mode.Group is not null && mode.Group.Tools.Count > 1;
        }
    }

    /// <summary>The axes and the snap of the gizmo, which no tool of a mode follows.</summary>
    public bool ShowsGizmoBar
    {
        get
        {
            ToolMode? mode = ToolMode;
            return !IsCreating && (mode is null || mode.Tool is null);
        }
    }

    /// <summary>Takes a tool of a mode in hand, or none, entering the mode for it; one the scene has no use for yet says what it needs.</summary>
    public void TakeTool(ViewportModeType type, ModeTool? tool)
    {
        ChooseModeType(type);
        ToolMode? mode = ToolMode;
        if (_modeType != type || mode is null)
        {
            return;
        }

        if (tool is not null)
        {
            string? problem = tool.FindProblem(mode);
            if (problem is not null)
            {
                Warn(problem);
                mode.Show(mode.Tools.FindGroup(tool));
                return;
            }
        }

        mode.Choose(tool);
    }

    /// <summary>The wheel with Ctrl, Shift or Alt held over a mode with a tool in hand; false leaves it to the camera.</summary>
    public bool Scroll(float notches, ChordModifiers modifiers)
    {
        ToolMode? mode = Mode as ToolMode;
        return mode is not null && mode.Scroll(notches, modifiers);
    }

    /// <summary>
    /// Tab on what is selected takes the tool that edits it: in Paint its own, else Landscape's for a road, a river or a field of plants,
    /// as the inspector's button does.
    /// </summary>
    public void TakeToolOf(Entity entity)
    {
        ViewportModeType type = IsPaint ? ViewportModeType.Paint : ViewportModeType.Landscape;
        ModeTools tools = IsPaint ? Tools.Paint : Tools.Landscape;
        ModeTool? tool = tools.FindTool(entity);
        if (tool is not null)
        {
            TakeTool(type, tool);
            return;
        }

        Warn(entity.Name + " is nothing a Landscape tool edits: select a road, an area, water or plants.");
    }

    /// <summary>The command palette's entries for a mode's tools, each of which enters the mode and takes the tool.</summary>
    private void AddToolChoices(List<MenuChoice> choices, ViewportModeType type, ModeTools tools)
    {
        for (int i = 0; i < tools.Groups.Count; i++)
        {
            ModeToolGroup group = tools.Groups[i];
            for (int j = 0; j < group.Tools.Count; j++)
            {
                ModeTool tool = group.Tools[j];
                ToolChoice choice = new ToolChoice(this, type, tool);
                Action run = choice.Take;
                string? key = tools.FindGesture(tool);
                string name = tool.Name;
                if (HasChoice(choices, name))
                {
                    // Ground, plants and walls are all painted.
                    name = group.Name + ": " + name;
                }

                choices.Add(new MenuChoice(name, run, tools.Section, tool.Icon, key, group.Name));
            }
        }
    }

    private static bool HasChoice(List<MenuChoice> choices, string name)
    {
        for (int i = 0; i < choices.Count; i++)
        {
            if (choices[i].Name == name)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// A key in a mode with tools. A tool in hand comes first; without one, what is selected takes the viewport's own keys, so S scales
    /// it and X deletes it.
    /// </summary>
    private bool PressToolKey(ViewportKey key, ChordModifiers modifiers)
    {
        ToolMode? mode = Mode as ToolMode;
        if (mode is null)
        {
            return false;
        }

        if (key == ViewportKey.Escape)
        {
            return mode.PressKey(key, modifiers);
        }

        KeyBindings bindings = Tools.Bindings;
        Entity? selected = Selection.Selected;
        if (mode.Tool is null && selected is not null)
        {
            if (bindings.Is(ViewportBindings.Edit, key, modifiers))
            {
                TakeToolOf(selected);
                return true;
            }

            if (bindings.Find(ViewportBindings.Viewport, key, modifiers) is not null)
            {
                return false;
            }
        }

        ModeTool? wanted = mode.Tools.Find(key, modifiers);
        if (mode.PressKey(key, modifiers))
        {
            if (wanted is not null && mode.Tool != wanted && !mode.IsBusy)
            {
                TakeTool(_modeType, wanted);
            }

            return true;
        }

        // With a tool in hand the keys that move, copy or delete a selection have nothing to do with it.
        return mode.Tool is not null && modifiers == ChordModifiers.None && IsSelectionKey(key);
    }

    private bool IsSelectionKey(ViewportKey key)
    {
        KeyBinding? binding = Tools.Bindings.Find(ViewportBindings.Viewport, key, ChordModifiers.None);
        if (binding is null)
        {
            return false;
        }

        string id = binding.Id;
        return id is ViewportBindings.Grab or ViewportBindings.Turn or ViewportBindings.Resize or ViewportBindings.Delete or ViewportBindings.DeleteSecond;
    }

    /// <summary>The game is played or another editor shows in it: a tool in hand takes what it shows out of it.</summary>
    private void CoverTools()
    {
        ToolMode? mode = Mode as ToolMode;
        if (mode is not null)
        {
            mode.Cover();
        }
    }

    private void NotifyTools()
    {
        ToolMode? mode = ToolMode;
        if (mode is null)
        {
            return;
        }

        if (mode.Tool is not null)
        {
            Status = mode.Status;
        }

        // The rail and the strip change with the tool alone, not with each step of the brush.
        if (mode.Tool != _shownTool || mode.Group != _shownGroup)
        {
            _shownTool = mode.Tool;
            _shownGroup = mode.Group;
            NotifyToolBars();
            ToolRail.Refresh();
        }
    }

    private void NotifyToolBars()
    {
        OnPropertyChanged(nameof(ToolChips));
        OnPropertyChanged(nameof(ShowsToolStrip));
        OnPropertyChanged(nameof(ShowsGizmoBar));
        OnPropertyChanged(nameof(ShowsLabels));
    }

    /// <summary>One tool of the strip or the palette.</summary>
    private sealed class ToolChoice
    {
        private readonly ViewportViewModel _viewport;
        private readonly ViewportModeType _type;
        private readonly ModeTool _tool;

        public ToolChoice(ViewportViewModel viewport, ViewportModeType type, ModeTool tool)
        {
            _viewport = viewport;
            _type = type;
            _tool = tool;
        }

        public void Take()
        {
            _viewport.TakeTool(_type, _tool);
        }
    }
}
