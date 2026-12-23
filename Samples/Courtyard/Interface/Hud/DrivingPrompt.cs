using System;
using System.Collections.Generic;
using Straylight.Framework;
using Straylight.Framework.Input;
using Straylight.Framework.Rules;
using Straylight.Kits.Driving;

namespace Straylight.Samples.Courtyard.Interface.Hud;

/// <summary>
/// The keys of driving in the action bar while the player drives: every key the input map binds each action to on the device used last,
/// so a key bound anew is the one shown; an action with none on that device is left out.
/// </summary>
public sealed class DrivingPrompt
{
    private readonly Game _game;
    private readonly DrivingKey[] _keys;
    private readonly Tag[] _actions;
    private readonly List<string> _caps = new List<string>();
    private int _version = -1;

    public DrivingPrompt(Game game, DrivingKey[] keys)
    {
        _game = game;
        _keys = keys;
        _actions = new Tag[keys.Length];
        for (int i = 0; i < keys.Length; i++)
        {
            _actions[i] = game.Tags.Declare(keys[i].Action);
        }
    }

    /// <summary>Has the next <see cref="Show"/> write the bar anew, as after it showed something else.</summary>
    public void Forget()
    {
        _version = -1;
    }

    public void Show(PromptModel prompt)
    {
        ActionManager? input = _game.Input;
        if (input is null || _version == input.Hints.Version)
        {
            return;
        }

        _version = input.Hints.Version;
        prompt.Show(string.Empty, string.Empty);
        int shown = 0;
        for (int i = 0; i < _actions.Length && shown < prompt.Offers.Count; i++)
        {
            ReadCaps(input, _actions[i]);
            if (_caps.Count == 0)
            {
                continue;
            }

            string[] caps = _caps.ToArray();
            string text = _game.Texts.Get(in _keys[i].Text);
            prompt.Offers[shown].Show(caps, text);
            shown++;
        }

        for (int i = shown; i < prompt.Offers.Count; i++)
        {
            prompt.Offers[i].Hide();
        }
    }

    private void ReadCaps(ActionManager input, Tag action)
    {
        _caps.Clear();
        ActionBindings? bound = input.Map.FindAction(action);
        if (bound is null)
        {
            return;
        }

        for (int i = 0; i < bound.Bindings.Count; i++)
        {
            InputBinding binding = bound.Bindings[i];
            if (binding.Device != input.Device)
            {
                continue;
            }

            string cap = input.Hints.Get(in binding);
            if (cap.Length > 0)
            {
                _caps.Add(cap);
            }
        }
    }
}
