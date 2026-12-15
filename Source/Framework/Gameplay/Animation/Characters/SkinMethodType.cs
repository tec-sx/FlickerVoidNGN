namespace Straylight.Framework.Gameplay.Animation.Characters;

/// <summary>How a skin blends the joints that move a vertex.</summary>
public enum SkinMethodType : byte
{
    /// <summary>Joints blended as dual quaternions, which keep a twisted or bent joint's volume.</summary>
    DualQuaternion,

    /// <summary>Joints' matrices blended, cheaper, as most engines do.</summary>
    Linear,

    /// <summary>Dual quaternions where a joint turns, matrices where it scales.</summary>
    Mixed,
}
