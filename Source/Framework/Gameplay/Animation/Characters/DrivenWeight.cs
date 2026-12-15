namespace Straylight.Framework.Gameplay.Animation.Characters;

/// <summary>Where an animation-driven target's weight is read from.</summary>
public enum DrivenWeight
{
    /// <summary>A joint whose distance from its parent along X is the weight, 0 to 1 m being 0 to 100 percent.</summary>
    Joint,

    /// <summary>A named float curve on the clip.</summary>
    Curve,
}
