using System;
using System.Numerics;
using Straylight.Extensions.Debug;
using Straylight.Framework.Input;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;

namespace Straylight.Samples.Showcase;

/// <summary>What each key and the mouse do, a line an action, named as the input map binds them and the visitor's keyboard prints them.</summary>
public sealed class KeysWindow : TextWindow
{
    private const string Between = " / ";

    /// <summary>Where the second column starts, in letters, which are all of one width.</summary>
    private const int Column = 27;

    // The mouse's movement, Input.Look, is told with the button that is held for it.
    private static readonly string[] Names = new string[] { "Input.NextLevel", "Input.PreviousLevel", "Input.NextCamera", "Input.Turn", "Input.Zoom", "Input.Move", "Input.Rise", "Input.Faster", "Input.Hour", "Input.Quit" };
    private static readonly string[] Words = new string[] { "next level", "previous level", "next camera", "hold and move the mouse: turn", "zoom", "move", "up / down", "hold: faster", "hour on / back", "quit" };

    private readonly ActionManager _input;
    private readonly Tag[] _actions = new Tag[Names.Length];

    public KeysWindow(ActionManager input, TagRegistry tags)
        : base("Keys", "Showcase")
    {
        _input = input;
        FirstSize = Vector2.Zero;
        IsOpen = true;
        for (int i = 0; i < Names.Length; i++)
        {
            _actions[i] = tags.Declare(Names[i]);
        }
    }

    internal void Tell(DebugText line)
    {
        for (int i = 0; i < _actions.Length; i++)
        {
            ActionBindings? action = _input.Map.FindAction(_actions[i]);
            if (action is null)
            {
                continue;
            }

            string between = string.Empty;
            for (int j = 0; j < action.Bindings.Count; j++)
            {
                InputBinding binding = action.Bindings[j];
                if (binding.Device == InputDeviceType.Keyboard)
                {
                    line.Add(between).Add(_input.Hints.Get(in binding));
                    between = Between;
                }
            }

            line.PadTo(Column);
            line.Add(Words[i]).End();
        }

        InputBinding toggle = InputBinding.OfKey(DebugInterface.ToggleKey);
        line.Add(_input.Hints.Get(in toggle)).PadTo(Column);
        line.Add("hide or show this page").End();
    }

    protected override void Write(DebugText line)
    {
        Tell(line);
    }
}
