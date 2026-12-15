namespace Straylight.Framework.Gameplay.Animation.Characters;

/// <summary>What a character's part is.</summary>
public enum CharacterPartKind
{
    /// <summary>A mesh skinned to the character's skeleton, which may bring joints of its own, such as a coat or a braid.</summary>
    Skin,

    /// <summary>A mesh hung on one joint, such as a lantern in a hand.</summary>
    Joint,

    /// <summary>An unseen capsule or sphere on a joint that jiggle chains collide with.</summary>
    Proxy,
}
