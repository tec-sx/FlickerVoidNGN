using System.Collections.Generic;

using CommunityToolkit.Mvvm.Input;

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
                landscape.Changed += NotifyTools;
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

    /// <summary>The command palette's entries: the mode, a ground for a scene without, and each tool.</summary>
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

        AddToolChoices(choices, ViewportModeType.Landscape, Tools.Landscape);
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

        ModeTool? tool = Tools.Landscape.FindTool(selected);
        if (tool is not null && (landscape.Tool is null || !landscape.Tool.Edits(selected)))
        {
            TakeTool(ViewportModeType.Landscape, tool);
        }
    }
}
