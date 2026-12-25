using System.Collections.ObjectModel;
using System.ComponentModel;
using Straylight.Framework.UI.Hud;
using Straylight.Kits.Interface.Menus;

namespace Straylight.Kits.Interface.Hud;

/// <summary>
/// What the HUD's frame (Hud/HudView.xaml) binds to: five places the game fills with its own view models (a strip along the top, a
/// panel at the top left and one at the top right, the action bar along the bottom and a panel over it at the right), the latest notes under the top right panel and the key to the hub. A
/// place with nothing in it is not drawn; each view model is shown by the template the game adds for its type.
/// </summary>
public sealed class HudShell : Model
{
    private static readonly PropertyChangedEventArgs TopChanged = new PropertyChangedEventArgs(nameof(Top));
    private static readonly PropertyChangedEventArgs TopLeftChanged = new PropertyChangedEventArgs(nameof(TopLeft));
    private static readonly PropertyChangedEventArgs TopRightChanged = new PropertyChangedEventArgs(nameof(TopRight));
    private static readonly PropertyChangedEventArgs BottomChanged = new PropertyChangedEventArgs(nameof(Bottom));
    private static readonly PropertyChangedEventArgs BottomRightChanged = new PropertyChangedEventArgs(nameof(BottomRight));
    private static readonly PropertyChangedEventArgs CornerChanged = new PropertyChangedEventArgs(nameof(ShowsCorner));
    private static readonly PropertyChangedEventArgs NotesChanged = new PropertyChangedEventArgs(nameof(HasNotes));

    private readonly NoteQueue _notes;
    private object? _top;
    private object? _topLeft;
    private object? _topRight;
    private object? _bottom;
    private object? _bottomRight;
    private bool _hasNotes;
    private bool _showsCorner;

    public HudShell(NoteQueue notes, KeyHint hubHint)
    {
        _notes = notes;
        HubHint = hubHint;
    }

    public object? Top
    {
        get
        {
            return _top;
        }
    }

    /// <summary>A panel at the top left, such as the player's portrait and how they are.</summary>
    public object? TopLeft
    {
        get
        {
            return _topLeft;
        }
    }

    public object? TopRight
    {
        get
        {
            return _topRight;
        }
    }

    public object? Bottom
    {
        get
        {
            return _bottom;
        }
    }

    /// <summary>A panel over the action bar at the right, such as a vehicle's speed.</summary>
    public object? BottomRight
    {
        get
        {
            return _bottomRight;
        }
    }

    /// <summary>Whether the top right panel is drawn: it has the game's part in it or notes to tell.</summary>
    public bool ShowsCorner
    {
        get
        {
            return _showsCorner;
        }
    }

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

    public KeyHint HubHint { get; }

    /// <summary>Puts the game's view model in one of the places; null empties it.</summary>
    public void Set(HudPartType part, object? model)
    {
        if (part == HudPartType.Top)
        {
            _top = model;
            Notify(TopChanged);
        }
        else if (part == HudPartType.TopLeft)
        {
            _topLeft = model;
            Notify(TopLeftChanged);
        }
        else if (part == HudPartType.TopRight)
        {
            _topRight = model;
            Notify(TopRightChanged);
            UpdateCorner();
        }
        else if (part == HudPartType.BottomRight)
        {
            _bottomRight = model;
            Notify(BottomRightChanged);
        }
        else
        {
            _bottom = model;
            Notify(BottomChanged);
        }
    }

    public object? Get(HudPartType part)
    {
        if (part == HudPartType.Top)
        {
            return _top;
        }

        if (part == HudPartType.TopLeft)
        {
            return _topLeft;
        }

        if (part == HudPartType.TopRight)
        {
            return _topRight;
        }

        if (part == HudPartType.BottomRight)
        {
            return _bottomRight;
        }

        return _bottom;
    }

    internal void UpdateNotes()
    {
        Set(ref _hasNotes, _notes.Count > 0, NotesChanged);
        UpdateCorner();
    }

    private void UpdateCorner()
    {
        Set(ref _showsCorner, _topRight is not null || _hasNotes, CornerChanged);
    }
}
