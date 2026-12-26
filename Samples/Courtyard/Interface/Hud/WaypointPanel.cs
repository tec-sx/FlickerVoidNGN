using Straylight.Framework.Elements.Models;

namespace Straylight.Samples.Courtyard.Interface.Hud;

/// <summary>The courtyard's part of the HUD's top right panel (Hud/Waypoint.slview): the minimap, the waypoint and how far it is, and the tracked quest's next step.</summary>
public sealed partial class WaypointPanel : ViewModel
{
    private bool _hasTracked;
    private bool _hasQuest;
    private string _questName = string.Empty;
    private string _questStep = string.Empty;
    private string _name = string.Empty;
    private int _metres;

    public MinimapModel Minimap { get; } = new MinimapModel();

    public bool HasTracked
    {
        get
        {
            return _hasTracked;
        }
    }

    public string TrackedName
    {
        get
        {
            return _name;
        }
    }

    /// <summary>How far the waypoint is.</summary>
    public int Metres
    {
        get
        {
            return _metres;
        }
    }

    public bool HasQuest
    {
        get
        {
            return _hasQuest;
        }
    }

    public string QuestName
    {
        get
        {
            return _questName;
        }
    }

    /// <summary>The first objective shown and not done.</summary>
    public string QuestStep
    {
        get
        {
            return _questStep;
        }
    }

    public void ShowQuest(string name, string step)
    {
        Set(ref _questName, name);
        Set(ref _questStep, step);
        Set(ref _hasQuest, true);
    }

    public void HideQuest()
    {
        Set(ref _hasQuest, false);
    }

    /// <summary>Shows the waypoint and how far it is.</summary>
    public void ShowTracked(string name, float distance)
    {
        Set(ref _hasTracked, true);
        Set(ref _name, name);
        Set(ref _metres, (int)distance);
    }

    public void HideTracked()
    {
        Set(ref _hasTracked, false);
    }
}
