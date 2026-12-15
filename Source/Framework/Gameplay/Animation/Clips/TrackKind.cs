namespace Straylight.Framework.Gameplay.Animation.Clips;

/// <summary>How a compressed clip keeps one joint's rotation, translation or scale.</summary>
public enum TrackKind : byte
{
    /// <summary>Never away from the rig's rest pose: the playing character's own rest value stands for it.</summary>
    Rest,

    /// <summary>One value for the whole clip.</summary>
    Constant,

    /// <summary>A value per frame, quantised per segment.</summary>
    Animated,
}
