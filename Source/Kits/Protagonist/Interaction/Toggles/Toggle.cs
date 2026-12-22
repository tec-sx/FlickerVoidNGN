using Straylight.Framework.Rules;

namespace Straylight.Kits.Interaction.Toggles;

/// <summary>A switch on a thing, a row of the <c>toggle</c> kind: whether it is on, and the effects of turning it on and off.</summary>
public struct Toggle
{
    public bool On;
    public EffectList OnEffects;
    public EffectList OffEffects;

    /// <summary>While its effects are applied, which can't turn it again.</summary>
    internal bool IsTurning;

    /// <summary>The effects as the scene wrote them, written back by tools.</summary>
    public string? OnText;
    public string? OffText;
}
