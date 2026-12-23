using System;
using System.Collections.Generic;

using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Landscape;
using Straylight.Editor.Core.Menus;
using Straylight.Editor.Core.Viewports;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Viewports;

public sealed partial class ViewportViewModel
{
    private LandscapeMode? _landscape;
    private LandscapeToolsViewModel? _landscapeTools;

    /// <summary>The Tool tab while the scene is in Landscape.</summary>
    public LandscapeToolsViewModel LandscapeTools
    {
        get
        {
            LandscapeToolsViewModel? tools = _landscapeTools;
            if (tools is null)
            {
                tools = new LandscapeToolsViewModel(this);
                _landscapeTools = tools;
            }

            return tools;
        }
    }

    /// <summary>The mode over the ground, its water and its plants; kept while another shows, with its tool and brush.</summary>
    public LandscapeMode Landscape
    {
        get
        {
            LandscapeMode? landscape = _landscape;
            if (landscape is null)
            {
                landscape = new LandscapeMode(Scene, Camera, SceneMode);
                landscape.Changed += NotifyLandscape;
                _landscape = landscape;
            }

            return landscape;
        }
    }

    /// <summary>Whether the scene is in Landscape, where the ground is shaped and painted; drawn as in Composition.</summary>
    public bool IsLandscape
    {
        get { return _modeType == ViewportModeType.Landscape; }
    }

    /// <summary>Whether any system added tools to the mode: its button hides otherwise.</summary>
    public bool OffersLandscape
    {
        get { return Tools.Landscape.Groups.Count > 0; }
    }

    /// <summary>The chosen group's tools, for the strip.</summary>
    public IReadOnlyList<ToolItem> LandscapeChips
    {
        get
        {
            List<ToolItem> chips = new List<ToolItem>();
            LandscapeGroup? group = Landscape.Group;
            if (group is null)
            {
                return chips;
            }

            for (int i = 0; i < group.Tools.Count; i++)
            {
                LandscapeTool tool = group.Tools[i];
                LandscapeChoice choice = new LandscapeChoice(this, tool);
                Action run = choice.Take;
                string? key = Tools.Landscape.FindGesture(tool);
                ToolItem chip = new ToolItem(tool.Name, key, tool.Icon, run, Landscape.Tool == tool);
                chip.Detail = tool.Hint;
                chips.Add(chip);
            }

            return chips;
        }
    }

    public bool ShowsLandscapeStrip
    {
        get { return IsLandscape && !IsCreating && Landscape.Group is not null; }
    }

    /// <summary>The axes and the snap of the gizmo, which no Landscape tool follows.</summary>
    public bool ShowsGizmoBar
    {
        get { return !IsCharacter && (!IsLandscape || Landscape.Tool is null); }
    }

    /// <summary>The tool in hand, the brush and what the held keys change, for the line at the window's foot.</summary>
    public string LandscapeStatus
    {
        get
        {
            LandscapeTool? tool = Landscape.Tool;
            if (tool is null)
            {
                return "No tool: a click selects.";
            }

            string text = tool.Name;
            if (tool.UsesBrush)
            {
                text = text + "  " + Landscape.Radius.ToString("0.##") + " m, " + (Landscape.Strength * 100).ToString("0") + "%";
            }

            return text + ". " + tool.Hint;
        }
    }

    /// <summary>The mode bar's Landscape button.</summary>
    [RelayCommand]
    public void ChooseLandscape()
    {
        if (!IsLandscape && OffersLandscape && CanChangeMode() && TryLeaveEntered(ChooseLandscape))
        {
            ModeType = ViewportModeType.Landscape;
        }

        NotifyModeType();
    }

    /// <summary>Takes a tool in hand, entering Landscape for it; one the scene has no use for yet says what it needs.</summary>
    public void TakeLandscapeTool(LandscapeTool? tool)
    {
        ChooseLandscape();
        if (!IsLandscape)
        {
            return;
        }

        if (tool is not null)
        {
            string? problem = tool.FindProblem(Landscape);
            if (problem is not null)
            {
                Warn(problem);
                Landscape.Show(Tools.Landscape.FindGroup(tool));
                return;
            }
        }

        Landscape.Choose(tool);
    }

    /// <summary>The command palette's entries: each tool, which enters the mode and takes it.</summary>
    public void AddLandscapeChoices(List<MenuChoice> choices)
    {
        if (!OffersLandscape)
        {
            return;
        }

        string? next = GetGesture(ViewportBindings.SwitchMode);
        choices.Add(new MenuChoice("Landscape", ChooseLandscape, "Landscape", nameof(LucideIcons.Mountain), next, "Shape and paint the ground"));
        if (!LandscapeTools.HasGround)
        {
            choices.Add(new MenuChoice("Create ground", LandscapeTools.CreateGround, "Landscape", nameof(LucideIcons.Mountain), null, "For this scene"));
        }

        IReadOnlyList<LandscapeGroup> groups = Tools.Landscape.Groups;
        for (int i = 0; i < groups.Count; i++)
        {
            for (int j = 0; j < groups[i].Tools.Count; j++)
            {
                LandscapeTool tool = groups[i].Tools[j];
                LandscapeChoice choice = new LandscapeChoice(this, tool);
                Action run = choice.Take;
                string? key = Tools.Landscape.FindGesture(tool);
                string name = tool.Name;
                if (choices.Exists(NamesTool))
                {
                    // Ground and plants are both painted.
                    name = groups[i].Name + ": " + tool.Name;
                }

                choices.Add(new MenuChoice(name, run, "Landscape", tool.Icon, key, groups[i].Name));

                bool NamesTool(MenuChoice other)
                {
                    return other.Name == tool.Name;
                }
            }
        }
    }

    /// <summary>The wheel with Ctrl, Shift or Alt held in Landscape; false leaves it to the camera.</summary>
    public bool Scroll(float notches, ChordModifiers modifiers)
    {
        return Mode == _landscape && _landscape is not null && _landscape.Scroll(notches, modifiers);
    }

    /// <summary>
    /// A key in Landscape. A tool in hand comes first; without one, what is selected takes the viewport's own keys, so S scales it and
    /// X deletes it.
    /// </summary>
    private bool PressLandscapeKey(ViewportKey key, ChordModifiers modifiers)
    {
        LandscapeMode? landscape = _landscape;
        if (landscape is null || Mode != landscape)
        {
            return false;
        }

        if (key == ViewportKey.Escape)
        {
            return landscape.PressKey(key, modifiers);
        }

        KeyBindings bindings = Tools.Bindings;
        Entity? selected = Selection.Selected;
        if (landscape.Tool is null && selected is not null)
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

        LandscapeTool? wanted = Tools.Landscape.Find(key, modifiers);
        if (landscape.PressKey(key, modifiers))
        {
            if (wanted is not null && landscape.Tool != wanted && !landscape.IsBusy)
            {
                TakeLandscapeTool(wanted);
            }

            return true;
        }

        // With a tool in hand the keys that move, copy or delete a selection have nothing to do with it.
        return landscape.Tool is not null && modifiers == ChordModifiers.None && IsSelectionKey(key);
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

    /// <summary>
    /// A road or water chosen in the outliner while Landscape shows brings its tool up; a click in the view only selects it, and Tab
    /// takes the tool then.
    /// </summary>
    private void FollowSelection()
    {
        Entity? selected = Selection.Selected;
        LandscapeMode? landscape = _landscape;
        if (selected is null || landscape is null || Mode != landscape || landscape.IsSelecting || landscape.IsBusy)
        {
            return;
        }

        LandscapeTool? tool = Tools.Landscape.FindTool(selected);
        if (tool is not null && (landscape.Tool is null || !landscape.Tool.Edits(selected)))
        {
            TakeLandscapeTool(tool);
        }
    }

    /// <summary>Tab on a road, a river or a field of plants takes the tool that edits it, and so does the inspector's button.</summary>
    public void TakeToolOf(Entity entity)
    {
        LandscapeTool? tool = Tools.Landscape.FindTool(entity);
        if (tool is not null)
        {
            TakeLandscapeTool(tool);
            return;
        }

        Warn(entity.Name + " is nothing a Landscape tool edits: select a road, an area, water or plants.");
    }

    private void NotifyLandscape()
    {
        if (IsLandscape && Landscape.Tool is not null)
        {
            Status = LandscapeStatus;
        }

        // The rail and the strip change with the tool alone, not with each step of the brush.
        LandscapeTool? tool = Landscape.Tool;
        if (tool != _shownTool || Landscape.Group != _shownGroup)
        {
            _shownTool = tool;
            _shownGroup = Landscape.Group;
            NotifyLandscapeBars();
            ToolRail.Refresh();
        }
    }

    private void NotifyLandscapeBars()
    {
        OnPropertyChanged(nameof(LandscapeChips));
        OnPropertyChanged(nameof(ShowsLandscapeStrip));
        OnPropertyChanged(nameof(ShowsGizmoBar));
        OnPropertyChanged(nameof(ShowsLabels));
    }

    private LandscapeTool? _shownTool;
    private LandscapeGroup? _shownGroup;

    /// <summary>One tool of the strip or the palette.</summary>
    private sealed class LandscapeChoice
    {
        private readonly ViewportViewModel _viewport;
        private readonly LandscapeTool _tool;

        public LandscapeChoice(ViewportViewModel viewport, LandscapeTool tool)
        {
            _viewport = viewport;
            _tool = tool;
        }

        public void Take()
        {
            _viewport.TakeLandscapeTool(_tool);
        }
    }
}
