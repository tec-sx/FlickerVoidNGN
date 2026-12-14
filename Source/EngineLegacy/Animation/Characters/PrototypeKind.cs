namespace FlickerVoid.EngineLegacy.Animation.Characters;

/// <summary>The kinds of body a prototype character is generated as.</summary>
public enum PrototypeKind
{
    /// <summary>Two legs and two arms, on the engine's default humanoid skeleton.</summary>
    Humanoid,

    /// <summary>Four legs and a tail, on the engine's <c>Quadruped</c> skeleton.</summary>
    Quadruped,

    /// <summary>Anything that flies: wings, two or four legs and a tail, on the engine's <c>Volant</c> skeleton.</summary>
    Volant,
}
