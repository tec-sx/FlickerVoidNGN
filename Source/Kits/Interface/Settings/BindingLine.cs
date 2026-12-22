using System;
using System.ComponentModel;
using System.Globalization;
using System.Numerics;
using Straylight.Framework.Interface.Input;
using Straylight.Framework.Interface.UI;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;

namespace Straylight.Kits.Interface.Settings;

/// <summary>
/// A row of KEY BINDINGS: an action's name and its keys, one for each way it is read (up, down, left and right for moving, one for a
/// press). Chosen, it waits for a key for each way in turn, saying for which way, or what took the key just pressed.
/// </summary>
public sealed class BindingLine : Model
{
    private static readonly PropertyChangedEventArgs AllChanged = new PropertyChangedEventArgs(string.Empty);

    private readonly KeyBindingsContent _page;
    private readonly TextManager _texts;

    public BindingLine(KeyBindingsContent page, Tag action, LocalizedText name, Vector2[] ways, TextManager texts)
    {
        _page = page;
        _texts = texts;
        Action = action;
        Name = name;
        Ways = ways;
        Keys = new string[ways.Length];
        for (int i = 0; i < Keys.Length; i++)
        {
            Keys[i] = string.Empty;
        }

        ListenCommand = new UICommand(Listen);
    }

    public Tag Action { get; }

    public LocalizedText Name { get; }

    public Vector2[] Ways { get; }

    /// <summary>The key of each way, in capitals; empty where none is bound.</summary>
    public string[] Keys { get; private set; }

    public UICommand ListenCommand { get; }

    public bool IsListening { get; private set; }

    /// <summary>The way waiting for its key, from 0.</summary>
    public int Way { get; private set; }

    public string Prompt { get; private set; } = string.Empty;

    public string Clash { get; private set; } = string.Empty;

    /// <summary>Reads its keys from the map in use.</summary>
    public void Show(InputMap map, KeyHints hints)
    {
        ActionBindings? bound = map.FindAction(Action);
        string[] keys = new string[Ways.Length];
        bool changed = false;
        for (int way = 0; way < Ways.Length; way++)
        {
            keys[way] = string.Empty;
            if (bound is not null)
            {
                for (int i = 0; i < bound.Bindings.Count; i++)
                {
                    InputBinding binding = bound.Bindings[i];
                    if (binding.IsPressable && binding.Value == Ways[way])
                    {
                        string name = hints.Get(in binding);
                        keys[way] = name.ToUpperInvariant();
                        break;
                    }
                }
            }

            if (!string.Equals(keys[way], Keys[way], StringComparison.Ordinal))
            {
                changed = true;
            }
        }

        if (changed)
        {
            Keys = keys;
            Notify(AllChanged);
        }
    }

    public void StartListening()
    {
        IsListening = true;
        Way = 0;
        Clash = string.Empty;
        Prompt = Describe();
        Notify(AllChanged);
    }

    /// <summary>Waits for the next way's key; false when every way has its key.</summary>
    public bool NextWay()
    {
        if (Way + 1 >= Ways.Length)
        {
            return false;
        }

        Way++;
        Clash = string.Empty;
        Prompt = Describe();
        Notify(AllChanged);
        return true;
    }

    public void ShowClash(string takenBy)
    {
        string format = _texts.Get(in SettingTexts.TakenBy);
        string clash = string.Format(CultureInfo.InvariantCulture, format, takenBy);
        Clash = clash.ToUpperInvariant();
        Notify(AllChanged);
    }

    public void StopListening()
    {
        IsListening = false;
        Way = 0;
        Clash = string.Empty;
        Prompt = string.Empty;
        Notify(AllChanged);
    }

    private string Describe()
    {
        if (Ways.Length < 2)
        {
            return _texts.Get(in SettingTexts.PressAKey);
        }

        Vector2 way = Ways[Way];
        string name = _texts.Get(in SettingTexts.Right);
        if (MathF.Abs(way.Y) > MathF.Abs(way.X))
        {
            name = _texts.Get(in SettingTexts.Down);
            if (way.Y > 0)
            {
                name = _texts.Get(in SettingTexts.Up);
            }
        }
        else if (way.X < 0)
        {
            name = _texts.Get(in SettingTexts.Left);
        }

        string format = _texts.Get(in SettingTexts.PressAKeyFor);
        return string.Format(CultureInfo.InvariantCulture, format, name);
    }

    private void Listen()
    {
        _page.Listen(this);
    }
}
