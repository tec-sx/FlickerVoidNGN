using System;
using System.ComponentModel;
using Straylight.Kits.Interface;
using Straylight.Kits.Interface.Hud;

namespace Straylight.Samples.Courtyard.Interface.Hud;

/// <summary>An offer of what the player points at: its key, its name, whether it can be done and why not, and a hold's or mash's progress.</summary>
public sealed class PromptOffer : Model
{
    private static readonly PropertyChangedEventArgs KeysChanged = new PropertyChangedEventArgs(nameof(Keys));
    private static readonly PropertyChangedEventArgs NameChanged = new PropertyChangedEventArgs(nameof(Name));
    private static readonly PropertyChangedEventArgs AvailableChanged = new PropertyChangedEventArgs(nameof(IsAvailable));
    private static readonly PropertyChangedEventArgs LockedChanged = new PropertyChangedEventArgs(nameof(IsLocked));
    private static readonly PropertyChangedEventArgs ReasonChanged = new PropertyChangedEventArgs(nameof(LockedReason));
    private static readonly PropertyChangedEventArgs ProgressChanged = new PropertyChangedEventArgs(nameof(Progress));
    private static readonly PropertyChangedEventArgs ShownChanged = new PropertyChangedEventArgs(nameof(IsShown));

    private string[] _keys = Array.Empty<string>();
    private string _key = string.Empty;
    private string _name = string.Empty;
    private string _reason = string.Empty;
    private bool _available;
    private bool _locked;
    private bool _shown;
    private float _progress;

    public string[] Keys
    {
        get
        {
            return _keys;
        }
    }

    public string Name
    {
        get
        {
            return _name;
        }
    }

    public bool IsAvailable
    {
        get
        {
            return _available;
        }
    }

    public bool IsLocked
    {
        get
        {
            return _locked;
        }
    }

    public string LockedReason
    {
        get
        {
            return _reason;
        }
    }

    /// <summary>A hold's or a mash's progress from 0 to 1; 0 shows no bar.</summary>
    public float Progress
    {
        get
        {
            return _progress;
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

    internal void Show(string key, string name, bool available, string reason, float progress)
    {
        if (!string.Equals(_key, key, StringComparison.Ordinal))
        {
            _key = key;
            _keys = new string[] { key };
            Notify(KeysChanged);
        }

        Set(ref _name, name, NameChanged);
        Set(ref _available, available, AvailableChanged);
        Set(ref _locked, reason.Length > 0, LockedChanged);
        Set(ref _reason, reason, ReasonChanged);
        Set(ref _progress, progress, ProgressChanged);
        Set(ref _shown, true, ShownChanged);
    }

    /// <summary>Several keys that do one thing, such as those that steer, and why they do nothing now, or nothing.</summary>
    internal void Show(string[] keys, string name, string reason)
    {
        _key = string.Empty;
        _keys = keys;
        Notify(KeysChanged);
        Set(ref _name, name, NameChanged);
        Set(ref _available, reason.Length == 0, AvailableChanged);
        Set(ref _locked, reason.Length > 0, LockedChanged);
        Set(ref _reason, reason, ReasonChanged);
        Set(ref _progress, 0, ProgressChanged);
        Odds.Hide();
        Set(ref _shown, true, ShownChanged);
    }

    internal void Hide()
    {
        Set(ref _shown, false, ShownChanged);
    }
}
