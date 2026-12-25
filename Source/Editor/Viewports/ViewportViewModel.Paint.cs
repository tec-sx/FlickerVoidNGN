using System.Collections.Generic;

using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Menus;
using Straylight.Editor.Core.Paint;
using Straylight.Editor.Core.Viewports;

namespace Straylight.Editor.Viewports;

public sealed partial class ViewportViewModel
{
    private PaintMode? _paint;
    private PaintToolsViewModel? _paintTools;

    /// <summary>The Tool tab while the scene is in Paint.</summary>
    public PaintToolsViewModel PaintTools
    {
        get
        {
            PaintToolsViewModel? tools = _paintTools;
            if (tools is null)
            {
                tools = new PaintToolsViewModel(this);
                _paintTools = tools;
            }

            return tools;
        }
    }

    /// <summary>The mode over all the scene's surfaces, whose brushes paint layers on things; kept while another shows, with its tool and brush.</summary>
    public PaintMode Paint
    {
        get
        {
            PaintMode? paint = _paint;
            if (paint is null)
            {
                paint = new PaintMode(Scene, Camera, SceneMode);
                paint.Changed += NotifyTools;
                paint.Refused += Warn;
                _paint = paint;
            }

            return paint;
        }
    }

    /// <summary>Whether the scene is in Paint, where layers are painted on things; drawn as in Composition.</summary>
    public bool IsPaint
    {
        get { return _modeType == ViewportModeType.Paint; }
    }

    /// <summary>The mode bar's Paint button. The tool last in hand comes with the mode, as there is nothing to do in it without one.</summary>
    [RelayCommand]
    public void ChoosePaint()
    {
        if (!IsPaint && CanChangeMode() && TryLeaveEntered(ChoosePaint))
        {
            ModeType = ViewportModeType.Paint;
            if (IsPaint)
            {
                Paint.Choose(Paint.Group!.LastTool);
            }
        }

        NotifyModeType();
    }

    /// <summary>The Add menu's Decal: its tool, as a new decal needs a picture and a place on something, which a click gives it.</summary>
    public void AddDecal()
    {
        ModeTool tool = Core.Paint.PaintTools.FindDecalTool(Tools.Paint);
        TakeTool(ViewportModeType.Paint, tool);
    }

    /// <summary>The command palette's entries: the mode and each of its tools.</summary>
    public void AddPaintChoices(List<MenuChoice> choices)
    {
        string? next = GetGesture(ViewportBindings.SwitchMode);
        choices.Add(new MenuChoice("Paint", ChoosePaint, "Paint", nameof(LucideIcons.Brush), next, "Paint layers on things"));
        AddToolChoices(choices, ViewportModeType.Paint, Tools.Paint);
    }
}
