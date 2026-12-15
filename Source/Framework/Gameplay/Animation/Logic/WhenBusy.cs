namespace Straylight.Framework.Gameplay.Animation.Logic;

/// <summary>What a transition out of a state does while what the state plays has not played to its end.</summary>
public enum WhenBusy
{
    /// <summary>It is taken at once.</summary>
    Interrupt,

    /// <summary>It waits until the state's play is done.</summary>
    Queue,
}
