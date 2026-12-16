using System.ComponentModel;
using System.Globalization;
using Straylight.Framework;
using Straylight.Framework.Interface.UI.Menus;

namespace Straylight.Kits.Interface.Title;

/// <summary>
/// The GAME page (Title/FlowView.xaml): the big choices at the left and, in a game, the card of what is going on now (the place, the
/// hour, the waypoint and the time played); on the title, the game's version instead. The place and the waypoint are the game's to
/// tell (<see cref="SetNow"/>); the kit knows the clock.
/// </summary>
public sealed class FlowContent : MenuContent
{
    private static readonly PropertyChangedEventArgs PlaceChanged = new PropertyChangedEventArgs(nameof(Place));
    private static readonly PropertyChangedEventArgs PlaceLineChanged = new PropertyChangedEventArgs(nameof(PlaceLine));
    private static readonly PropertyChangedEventArgs TimeChanged = new PropertyChangedEventArgs(nameof(Time));
    private static readonly PropertyChangedEventArgs TrackedChanged = new PropertyChangedEventArgs(nameof(Tracked));
    private static readonly PropertyChangedEventArgs PlayedChanged = new PropertyChangedEventArgs(nameof(Played));

    private readonly Game _game;
    private string _place = string.Empty;
    private string _placeLine = string.Empty;
    private string _time = string.Empty;
    private string _tracked = string.Empty;
    private string _played = string.Empty;

    public FlowContent(Game game, TitleAction[] actions, FlowLabels labels, bool isTitle, string version)
    {
        _game = game;
        Actions = actions;
        Labels = labels;
        IsTitle = isTitle;
        Version = version;
    }

    public TitleAction[] Actions { get; }

    public FlowLabels Labels { get; }

    public bool IsTitle { get; }

    public string Version { get; }

    public bool ShowsNow
    {
        get
        {
            return !IsTitle;
        }
    }

    public string Place
    {
        get
        {
            return _place;
        }
    }

    public string PlaceLine
    {
        get
        {
            return _placeLine;
        }
    }

    public string Time
    {
        get
        {
            return _time;
        }
    }

    public string Tracked
    {
        get
        {
            return _tracked;
        }
    }

    public string Played
    {
        get
        {
            return _played;
        }
    }

    public override void Show()
    {
        if (IsTitle)
        {
            return;
        }

        int hour = (int)_game.Clock.Hour;
        int minute = (int)((_game.Clock.Hour - hour) * 60);
        string time = (_game.Clock.Day + 1).ToString(CultureInfo.InvariantCulture) + " · " + hour.ToString("00", CultureInfo.InvariantCulture)
            + ":" + minute.ToString("00", CultureInfo.InvariantCulture);
        Change(ref _time, time, TimeChanged);
        int seconds = (int)_game.Engine.Time.ElapsedSeconds;
        int hours = seconds / 3600;
        int minutes = (seconds / 60) % 60;
        string played = hours.ToString(CultureInfo.InvariantCulture) + "h " + minutes.ToString("00", CultureInfo.InvariantCulture) + "m";
        Change(ref _played, played, PlayedChanged);
    }

    /// <summary>Tells where the player is (the place and the line under it) and the waypoint followed; empty texts leave rows blank.</summary>
    public void SetNow(string place, string placeLine, string tracked)
    {
        Change(ref _place, place, PlaceChanged);
        Change(ref _placeLine, placeLine, PlaceLineChanged);
        Change(ref _tracked, tracked, TrackedChanged);
    }

    private void Change(ref string field, string value, PropertyChangedEventArgs changed)
    {
        if (string.Equals(field, value, System.StringComparison.Ordinal))
        {
            return;
        }

        field = value;
        Notify(changed);
    }
}
