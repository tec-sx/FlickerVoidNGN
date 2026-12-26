using Straylight.Framework.Elements.Models;
using Straylight.Kits.Interface.Hud;

namespace Straylight.Samples.Courtyard.Interface.Hud;

/// <summary>An option of the conversation panel: its key, its text, whether it can be taken and why not.</summary>
public sealed partial class ChoiceSlot : ViewModel
{
    private string _key = string.Empty;
    private string _text = string.Empty;
    private string _reason = string.Empty;
    private bool _available;
    private bool _shown;

    /// <summary>The key's name; empty where no key takes it.</summary>
    public string Key
    {
        get
        {
            return _key;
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
        Set(ref _key, key);
        Set(ref _text, text);
        Set(ref _available, available);
        Set(ref _reason, reason);
        Set(ref _shown, true);
    }

    internal void Hide()
    {
        Set(ref _shown, false);
    }
}
