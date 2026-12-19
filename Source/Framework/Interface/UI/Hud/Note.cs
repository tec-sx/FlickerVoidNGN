using System.ComponentModel;

namespace Straylight.Framework.Interface.UI.Hud;

/// <summary>
/// One slot of the notes on show, which a kit's view binds to: its text in the chosen language, its icon as the kit names it, and
/// whether a note is in it. A slot is filled in place as notes come and go, and tells its bindings only what changed.
/// </summary>
public sealed class Note : INotifyPropertyChanged
{
    private static readonly PropertyChangedEventArgs TextChanged = new PropertyChangedEventArgs(nameof(Text));
    private static readonly PropertyChangedEventArgs IconChanged = new PropertyChangedEventArgs(nameof(Icon));
    private static readonly PropertyChangedEventArgs WordChanged = new PropertyChangedEventArgs(nameof(Word));
    private static readonly PropertyChangedEventArgs ShownChanged = new PropertyChangedEventArgs(nameof(IsShown));

    private string _text = string.Empty;
    private string? _icon;
    private string _word = string.Empty;
    private bool _shown;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Text
    {
        get
        {
            return _text;
        }
    }

    public string? Icon
    {
        get
        {
            return _icon;
        }
    }

    /// <summary>What happened to what the note is about (TAKEN, UPDATED), shown after it; empty for none.</summary>
    public string Word
    {
        get
        {
            return _word;
        }
    }

    public bool IsShown
    {
        get
        {
            return _shown;
        }
    }

    internal void Fill(string text, string word, string? icon, bool shown)
    {
        if (!string.Equals(_word, word, System.StringComparison.Ordinal))
        {
            _word = word;
            PropertyChanged?.Invoke(this, WordChanged);
        }

        if (!string.Equals(_text, text, System.StringComparison.Ordinal))
        {
            _text = text;
            PropertyChanged?.Invoke(this, TextChanged);
        }

        if (!string.Equals(_icon, icon, System.StringComparison.Ordinal))
        {
            _icon = icon;
            PropertyChanged?.Invoke(this, IconChanged);
        }

        if (_shown != shown)
        {
            _shown = shown;
            PropertyChanged?.Invoke(this, ShownChanged);
        }
    }
}
