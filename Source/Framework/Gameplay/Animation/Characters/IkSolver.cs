namespace Straylight.Framework.Gameplay.Animation.Characters;

/// <summary>How a limb reaches its target.</summary>
public enum IkSolver
{
    TwoBone,
    ThreeBone,

    /// <summary>An iterative solver, for chains longer than three joints.</summary>
    Chain,
}
