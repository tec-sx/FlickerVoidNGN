using Avalonia.Input;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;

namespace Straylight.Editor.Viewports;

/// <summary>Maps Avalonia's keys to the keys the viewport acts on.</summary>
public static class ViewportKeys
{
    /// <summary>
    /// The viewport key for an Avalonia key, or null when the viewport ignores it. The number pad's keys are read by where they sit,
    /// as Blender reads them, so Numpad . frames the selection with Num Lock off too, when the system calls it Delete.
    /// </summary>
    public static ViewportKey? From(Key key, PhysicalKey physical)
    {
        ViewportKey? pad = FromNumPad(physical);
        if (pad is not null)
        {
            return pad;
        }

        return From(key);
    }

    /// <summary>The viewport key for an Avalonia key, or null when the viewport ignores it.</summary>
    public static ViewportKey? From(Key key)
    {
        switch (key)
        {
            case Key.W:
                return ViewportKey.W;
            case Key.A:
                return ViewportKey.A;
            case Key.S:
                return ViewportKey.S;
            case Key.D:
                return ViewportKey.D;
            case Key.Q:
                return ViewportKey.Q;
            case Key.E:
                return ViewportKey.E;
            case Key.R:
                return ViewportKey.R;
            case Key.G:
                return ViewportKey.G;
            case Key.F:
                return ViewportKey.F;
            case Key.Delete:
                return ViewportKey.Delete;
            case Key.Escape:
                return ViewportKey.Escape;
            case Key.Tab:
                return ViewportKey.Tab;
            case Key.D1:
                return ViewportKey.One;
            case Key.D2:
                return ViewportKey.Two;
            case Key.D3:
                return ViewportKey.Three;
            case Key.I:
                return ViewportKey.I;
            case Key.H:
                return ViewportKey.H;
            case Key.C:
                return ViewportKey.C;
            case Key.B:
                return ViewportKey.B;
            case Key.X:
                return ViewportKey.X;
            case Key.L:
                return ViewportKey.L;
            case Key.M:
                return ViewportKey.M;
            case Key.Enter:
                return ViewportKey.Enter;
            case Key.T:
                return ViewportKey.T;
            case Key.O:
                return ViewportKey.O;
            case Key.Y:
                return ViewportKey.Y;
            case Key.P:
                return ViewportKey.P;
            case Key.J:
                return ViewportKey.J;
            case Key.K:
                return ViewportKey.K;
            case Key.N:
                return ViewportKey.N;
            case Key.U:
                return ViewportKey.U;
            case Key.V:
                return ViewportKey.V;
            case Key.Z:
                return ViewportKey.Z;
            case Key.D0:
                return ViewportKey.Zero;
            case Key.D4:
                return ViewportKey.Four;
            case Key.D5:
                return ViewportKey.Five;
            case Key.D6:
                return ViewportKey.Six;
            case Key.D7:
                return ViewportKey.Seven;
            case Key.D8:
                return ViewportKey.Eight;
            case Key.D9:
                return ViewportKey.Nine;
            case Key.Space:
                return ViewportKey.Space;
            case Key.Home:
                return ViewportKey.Home;
            case Key.End:
                return ViewportKey.End;
            case Key.OemPeriod:
                return ViewportKey.Period;
            case Key.OemComma:
                return ViewportKey.Comma;
            case Key.OemMinus:
            case Key.Subtract:
                return ViewportKey.Minus;
            case Key.OemOpenBrackets:
                return ViewportKey.BracketLeft;
            case Key.OemCloseBrackets:
                return ViewportKey.BracketRight;
            case Key.PageUp:
                return ViewportKey.PageUp;
            case Key.PageDown:
                return ViewportKey.PageDown;
            case Key.Back:
                return ViewportKey.Backspace;
            default:
                return null;
        }
    }

    /// <summary>The held keys a binding reads: Ctrl, Shift and Alt.</summary>
    public static ChordModifiers GetModifiers(KeyModifiers modifiers)
    {
        ChordModifiers held = ChordModifiers.None;
        if ((modifiers & KeyModifiers.Control) != 0)
        {
            held = held | ChordModifiers.Ctrl;
        }

        if ((modifiers & KeyModifiers.Shift) != 0)
        {
            held = held | ChordModifiers.Shift;
        }

        if ((modifiers & KeyModifiers.Alt) != 0)
        {
            held = held | ChordModifiers.Alt;
        }

        return held;
    }

    /// <summary>
    /// The held keys once a key went down or up, the key itself counted: Avalonia may give a Ctrl, Shift or Alt key's own event the
    /// modifiers from before it.
    /// </summary>
    public static ChordModifiers GetHeld(KeyModifiers modifiers, Key key, bool down)
    {
        ChordModifiers held = GetModifiers(modifiers);
        ChordModifiers own = GetOwnModifier(key);
        if (down)
        {
            return held | own;
        }

        return held & ~own;
    }

    private static ChordModifiers GetOwnModifier(Key key)
    {
        switch (key)
        {
            case Key.LeftCtrl:
            case Key.RightCtrl:
                return ChordModifiers.Ctrl;
            case Key.LeftShift:
            case Key.RightShift:
                return ChordModifiers.Shift;
            case Key.LeftAlt:
            case Key.RightAlt:
                return ChordModifiers.Alt;
            default:
                return ChordModifiers.None;
        }
    }

    private static ViewportKey? FromNumPad(PhysicalKey physical)
    {
        switch (physical)
        {
            case PhysicalKey.NumPad0:
                return ViewportKey.NumPadZero;
            case PhysicalKey.NumPad1:
                return ViewportKey.NumPadOne;
            case PhysicalKey.NumPad2:
                return ViewportKey.NumPadTwo;
            case PhysicalKey.NumPad3:
                return ViewportKey.NumPadThree;
            case PhysicalKey.NumPad4:
                return ViewportKey.NumPadFour;
            case PhysicalKey.NumPad5:
                return ViewportKey.NumPadFive;
            case PhysicalKey.NumPad6:
                return ViewportKey.NumPadSix;
            case PhysicalKey.NumPad7:
                return ViewportKey.NumPadSeven;
            case PhysicalKey.NumPad8:
                return ViewportKey.NumPadEight;
            case PhysicalKey.NumPad9:
                return ViewportKey.NumPadNine;
            case PhysicalKey.NumPadDecimal:
                return ViewportKey.NumPadPeriod;
            default:
                return null;
        }
    }
}
