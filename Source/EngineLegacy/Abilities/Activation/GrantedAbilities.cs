using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Abilities.Activation;

/// <summary>The ability sets an entity is granted and the tag relationships its abilities follow; while the game plays they are held by an <see cref="ActiveAbilities"/>.</summary>
public struct GrantedAbilities
{
    public GrantedAbilities()
    {
    }

    [ContentFile(".fvdata", DataType = "abilitySet")]
    public List<string> Sets { get; set; } = [];

    /// <summary>An <c>abilityTagRelationships</c> file; none when abilities follow only their own tags.</summary>
    [ContentFile(".fvdata", DataType = "abilityTagRelationships")]
    public string? Relationships { get; set; }
}
