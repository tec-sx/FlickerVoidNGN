namespace Straylight.Editor.Assets.Characters.Prototypes;

/// <summary>The kinds of body a prototype character is generated as, each on its extension's skeleton.</summary>
public enum PrototypeKind
{
    /// <summary>Two legs and two arms, on the Creatures kit's <c>Humanoid</c> skeleton.</summary>
    Humanoid,

    /// <summary>Four legs and a tail, on the Creatures kit's skeleton.</summary>
    Quadruped,

    /// <summary>Anything that flies: wings, two or four legs and a tail, on the Creatures kit's skeleton.</summary>
    Volant,
}
