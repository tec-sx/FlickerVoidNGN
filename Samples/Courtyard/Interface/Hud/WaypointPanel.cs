using System.ComponentModel;
using System.Globalization;
using Straylight.Kits.Interface;

namespace Straylight.Samples.Courtyard.Interface.Hud;

/// <summary>The courtyard's part of the HUD's top right panel (Views/Hud/WaypointView.xaml): the minimap, the waypoint and how far it is, and the tracked quest's next step.</summary>
public sealed class WaypointPanel : Model
{
    private static readonly PropertyChangedEventArgs HasTrackedChanged = new PropertyChangedEventArgs(nameof(HasTracked));
    private static readonly PropertyChangedEventArgs NameChanged = new PropertyChangedEventArgs(nameof(TrackedName));
    private static readonly PropertyChangedEventArgs AwayChanged = new PropertyChangedEventArgs(nameof(TrackedAway));

    private static readonly PropertyChangedEventArgs HasQuestChanged = new PropertyChangedEventArgs(nameof(HasQuest));
    private static readonly PropertyChangedEventArgs QuestNameChanged = new PropertyChangedEventArgs(nameof(QuestName));
    private static readonly PropertyChangedEventArgs QuestStepChanged = new PropertyChangedEventArgs(nameof(QuestStep));

    private bool _hasTracked;
    private bool _hasQuest;
    private string _questName = string.Empty;
    private string _questStep = string.Empty;
    private string _name = string.Empty;
    private string _away = string.Empty;
    private int _metres = -1;

    public WaypointPanel(string trackedLabel)
    {
        TrackedLabel = trackedLabel;
    }

    public MinimapModel Minimap { get; } = new MinimapModel();

    public string TrackedLabel { get; }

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

    public string TrackedAway
    {
        get
        {
            return _away;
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
        Set(ref _questName, name, QuestNameChanged);
        Set(ref _questStep, step, QuestStepChanged);
        Set(ref _hasQuest, true, HasQuestChanged);
    }

    public void HideQuest()
    {
        Set(ref _hasQuest, false, HasQuestChanged);
    }

    /// <summary>Shows the waypoint and how far it is; the distance text is made again only as the whole metres change.</summary>
    public void ShowTracked(string name, float distance)
    {
        Set(ref _hasTracked, true, HasTrackedChanged);
        Set(ref _name, name, NameChanged);
        int metres = (int)distance;
        if (metres != _metres)
        {
            _metres = metres;
            _away = metres.ToString(CultureInfo.InvariantCulture) + " m";
            Notify(AwayChanged);
        }
    }

    public void HideTracked()
    {
        Set(ref _hasTracked, false, HasTrackedChanged);
    }
}
