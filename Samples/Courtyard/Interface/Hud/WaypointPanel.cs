using System.ComponentModel;
using System.Globalization;
using Straylight.Kits.Interface;

namespace Straylight.Samples.Courtyard.Interface.Hud;

/// <summary>The courtyard's part of the HUD's top right panel (Views/Hud/WaypointView.xaml): the minimap, the waypoint and how far it is.</summary>
public sealed class WaypointPanel : Model
{
    private static readonly PropertyChangedEventArgs HasTrackedChanged = new PropertyChangedEventArgs(nameof(HasTracked));
    private static readonly PropertyChangedEventArgs NameChanged = new PropertyChangedEventArgs(nameof(TrackedName));
    private static readonly PropertyChangedEventArgs AwayChanged = new PropertyChangedEventArgs(nameof(TrackedAway));

    private bool _hasTracked;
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
