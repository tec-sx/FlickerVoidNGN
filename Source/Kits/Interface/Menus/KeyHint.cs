using System;
using System.ComponentModel;
using Straylight.Framework.Interface.Input;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;

namespace Straylight.Kits.Interface.Menus;

/// <summary>A key hint: the key caps of its actions, as the player's bindings and device name them now (<see cref="InterfaceKit.AddHint"/>), and what they do.</summary>
public sealed class KeyHint : Model
{
    private static readonly PropertyChangedEventArgs KeysChanged = new PropertyChangedEventArgs(nameof(Keys));

    private readonly Tag[] _actions;
    private string[] _keys = Array.Empty<string>();

    public KeyHint(LocalizedText label, params Tag[] actions)
    {
        Label = label;
        _actions = actions;
    }

    public LocalizedText Label { get; }

    /// <summary>A cap for each action bound to a key.</summary>
    public string[] Keys
    {
        get
        {
            return _keys;
        }
    }

    internal void Read(KeyHints hints)
    {
        string[] keys = new string[_actions.Length];
        int bound = 0;
        for (int i = 0; i < _actions.Length; i++)
        {
            string key = hints.Get(_actions[i]);
            if (key.Length > 0)
            {
                keys[bound] = key;
                bound++;
            }
        }

        Array.Resize(ref keys, bound);
        _keys = keys;
        Notify(KeysChanged);
    }
}
