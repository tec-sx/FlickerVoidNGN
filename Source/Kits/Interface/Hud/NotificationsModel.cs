using System.Collections.ObjectModel;
using System.ComponentModel;
using Straylight.Framework.Interface.UI.Hud;

namespace Straylight.Kits.Interface.Hud;

/// <summary>The HUD's notifications at the top right: the minimap, the waypoint and how far it is, and the latest notes.</summary>
public sealed class NotificationsModel : Model
{
    private static readonly PropertyChangedEventArgs HasTrackedChanged = new PropertyChangedEventArgs(nameof(HasTracked));
    private static readonly PropertyChangedEventArgs NameChanged = new PropertyChangedEventArgs(nameof(TrackedName));
    private static readonly PropertyChangedEventArgs AwayChanged = new PropertyChangedEventArgs(nameof(TrackedAway));
    private static readonly PropertyChangedEventArgs NotesChanged = new PropertyChangedEventArgs(nameof(HasNotes));

    private readonly NoteQueue _notes;
    private bool _hasTracked;
    private bool _hasNotes;
    private string _name = string.Empty;
    private string _away = string.Empty;
    private int _metres = -1;

    public NotificationsModel(NoteQueue notes)
    {
        _notes = notes;
    }

    public MinimapModel Minimap { get; } = new MinimapModel();

    public ObservableCollection<Note> Notes
    {
        get
        {
            return _notes.Slots;
        }
    }

    public bool HasNotes
    {
        get
        {
            return _hasNotes;
        }
    }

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
    internal void ShowTracked(string name, float distance)
    {
        Set(ref _hasTracked, true, HasTrackedChanged);
        Set(ref _name, name, NameChanged);
        int metres = (int)distance;
        if (metres != _metres)
        {
            _metres = metres;
            _away = metres.ToString(System.Globalization.CultureInfo.InvariantCulture) + " m";
            Notify(AwayChanged);
        }
    }

    internal void UpdateNotes()
    {
        Set(ref _hasNotes, _notes.Shown > 0, NotesChanged);
    }

    internal void HideTracked()
    {
        Set(ref _hasTracked, false, HasTrackedChanged);
    }
}
