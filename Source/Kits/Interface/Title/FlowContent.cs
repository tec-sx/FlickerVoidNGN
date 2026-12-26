using Straylight.Framework;
using Straylight.Framework.UI.Menus;

namespace Straylight.Kits.Interface.Title;

/// <summary>
/// The GAME page (Title/Flow.slview): the big choices at the left and, in a game, the card of what is going on now (the place, the
/// hour, the waypoint and the time played); on the title, the game's version instead. The place and the waypoint are the game's to
/// tell (<see cref="SetNow"/>); the kit knows the clock.
/// </summary>
public sealed partial class FlowContent : MenuContent
{
    private readonly Game _game;
    private string _place = string.Empty;
    private string _placeLine = string.Empty;
    private string _tracked = string.Empty;
    private int _day;
    private int _minute;
    private int _played;

    public FlowContent(Game game, TitleAction[] actions, bool isTitle, string version)
    {
        _game = game;
        Actions = actions;
        IsTitle = isTitle;
        Version = version;
    }

    public TitleAction[] Actions { get; }

    public bool IsTitle { get; }

    public string Version { get; }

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

    public string Tracked
    {
        get
        {
            return _tracked;
        }
    }

    /// <summary>The game's day, from 1.</summary>
    public int Day
    {
        get
        {
            return _day;
        }
    }

    public int Hour
    {
        get
        {
            return _minute / 60;
        }
    }

    public int Minute
    {
        get
        {
            return _minute % 60;
        }
    }

    public int HoursPlayed
    {
        get
        {
            return _played / 60;
        }
    }

    /// <summary>The minutes over the whole hours played.</summary>
    public int MinutesPlayed
    {
        get
        {
            return _played % 60;
        }
    }

    public override void Show()
    {
        if (IsTitle)
        {
            return;
        }

        Set(ref _day, _game.Clock.Day + 1);
        int minute = (int)(_game.Clock.Hour * 60);
        Set(ref _minute, minute);
        int played = (int)(_game.Engine.Time.ElapsedSeconds / 60);
        Set(ref _played, played);
    }

    /// <summary>Tells where the player is (the place and the line under it) and the waypoint followed; empty texts leave rows blank.</summary>
    public void SetNow(string place, string placeLine, string tracked)
    {
        Set(ref _place, place);
        Set(ref _placeLine, placeLine);
        Set(ref _tracked, tracked);
    }
}
