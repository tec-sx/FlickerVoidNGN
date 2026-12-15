namespace Straylight.Framework.Interface.Input;

/// <summary>What the player last used for an action: the keyboard with the mouse, or a gamepad; hints show the keys of that one.</summary>
public enum InputDeviceType : byte
{
    Keyboard,
    Gamepad,
}
