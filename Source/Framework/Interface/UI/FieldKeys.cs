using System;
using Straylight.Engine.Graphics.Windowing;
using Straylight.Engine.Input;
using Straylight.Framework.Elements;
using Straylight.Framework.Elements.Input;

namespace Straylight.Framework.UI;

/// <summary>What the keyboard does in a field the player writes in: letters, the caret's keys, Enter, Escape and the clipboard's shortcuts.</summary>
internal sealed class FieldKeys
{
    private readonly InputManager _input;
    private readonly Window? _window;

    // What was copied in a game without a window, whose system has a clipboard.
    private string _copied = string.Empty;

    public FieldKeys(InputManager input, Window? window)
    {
        _input = input;
        _window = window;
    }

    public void Read(ViewScreen screen, in InputEvent item)
    {
        if (item.Type == InputEventType.TextTyped)
        {
            screen.WriteLetter(item.Code);
        }
        else if (item.Type == InputEventType.KeyDown)
        {
            Press(screen, (Key)item.Code);
        }
    }

    // With Alt held as well it is no shortcut: that is how some keyboards write the third sign on a key.
    private void Press(ViewScreen screen, Key key)
    {
        bool isSelecting = _input.IsDown(Key.ShiftLeft) || _input.IsDown(Key.ShiftRight);
        bool isShortcut = _input.IsDown(Key.ControlLeft) || _input.IsDown(Key.ControlRight);
        isShortcut &= !_input.IsDown(Key.AltLeft) && !_input.IsDown(Key.AltRight);
        switch (key)
        {
            case Key.Enter:
            case Key.KeypadEnter:
                // Not the key still held that began the writing.
                if (_input.WasPressed(key))
                {
                    screen.Accept();
                }

                return;
            case Key.Escape:
                screen.StopWriting(false);
                return;
            case Key.Backspace:
                screen.Erase(Choose(isShortcut, CaretMoveType.WordBefore, CaretMoveType.Before));
                return;
            case Key.Delete:
                screen.Erase(Choose(isShortcut, CaretMoveType.WordAfter, CaretMoveType.After));
                return;
            case Key.Left:
                screen.MoveCaret(Choose(isShortcut, CaretMoveType.WordBefore, CaretMoveType.Before), isSelecting);
                return;
            case Key.Right:
                screen.MoveCaret(Choose(isShortcut, CaretMoveType.WordAfter, CaretMoveType.After), isSelecting);
                return;
            case Key.Home:
                screen.MoveCaret(CaretMoveType.Start, isSelecting);
                return;
            case Key.End:
                screen.MoveCaret(CaretMoveType.End, isSelecting);
                return;
        }

        if (isShortcut)
        {
            Run(screen, FindLetter(key));
        }
    }

    private void Run(ViewScreen screen, char letter)
    {
        switch (letter)
        {
            case 'A':
                screen.SelectAll();
                break;
            case 'C':
                Copy(screen);
                break;
            case 'X':
                Copy(screen);
                if (screen.HasSelected)
                {
                    screen.Erase(CaretMoveType.Before);
                }

                break;
            case 'V':
                screen.WriteText(Paste());
                break;
        }
    }

    private void Copy(ViewScreen screen)
    {
        if (!screen.HasSelected)
        {
            return;
        }

        string text = screen.GetSelected();
        if (_window == null)
        {
            _copied = text;
        }
        else
        {
            _window.Clipboard = text;
        }
    }

    private string Paste()
    {
        if (_window == null)
        {
            return _copied;
        }

        return _window.Clipboard;
    }

    // The letter printed on the key, or for a keyboard of another script the one that is there on most.
    private char FindLetter(Key key)
    {
        string name = _input.GetKeyName(key);
        if (name.Length == 1 && char.IsAsciiLetterUpper(name[0]))
        {
            return name[0];
        }

        if (key >= Key.A && key <= Key.Z)
        {
            return (char)('A' + (key - Key.A));
        }

        return '\0';
    }

    private static CaretMoveType Choose(bool isFirst, CaretMoveType first, CaretMoveType second)
    {
        if (isFirst)
        {
            return first;
        }

        return second;
    }
}
