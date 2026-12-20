namespace Straylight.Editor.Core.Input;

/// <summary>The keys held with a key that a binding answers to, as Blender's keymap pairs them: Ctrl, Shift and Alt.</summary>
[System.Flags]
public enum ChordModifiers
{
    None = 0,
    Ctrl = 1,
    Shift = 2,
    Alt = 4,
}
