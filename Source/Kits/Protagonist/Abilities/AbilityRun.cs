using Straylight.Framework.Entities;

namespace Straylight.Kits.Abilities;

/// <summary>An ability going on: who uses it, on whom, and whether its effects were applied.</summary>
internal struct AbilityRun
{
    public AbilityDefinition Ability;
    public Entity User;
    public Entity Target;

    /// <summary>Whether it goes on with a timeline of its user's setup.</summary>
    public bool Plays;

    /// <summary>Whether the player's input holds it.</summary>
    public bool IsHeld;

    public bool IsApplied;
}
