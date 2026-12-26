using System;
using Straylight.Framework.Elements.Models;
using Straylight.Kits.Interface.Hud;

namespace Straylight.Samples.Courtyard.Interface.Hud;

/// <summary>An offer of what the player points at: its key, its name, whether it can be done and why not, and a hold's or mash's progress.</summary>
public sealed partial class PromptOffer : ViewModel
{
    private string[] _keys = Array.Empty<string>();
    private string _key = string.Empty;
    private string _name = string.Empty;
    private string _reason = string.Empty;
    private bool _available;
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

    /// <summary>Why it can't be done; empty where it can.</summary>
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
            Changed();
        }

        Set(ref _name, name);
        Set(ref _available, available);
        Set(ref _reason, reason);
        Set(ref _progress, progress);
        Set(ref _shown, true);
    }

    /// <summary>Several keys that do one thing, such as those that steer, and why they do nothing now, or nothing.</summary>
    internal void Show(string[] keys, string name, string reason)
    {
        _key = string.Empty;
        _keys = keys;
        Changed();
        Set(ref _name, name);
        Set(ref _available, reason.Length == 0);
        Set(ref _reason, reason);
        Set(ref _progress, 0);
        Odds.Hide();
        Set(ref _shown, true);
    }

    internal void Hide()
    {
        Set(ref _shown, false);
    }
}
