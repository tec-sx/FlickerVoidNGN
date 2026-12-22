using System;
using Straylight.Engine.Managers.Input;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Interface.Input;

/// <summary>
/// The name of the key that drives an action, as a prompt shows it: of the device the player last used (an action with nothing on
/// that device shows its first binding), in the chosen language: a key's by what the player's keyboard prints on it, a button's by
/// what the gamepad's maker does. Names are made again only when the bindings, the device, the keyboard's layout or the language changed, and <see cref="Version"/> goes up then, so a view rebuilds its prompts only when it must.
/// </summary>
public sealed class KeyHints
{
    private readonly ActionManager _manager;
    private readonly InputManager _input;
    private readonly TextManager _texts;
    private string[] _names;
    private int _version;
    private int _builtMap;
    private int _builtKeyNames;
    private InputDeviceType _builtDevice;
    private GamepadKind _builtPad;
    private string _builtCulture;

    internal KeyHints(ActionManager manager, InputManager input, TextManager texts)
    {
        _manager = manager;
        _input = input;
        _texts = texts;
        _names = Array.Empty<string>();
        _builtMap = -1;
        _builtCulture = string.Empty;
    }

    public int Version
    {
        get
        {
            Refresh();
            return _version;
        }
    }

    /// <summary>The key's name for the action; empty for an action the map lacks or binds to nothing.</summary>
    public string Get(Tag action)
    {
        Refresh();
        int row = _manager.FindRow(action);
        if (row < 0)
        {
            return string.Empty;
        }

        return _names[row];
    }

    /// <summary>The name of what the binding reads, as the player's keyboard or gamepad prints it, in the chosen language.</summary>
    public string Get(in InputBinding binding)
    {
        if (binding.Kind == BindingKindType.Key)
        {
            string printed = _input.GetKeyName((Key)binding.Code);
            if (printed.Length > 0)
            {
                return printed;
            }
        }

        LocalizedText text = InputNames.GetText(in binding, _manager.PadKind);
        if (text.IsEmpty)
        {
            return string.Empty;
        }

        return _texts.Get(in text);
    }

    private void Refresh()
    {
        InputDeviceType device = _manager.Device;
        GamepadKind pad = _manager.PadKind;
        string culture = _texts.Culture;
        if (_builtMap == _manager.MapVersion && _builtKeyNames == _input.KeyNamesVersion && _builtDevice == device && _builtPad == pad
            && string.Equals(_builtCulture, culture, StringComparison.Ordinal))
        {
            return;
        }

        int count = _manager.ActionCount;
        string[] names = _names;
        if (names.Length != count)
        {
            names = new string[count];
        }

        for (int row = 0; row < count; row++)
        {
            ReadOnlySpan<InputBinding> bindings = _manager.GetBindings(row);
            int chosen = -1;
            for (int i = 0; i < bindings.Length; i++)
            {
                if (bindings[i].Device == device)
                {
                    chosen = i;
                    break;
                }
            }

            if (chosen < 0 && bindings.Length > 0)
            {
                chosen = 0;
            }

            names[row] = string.Empty;
            if (chosen >= 0)
            {
                names[row] = Get(in bindings[chosen]);
            }
        }

        _names = names;
        _builtMap = _manager.MapVersion;
        _builtKeyNames = _input.KeyNamesVersion;
        _builtDevice = device;
        _builtPad = pad;
        _builtCulture = culture;
        _version++;
    }
}
