namespace FlickerVoid.EditorLegacy.Core.Characters;

/// <summary>What a label over a character in the viewport names.</summary>
public enum CharacterLabelKind
{
    Joint,
    Socket,

    /// <summary>An animation-driven IK target, with its weight now.</summary>
    Target,

    /// <summary>The limb chosen in the IK panel, with its solver.</summary>
    Limb,

    /// <summary>The look, with its limits.</summary>
    Look,

    /// <summary>A foot's leg, with what the feet do.</summary>
    Feet,

    /// <summary>The jiggle chain chosen, with its kind and angle.</summary>
    Chain,

    Proxy,
}
