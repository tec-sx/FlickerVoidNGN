using System;
using Straylight.Engine.Managers.Input;

namespace Straylight.Framework.Interface.UI;

/// <summary>The keys a text box in focus edits with, from the Engine's keys to Noesis's; typed text arrives apart from them.</summary>
internal static class UIKeys
{
    private static readonly Pair[] All = new Pair[]
    {
        new Pair(Key.Escape, Noesis.Key.Escape),
        new Pair(Key.Enter, Noesis.Key.Return),
        new Pair(Key.KeypadEnter, Noesis.Key.Return),
        new Pair(Key.Tab, Noesis.Key.Tab),
        new Pair(Key.Backspace, Noesis.Key.Back),
        new Pair(Key.Delete, Noesis.Key.Delete),
        new Pair(Key.Left, Noesis.Key.Left),
        new Pair(Key.Right, Noesis.Key.Right),
        new Pair(Key.Up, Noesis.Key.Up),
        new Pair(Key.Down, Noesis.Key.Down),
        new Pair(Key.Home, Noesis.Key.Home),
        new Pair(Key.End, Noesis.Key.End),
        new Pair(Key.ShiftLeft, Noesis.Key.LeftShift),
        new Pair(Key.ShiftRight, Noesis.Key.RightShift),
        new Pair(Key.ControlLeft, Noesis.Key.LeftCtrl),
        new Pair(Key.ControlRight, Noesis.Key.RightCtrl),
        new Pair(Key.A, Noesis.Key.A),
        new Pair(Key.C, Noesis.Key.C),
        new Pair(Key.V, Noesis.Key.V),
        new Pair(Key.X, Noesis.Key.X),
        new Pair(Key.Z, Noesis.Key.Z),
    };

    public static ReadOnlySpan<Pair> Pairs
    {
        get
        {
            return All;
        }
    }

    /// <summary>Noesis's key for the Engine's; none for a key a text box does not edit with.</summary>
    public static Noesis.Key Find(Key key)
    {
        for (int i = 0; i < All.Length; i++)
        {
            if (All[i].Key == key)
            {
                return All[i].NoesisKey;
            }
        }

        return Noesis.Key.None;
    }

    public readonly struct Pair
    {
        public readonly Key Key;
        public readonly Noesis.Key NoesisKey;

        public Pair(Key key, Noesis.Key noesisKey)
        {
            Key = key;
            NoesisKey = noesisKey;
        }
    }
}
