namespace Straylight.Framework.Interface.Input;

/// <summary>
/// What befell an action: pressed, released, held for its hold, or let go before it (a tap); held and tapped are told only for an
/// action with a hold.
/// </summary>
public enum ActionPhaseType : byte
{
    Pressed,
    Released,
    Held,
    Tapped,
}
