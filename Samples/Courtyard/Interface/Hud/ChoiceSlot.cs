using System;
using System.ComponentModel;
using Straylight.Kits.Interface;
using Straylight.Kits.Interface.Hud;

namespace Straylight.Samples.Courtyard.Interface.Hud;

/// <summary>An option of the conversation panel: its key, its text, whether it can be taken and why not.</summary>
public sealed class ChoiceSlot : Model
{
    private static readonly PropertyChangedEventArgs KeysChanged = new PropertyChangedEventArgs(nameof(Keys));
    private static readonly PropertyChangedEventArgs TextChanged = new PropertyChangedEventArgs(nameof(Text));
    private static readonly PropertyChangedEventArgs AvailableChanged = new PropertyChangedEventArgs(nameof(IsAvailable));
    private static readonly PropertyChangedEventArgs ReasonChanged = new PropertyChangedEventArgs(nameof(Reason));
    private static readonly PropertyChangedEventArgs ShownChanged = new PropertyChangedEventArgs(nameof(IsShown));

    private string[] _keys = Array.Empty<string>();
    private string _key = string.Empty;
    private string _text = string.Empty;
    private string _reason = string.Empty;
    private bool _available;
    private bool _shown;

    public string[] Keys
    {
        get
        {
            return _keys;
        }
    }

    public string Text
    {
        get
        {
            return _text;
        }
    }

    public bool IsAvailable
    {
        get
        {
            return _available;
        }
    }

    public string Reason
    {
        get
        {
            return _reason;
        }
    }

    public bool IsShown
    {
        get
        {
            return _shown;
        }
    }

    /// <summary>The odds of the check it rolls.</summary>
    public OddsModel Odds { get; } = new OddsModel();

    internal void Show(string key, string text, bool available, string reason)
    {
        if (!string.Equals(key, _key, StringComparison.Ordinal))
        {
            _key = key;
            _keys = new string[] { key };
            Notify(KeysChanged);
        }

        Set(ref _text, text, TextChanged);
        Set(ref _available, available, AvailableChanged);
        Set(ref _reason, reason, ReasonChanged);
        Set(ref _shown, true, ShownChanged);
    }

    internal void Hide()
    {
        Set(ref _shown, false, ShownChanged);
    }
}
