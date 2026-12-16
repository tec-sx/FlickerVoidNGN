using System;

using Avalonia.Input;

using EngineKey = Straylight.Engine.Managers.Input.Key;
using EngineButton = Straylight.Engine.Managers.Input.MouseButton;

namespace Straylight.Editor.Viewports;

/// <summary>The keys and buttons of a game played in the viewport as the Engine names them, by the key's place on the keyboard, for a game played in it.</summary>
public static class GameKeys
{
    private static readonly EngineKey[] Keys = MakeKeys();

    public static EngineKey ToKey(PhysicalKey key)
    {
        int index = (int)key;
        if (index < 0 || index >= Keys.Length)
        {
            return EngineKey.Unknown;
        }

        return Keys[index];
    }

    /// <summary>The Engine's button, Left for any button it has no name for.</summary>
    public static EngineButton ToButton(MouseButton button)
    {
        if (button == MouseButton.Middle)
        {
            return EngineButton.Middle;
        }

        if (button == MouseButton.Right)
        {
            return EngineButton.Right;
        }

        if (button == MouseButton.XButton1)
        {
            return EngineButton.Back;
        }

        if (button == MouseButton.XButton2)
        {
            return EngineButton.Forward;
        }

        return EngineButton.Left;
    }

    private static EngineKey[] MakeKeys()
    {
        PhysicalKey[] all = Enum.GetValues<PhysicalKey>();
        int highest = 0;
        for (int index = 0; index < all.Length; index++)
        {
            highest = Math.Max(highest, (int)all[index]);
        }

        EngineKey[] keys = new EngineKey[highest + 1];
        for (int offset = 0; offset < 26; offset++)
        {
            keys[(int)PhysicalKey.A + offset] = (EngineKey)((int)EngineKey.A + offset);
        }

        keys[(int)PhysicalKey.Digit0] = EngineKey.Number0;
        for (int offset = 0; offset < 9; offset++)
        {
            keys[(int)PhysicalKey.Digit1 + offset] = (EngineKey)((int)EngineKey.Number1 + offset);
        }

        for (int offset = 0; offset < 12; offset++)
        {
            keys[(int)PhysicalKey.F1 + offset] = (EngineKey)((int)EngineKey.F1 + offset);
        }

        keys[(int)PhysicalKey.Enter] = EngineKey.Enter;
        keys[(int)PhysicalKey.Escape] = EngineKey.Escape;
        keys[(int)PhysicalKey.Backspace] = EngineKey.Backspace;
        keys[(int)PhysicalKey.Tab] = EngineKey.Tab;
        keys[(int)PhysicalKey.Space] = EngineKey.Space;
        keys[(int)PhysicalKey.Minus] = EngineKey.Minus;
        keys[(int)PhysicalKey.Equal] = EngineKey.Equal;
        keys[(int)PhysicalKey.BracketLeft] = EngineKey.LeftBracket;
        keys[(int)PhysicalKey.BracketRight] = EngineKey.RightBracket;
        keys[(int)PhysicalKey.Backslash] = EngineKey.BackSlash;
        keys[(int)PhysicalKey.Semicolon] = EngineKey.Semicolon;
        keys[(int)PhysicalKey.Quote] = EngineKey.Apostrophe;
        keys[(int)PhysicalKey.Backquote] = EngineKey.GraveAccent;
        keys[(int)PhysicalKey.Comma] = EngineKey.Comma;
        keys[(int)PhysicalKey.Period] = EngineKey.Period;
        keys[(int)PhysicalKey.Slash] = EngineKey.Slash;
        keys[(int)PhysicalKey.CapsLock] = EngineKey.CapsLock;
        keys[(int)PhysicalKey.Insert] = EngineKey.Insert;
        keys[(int)PhysicalKey.Delete] = EngineKey.Delete;
        keys[(int)PhysicalKey.Home] = EngineKey.Home;
        keys[(int)PhysicalKey.End] = EngineKey.End;
        keys[(int)PhysicalKey.PageUp] = EngineKey.PageUp;
        keys[(int)PhysicalKey.PageDown] = EngineKey.PageDown;
        keys[(int)PhysicalKey.ArrowLeft] = EngineKey.Left;
        keys[(int)PhysicalKey.ArrowRight] = EngineKey.Right;
        keys[(int)PhysicalKey.ArrowUp] = EngineKey.Up;
        keys[(int)PhysicalKey.ArrowDown] = EngineKey.Down;
        keys[(int)PhysicalKey.ShiftLeft] = EngineKey.ShiftLeft;
        keys[(int)PhysicalKey.ShiftRight] = EngineKey.ShiftRight;
        keys[(int)PhysicalKey.ControlLeft] = EngineKey.ControlLeft;
        keys[(int)PhysicalKey.ControlRight] = EngineKey.ControlRight;
        keys[(int)PhysicalKey.AltLeft] = EngineKey.AltLeft;
        keys[(int)PhysicalKey.AltRight] = EngineKey.AltRight;
        return keys;
    }
}
