namespace Straylight.Framework.Gameplay.Animation.Clips;

/// <summary>How a curve's value runs from a key to the next.</summary>
public enum KeyShape
{
    /// <summary>Straight.</summary>
    Linear,

    /// <summary>Easing out of the key and into the next.</summary>
    Smooth,

    /// <summary>Holding the key's value until the next.</summary>
    Step,
}
