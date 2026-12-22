namespace Straylight.Framework;

/// <summary>What a game does while the player has another window in front of its own.</summary>
public enum BackgroundType
{
    PlaysOn,
    Silent,

    /// <summary>Held still, and silent.</summary>
    Paused,
}
