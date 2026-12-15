namespace Straylight.Framework.Gameplay.Animation.Characters;

/// <summary>How a jiggle chain moves.</summary>
public enum JiggleKind
{
    /// <summary>Swings within a cone.</summary>
    Cone,

    /// <summary>Swings within half a cone, such as a coat's tail that never swings into the legs.</summary>
    HalfCone,

    /// <summary>Swings about one axis.</summary>
    Hinge,

    /// <summary>Moves along its axes, not turning.</summary>
    Spring,
}
