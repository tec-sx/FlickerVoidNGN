namespace Straylight.Framework.Gameplay.Animation.Clips;

/// <summary>What a clip's root joint's own motion does.</summary>
public enum RootMotionMode
{
    /// <summary>Taken out of the pose and measured, so the actor's mover moves it and the clip plays at the mover's speed.</summary>
    Mover,

    /// <summary>Taken out of the pose and applied to the actor's transform as the clip plays.</summary>
    Animation,

    /// <summary>Left in the pose, moving the body within the actor's own space.</summary>
    None,
}
